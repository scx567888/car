using System;
using UnityEngine;

internal sealed class SprintMechanicalChassis : IDisposable
{
    internal readonly struct GroundContact
    {
        internal readonly Collider Surface;
        internal readonly Vector3 Point, Normal;
        internal readonly float Load, SidewaysSlip, ForwardSlip;

        internal GroundContact(Collider surface, Vector3 point, Vector3 normal, float load, float sidewaysSlip = 0f, float forwardSlip = 0f)
        {
            Surface = surface;
            Point = point;
            Normal = normal;
            Load = load;
            SidewaysSlip = sidewaysSlip;
            ForwardSlip = forwardSlip;
        }
    }

    private sealed class Corner
    {
        public Rigidbody Hub, Wheel, DriveFlange;
        public ConfigurableJoint Suspension;
        public SprintMechanicalSuspension PhysicalSuspension;
        public HingeJoint Bearing;
        public FixedJoint DriveFlangeMount;
        public SprintMechanicalContact Contact;
        public Collider Shape;
        public Transform Visual;
        public SprintTire Tire;
        public GroundContact Ground;
        public Vector3 Rest;
        public float Radius, Travel, StaticLoad, Spring, Damper, SpinInertia, FilteredLoad;
        public float BrakePressureScale = 1f;
        public Brake Brake;
    }

    private sealed class Brake
    {
        public Rigidbody Disc, Caliper;
        public FixedJoint DiscMount, CaliperMount;
        public SprintBmwHubVisual Visual;
        public Vector3 DiscOffset, CaliperOffset;
        public bool Connected => DiscMount && CaliperMount;
        public int FailedMountCount => (DiscMount ? 0 : 1) + (CaliperMount ? 0 : 1);
    }

    private const float HubMass = 18f;
    private const float WheelMass = 22f;
    private const float EngineInertia = .38f;
    private const float IdleRpm = 915f;
    private const float ToRpm = 60f/(Mathf.PI*2f);
    private readonly Corner[] corners = new Corner[4];
    private readonly Rigidbody body;
    private readonly SprintMechanicalMounts mounts;
    private readonly SprintCarDefinition tuning;
    private readonly SprintChassisSetup setup;
    private readonly SprintTireCompound compound;
    private readonly PhysicsMaterial material;
    private readonly Mesh[] tyres = new Mesh[2];
    private readonly Mesh[] flatTyres = new Mesh[2];
    private readonly Mesh[] brakeShapes = new Mesh[2];
    private readonly SprintMechanicalSteering steering;
    private readonly float suspensionMass;
    private readonly SprintMechanicalDriveline driveline;
    private readonly SprintMechanicalAxleCarrier frontFrame, rearFrame;
    private readonly SprintMechanicalPedals pedals = new();
    private readonly RaycastHit[] groundHits = new RaycastHit[12];
    private readonly float[] drive = new float[4];
    private float clutchEngagement;
    private bool reverseSelected;
    private float engineSpeed=IdleRpm/ToRpm, shiftTime, clutchTorque;
    private float tractionScale = 1f;
    private float stabilityBrake, filteredYawError;
    internal int Gear { get; private set; } = 1;
    internal float EngineRpm => engineSpeed*ToRpm;
    internal float Torque { get; private set; }
    internal float Slip { get; private set; }
    internal float RoughRoadAudio { get; private set; }
    internal bool HasFlat
    {
        get
        {
            foreach (var corner in corners) if (corner.Tire.Flat) return true;
            return false;
        }
    }

    internal bool WheelFlat(int index) => corners[index].Tire.Flat;
    internal bool TryGetGround(int index, out GroundContact contact)
    {
        contact = corners[index].Ground;
        return contact.Surface;
    }
    private int groundedContacts, roughContacts;
    internal bool Grounded { get; private set; }
    internal float Throttle => pedals.Throttle;
    internal float BrakePressure => pedals.Pressure;
    internal float BrakePedalTravel => pedals.BrakeTravel;
    internal float AcceleratorTravel => pedals.AcceleratorTravel;
    internal float ColumnDegrees => steering.ColumnDegrees;
    internal int FailedMountCount
    {
        get
        {
            int count = steering.FailedMountCount + (driveline?.FailedMounts ?? 0) +
                (frontFrame?.Failed ?? 0) + (rearFrame?.Failed ?? 0);
            foreach (var corner in corners)
            {
                if (!corner.Bearing) count++;
                if (corner.DriveFlange && !corner.DriveFlangeMount) count++;
                count += corner.PhysicalSuspension?.FailedMounts ?? (corner.Suspension ? 0 : 1);
                count += corner.Brake?.FailedMountCount ?? 0;
            }
            return count;
        }
    }
    internal int AttachedWheels
    {
        get
        {
            int count=0;
            for (int index = 0; index < corners.Length; index++)
                if (WheelAttached(index)) count++;
            return count;
        }
    }
    internal bool WheelAttached(int index)
    {
        var corner = corners[index];
        return corner.Bearing && (corner.PhysicalSuspension?.Attached ?? (bool)corner.Suspension);
    }
    internal bool AlignmentDamaged(int index) => corners[index].PhysicalSuspension?.AlignmentDamaged == true ||
        (index < 2 ? frontFrame : rearFrame)?.Failed > 0;
    internal bool WheelSteeringConnected(int index) => index >= 2 || steering.Connected(index);
    internal bool WheelBrakeConnected(int index) => corners[index].Brake?.Connected ?? true;
    internal bool WheelDriveConnected(int index)
    {
        if (!IsDriven(index)) return true;
        return corners[index].DriveFlangeMount && (driveline == null || driveline.SideConnected(index));
    }
    internal bool DriveInterrupted
    {
        get
        {
            for (int i = 0; i < corners.Length; i++)
                if (IsDriven(i) && WheelAttached(i) && WheelDriveConnected(i)) return false;
            return true;
        }
    }
    internal bool HasPhysicalDriveline => driveline != null;
    internal Vector2 RearOutputTorque => new(drive[2], drive[3]);
    internal bool HasPhysicalCarriers => frontFrame != null && rearFrame != null;

    internal SprintMechanicalChassis(Rigidbody chassis,SprintCarDefinition car,SprintTireCompound tyresSetting,SprintChassisSetup setup,
        Transform[] visualWheels,Vector3[] mounts,Collider[] originalColliders)
    {
        body=chassis;
        tuning=car;
        this.setup=setup;
        compound=tyresSetting;
        body.mass-=4f*(HubMass+WheelMass);
        material=new PhysicsMaterial("Mechanical tyre contact")
        {
            dynamicFriction=0f,staticFriction=0f,bounciness=0f,
            frictionCombine=PhysicsMaterialCombine.Minimum,bounceCombine=PhysicsMaterialCombine.Minimum
        };
        tyres[0]=TyreShape(car.frontWheelRadius,.245f);
        tyres[1]=TyreShape(car.rearWheelRadius,.265f);
        brakeShapes[0]=TyreShape(.18f,.032f,1f,"Front brake disc collision shape");
        brakeShapes[1]=TyreShape(.175f,.024f,1f,"Rear brake disc collision shape");
        this.mounts = new SprintMechanicalMounts(body, originalColliders);
        for(int i=0;i<corners.Length;i++)
        {
            bool front=i<2;
            float radius=front?car.frontWheelRadius:car.rearWheelRadius;
            Vector3 rest=mounts[i];
            float linearTravel=(front?car.frontSuspensionTravel:car.rearSuspensionTravel)*.50f;
            float supportedMass=body.mass*.5f*(front?car.frontMassBalance:1f-car.frontMassBalance);
            float springRate = front ? setup.FrontSpring : setup.RearSpring;
            float frequency=car.SpringFrequency(front)*Mathf.Sqrt(springRate)*2f*Mathf.PI;
            var corner=new Corner
            {
                Visual=visualWheels[i],Rest=rest,Radius=radius,Travel=linearTravel,
                Tire = new SprintTire(radius, visualWheels[i]),
                StaticLoad=supportedMass*Physics.gravity.magnitude,Spring=supportedMass*frequency*frequency,
                Damper=2f*car.suspensionDampingRatio*supportedMass*frequency,
                SpinInertia=.70f*WheelMass*radius*radius
            };
            corners[i]=corner;
            Vector3 center=body.transform.TransformPoint(rest);
            corner.Hub=CreateBody(this.mounts.Corners[i],"Mechanical upright "+i,center,HubMass);
            corner.Wheel=CreateBody(this.mounts.Corners[i],"Mechanical wheel "+i,center,WheelMass);
            corner.Hub.inertiaTensor=new Vector3(.52f,.62f,.52f);
            corner.Wheel.inertiaTensor=new Vector3(corner.SpinInertia,.65f,.65f);
            corner.Hub.linearVelocity=corner.Wheel.linearVelocity=body.GetPointVelocity(center);
            corner.Hub.angularVelocity=body.angularVelocity;
            corner.Wheel.angularVelocity=body.angularVelocity+
                body.transform.right*(Vector3.Dot(corner.Wheel.linearVelocity,body.transform.forward)/radius);
            corner.Wheel.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            var shape=corner.Wheel.gameObject.AddComponent<MeshCollider>();
            shape.convex=true;
            shape.sharedMesh=tyres[front?0:1];
            shape.sharedMaterial=material;
            corner.Shape=shape;
            corner.Contact=corner.Wheel.gameObject.AddComponent<SprintMechanicalContact>();
            corner.Contact.Sound = body.GetComponent<SprintVehicleAudio>();
            corner.Contact.Upright = corner.Hub;
            corner.Contact.Tire = corner.Tire;
            corner.Contact.ImpactTolerance = compound.ImpactTolerance;
            corner.Bearing=CreateBearing(corner);
            this.mounts.AddShape(shape);
        }
        var brakeViews = body.GetComponentsInChildren<SprintBmwHubVisual>();
        for (int i = 0; i < corners.Length; i++)
        {
            var corner = corners[i];
            var view = Array.Find(brakeViews, candidate => candidate.Wheel == corner.Visual && candidate.Caliper && candidate.Disc);
            corner.Brake = CreateBrake(corner, view, i);
        }
        var mountBuilder = this.mounts;
        var tags = body.GetComponentsInChildren<SprintAssemblyPart>();
        var frontFrameView = Array.Find(tags, part => part.DisplayName == "前桥副车架");
        var rearFrameView = Array.Find(tags, part => part.DisplayName == "后桥副车架");
        if (frontFrameView && rearFrameView)
        {
            frontFrame = new SprintMechanicalAxleCarrier(body, frontFrameView, mountBuilder, true);
            rearFrame = new SprintMechanicalAxleCarrier(body, rearFrameView, mountBuilder, false);
        }
        Rigidbody frontCarrier = frontFrame?.Rigid ?? body, rearCarrier = rearFrame?.Rigid ?? body;
        var links = body.GetComponentsInChildren<SprintBmwLinkVisual>();
        var struts = body.GetComponentsInChildren<SprintStrut>();
        for (int i = 0; i < corners.Length; i++)
        {
            var corner = corners[i];
            corner.PhysicalSuspension = SprintMechanicalSuspension.TryBuild(body, i < 2 ? frontCarrier : rearCarrier, corner.Hub, corner.Visual, i < 2,
                corner.StaticLoad, corner.Spring, corner.Damper, corner.Travel, mountBuilder, mountBuilder.Corners[i], links, struts);
            if (corner.PhysicalSuspension == null)
                corner.Suspension = CreateSuspension(corner, i < 2);
            else
                suspensionMass += corner.PhysicalSuspension.Mass;
        }
        driveline = SprintMechanicalDriveline.TryBuild(body, frontCarrier, rearCarrier, corners[2].Hub, corners[3].Hub, mountBuilder, car);
        for (int i = 0; i < corners.Length; i++)
        {
            if (!IsDriven(i)) continue;
            var corner = corners[i];
            corner.DriveFlange = CreateBody(this.mounts.Corners[i], "Axle drive flange " + i, corner.Wheel.position, 2.5f);
            corner.DriveFlange.inertiaTensor = new Vector3(.041f, .027f, .027f);
            corner.DriveFlange.linearVelocity = corner.Wheel.linearVelocity;
            corner.DriveFlange.angularVelocity = corner.Wheel.angularVelocity;
            corner.Wheel.mass -= corner.DriveFlange.mass;
            corner.Wheel.inertiaTensor -= corner.DriveFlange.inertiaTensor;
            corner.DriveFlangeMount = Bolt(corner.DriveFlange, corner.Wheel, 124000f, 19600f);
        }
        steering = new SprintMechanicalSteering(body, frontCarrier, corners[0].Hub, corners[1].Hub, visualWheels, this.mounts);
        body.mass -= PhysicalMass;
    }

    private float PhysicalMass => SprintMechanicalSteering.Mass + suspensionMass + (driveline?.Mass ?? 0f) +
        (frontFrame?.Mass ?? 0f) + (rearFrame?.Mass ?? 0f);
    internal float SeparatedMass => 4f * (HubMass + WheelMass) + PhysicalMass;
    private bool IsDriven(int index) => driveline != null ? index >= 2 :
        index < 2 ? tuning.frontDrive > .001f : tuning.frontDrive < .999f;

    private float DrivenAxleSpeed
    {
        get
        {
            float rear = .5f * (WheelSpeed(corners[2]) + WheelSpeed(corners[3]));
            if (driveline != null) return rear;
            float front = .5f * (WheelSpeed(corners[0]) + WheelSpeed(corners[1]));
            return Mathf.Lerp(rear, front, tuning.frontDrive);
        }
    }

    internal bool CanSelectDirection
    {
        get
        {
            float axleSpeed = driveline != null ? driveline.GearboxOutputSpeed / tuning.finalDrive : DrivenAxleSpeed;
            // About 32 rpm at the axle. Body speed can differ when the driven wheels lock or spin.
            return Mathf.Abs(axleSpeed) < 3.4f;
        }
    }

    internal float IndicatedSpeed
    {
        get
        {
            float sum = 0f, drivenSum = 0f;
            int count = 0, drivenCount = 0;
            for (int i = 0; i < corners.Length; i++)
            {
                if (!WheelAttached(i)) continue;
                var corner = corners[i];
                float radius = corner.Radius * (corner.Tire.PressureLoss >= .72f ? .90f : 1f);
                float speed = Mathf.Abs(WheelSpeed(corner)) * radius;
                sum += speed;
                count++;
                if (!IsDriven(i)) continue;
                drivenSum += speed;
                drivenCount++;
            }
            return drivenCount > 0 ? drivenSum / drivenCount : count > 0 ? sum / count : 0f;
        }
    }

    internal System.Collections.Generic.IReadOnlyList<Collider> ContactShapes => mounts.Shapes;

    private Brake CreateBrake(Corner corner, SprintBmwHubVisual visual, int index)
    {
        float inward = -Mathf.Sign(corner.Rest.x);
        Vector3 discOffset = visual ? visual.Wheel.InverseTransformPoint(visual.Disc.position) : new Vector3(inward * .071f, 0f, 0f);
        Vector3 caliperOffset = visual ? Quaternion.Inverse(visual.transform.rotation) * (visual.Caliper.position - visual.transform.position) :
            new Vector3(inward * .071f, .066f, index < 2 ? -.127f : .136f);
        // These masses are already included in the original wheel and upright budgets.
        var group = mounts.Corners[index];
        var disc = CreateBody(group, "Mechanical brake disc " + index, corner.Wheel.position + body.rotation * discOffset, index < 2 ? 8.4f : 7.6f);
        var caliper = CreateBody(group, "Mechanical brake caliper " + index, corner.Hub.position + body.rotation * caliperOffset, index < 2 ? 4.2f : 3.6f);
        corner.Wheel.mass -= disc.mass;
        corner.Hub.mass -= caliper.mass;
        disc.inertiaTensor = new Vector3(.11f, .063f, .063f);
        corner.Wheel.inertiaTensor -= disc.inertiaTensor;
        caliper.inertiaTensor = new Vector3(.022f, .024f, .023f);
        disc.linearVelocity = corner.Wheel.GetPointVelocity(disc.position);
        disc.angularVelocity = corner.Wheel.angularVelocity;
        caliper.linearVelocity = corner.Hub.GetPointVelocity(caliper.position);
        caliper.angularVelocity = corner.Hub.angularVelocity;
        var rotorShape = disc.gameObject.AddComponent<MeshCollider>();
        rotorShape.convex = true;
        rotorShape.sharedMesh = brakeShapes[index < 2 ? 0 : 1];
        var caliperShape = caliper.gameObject.AddComponent<BoxCollider>();
        caliperShape.size = new Vector3(.091f, .126f, .141f);
        mounts.AddShape(rotorShape);
        mounts.AddShape(caliperShape);
        if (visual) visual.BindBrake(disc.transform, caliper.transform, corner.Hub.transform);
        return new Brake
        {
            Disc = disc, Caliper = caliper, DiscOffset = discOffset, CaliperOffset = caliperOffset, Visual = visual,
            DiscMount = Bolt(disc, corner.Wheel, 44000f, 7800f),
            CaliperMount = Bolt(caliper, corner.Hub, 30000f, 6300f)
        };
    }

    private static FixedJoint Bolt(Rigidbody part, Rigidbody support, float strength, float moment)
    {
        var joint = part.gameObject.AddComponent<FixedJoint>();
        joint.connectedBody = support;
        joint.breakForce = strength;
        joint.breakTorque = moment;
        return joint;
    }

    private Rigidbody CreateBody(Transform group,string name,Vector3 center,float mass)
    {
        var item=new GameObject(name,typeof(Rigidbody));
        item.transform.SetParent(group,false);
        item.transform.SetPositionAndRotation(center,body.rotation);
        var rigid=item.GetComponent<Rigidbody>();
        rigid.position=center;
        rigid.rotation=body.rotation;
        rigid.mass=mass;
        rigid.interpolation=RigidbodyInterpolation.Interpolate;
        rigid.maxLinearVelocity=body.maxLinearVelocity;
        rigid.maxAngularVelocity=520f;
        rigid.maxDepenetrationVelocity=body.maxDepenetrationVelocity;
        rigid.solverIterations=14;
        rigid.solverVelocityIterations=8;
        return rigid;
    }

    private ConfigurableJoint CreateSuspension(Corner corner,bool front)
    {
        var joint=corner.Hub.gameObject.AddComponent<ConfigurableJoint>();
        joint.connectedBody=body;
        joint.autoConfigureConnectedAnchor=false;
        // Put the virtual kingpin inboard of the tyre centre, at the upright rather than the wheel spindle.
        // The steering arm sits outboard of this pivot, giving the front-mounted rack its Ackermann geometry.
        joint.anchor = front ? Vector3.right * (-Mathf.Sign(corner.Rest.x) * .20f) : Vector3.zero;
        joint.connectedAnchor=corner.Rest+joint.anchor;
        joint.xMotion=joint.zMotion=ConfigurableJointMotion.Locked;
        joint.yMotion=ConfigurableJointMotion.Limited;
        joint.linearLimit=new SoftJointLimit {limit=corner.Travel,contactDistance=.012f};
        joint.angularXMotion=joint.angularZMotion=ConfigurableJointMotion.Locked;
        joint.angularYMotion=front?ConfigurableJointMotion.Limited:ConfigurableJointMotion.Locked;
        joint.angularYLimit=new SoftJointLimit { limit = 48f, contactDistance = 2f };
        joint.breakForce=95000f;
        joint.breakTorque=39000f;
        return joint;
    }

    private static HingeJoint CreateBearing(Corner corner)
    {
        var bearing=corner.Wheel.gameObject.AddComponent<HingeJoint>();
        bearing.connectedBody=corner.Hub;
        bearing.autoConfigureConnectedAnchor=false;
        bearing.axis=Vector3.right;
        bearing.breakForce=103000f;
        bearing.breakTorque=54500f;
        return bearing;
    }

    internal void Step(float dt, float accelerator, bool brake, bool reverse, bool clutchPedal, bool lineLock, float steer, float maximum,
        float engineIntegrity, float frontIntegrity, float rearIntegrity)
    {
        pedals.Step(accelerator, brake, dt);
        steering.Step(steer, maximum, setup.SteeringRate, dt);
        int stabilityWheel = UpdateStabilityControl(dt, reverse, lineLock);
        ApplyAntiRoll(0, 11000f);
        ApplyAntiRoll(2, 8500f);
        float rearLeft=WheelSpeed(corners[2]),rearRight=WheelSpeed(corners[3]);
        Array.Clear(drive, 0, drive.Length);
        if (driveline != null)
        {
            StepCrank(dt, reverse, clutchPedal, lineLock, engineIntegrity, new Vector2(rearLeft, rearRight));
            drive[2] = driveline.OutputLeft;
            drive[3] = driveline.OutputRight;
        }
        else
        {
            StepAxleDrive(dt, reverse, brake, clutchPedal, engineIntegrity, frontIntegrity, rearIntegrity,
                (rearLeft + rearRight) * .5f);
        }
        Grounded=false;
        Slip=0f;
        groundedContacts = roughContacts = 0;
        for(int i=0;i<corners.Length;i++)
        {
            var corner=corners[i];
            var previousContact = corner.Ground;
            corner.Ground = default;
            if (corner.Tire.PressureLoss >= .72f)
            {
                int axle = i < 2 ? 0 : 1;
                if (!flatTyres[axle]) flatTyres[axle] = TyreShape(corner.Radius * .90f, axle == 0 ? .250f : .272f);
                if (corner.Shape is MeshCollider shape && shape.sharedMesh != flatTyres[axle])
                    shape.sharedMesh = flatTyres[axle];
            }
            if (corner.PhysicalSuspension != null) corner.PhysicalSuspension.Step(dt);
            else if(corner.Suspension) ApplySpring(corner);
            if (!WheelAttached(i))
            {
                corner.Tire.Step(false, Vector3.up, 0f, dt);
                continue;
            }
            Vector3 axis=corner.Hub.rotation * Vector3.right;
            float wheelSpeed=WheelSpeed(corner);
            if (corner.Brake?.Connected == true)
            {
                var disc = corner.Brake.Disc;
                var caliper = corner.Brake.Caliper;
                bool front = i < 2;
                float linePressure = lineLock && !front ? 0f : pedals.Pressure;
                if (!front && linePressure > .32f) linePressure = .32f + (linePressure - .32f) * .58f;
                if (i == stabilityWheel) linePressure = Mathf.Max(linePressure, stabilityBrake);
                if (!lineLock && linePressure > 0f && previousContact.Surface && corner.Wheel.linearVelocity.sqrMagnitude > 36f)
                {
                    float brakingSlip = previousContact.ForwardSlip * (reverse ? 1f : -1f);
                    float pressureTarget = 1f - .86f * Mathf.InverseLerp(.13f, .33f, brakingSlip);
                    float modulationRate = pressureTarget < corner.BrakePressureScale ? 26f : 6.5f;
                    corner.BrakePressureScale = Mathf.MoveTowards(corner.BrakePressureScale, pressureTarget, modulationRate * dt);
                    linePressure *= corner.BrakePressureScale;
                }
                else corner.BrakePressureScale = 1f;
                float pressure = linePressure * SprintMechanicalPedals.MaximumPressure * setup.BrakePressure;
                float pistonRadius = front ? .029f : .024f;
                float radius = front ? .146f : .140f;
                float brakeLimit = 2f * pressure * Mathf.PI * pistonRadius * pistonRadius * .38f * radius * tuning.brakeStrength;
                float discSpeed = Vector3.Dot(disc.angularVelocity - caliper.angularVelocity, axis);
                float discTorque = Mathf.Clamp(discSpeed * corner.SpinInertia / .017f + drive[i], -brakeLimit, brakeLimit);
                disc.AddTorque(-axis * discTorque);
                caliper.AddTorque(axis * discTorque);
            }
            ApplyTyre(corner,axis,wheelSpeed,dt);
        }
        RoughRoadAudio = groundedContacts > 0 ? (float)roughContacts / groundedContacts : 0f;
    }

    private int UpdateStabilityControl(float dt, bool reverse, bool lineLock)
    {
        stabilityBrake = 0f;
        Vector3 local = Quaternion.Inverse(body.rotation) * body.linearVelocity;
        if (lineLock || reverse || local.z < 7f || !Grounded)
        {
            tractionScale = 1f;
            filteredYawError = 0f;
            return -1;
        }

        float slip = 0f;
        for (int i = 0; i < corners.Length; i++)
            if (IsDriven(i) && corners[i].Ground.Surface)
                slip = Mathf.Max(slip, corners[i].Ground.ForwardSlip);
        float target = 1f - .80f * Mathf.InverseLerp(.12f, .32f, slip) * Mathf.InverseLerp(7f, 18f, local.z);
        Vector3 up = body.rotation * Vector3.up;
        float yaw = Vector3.Dot(body.angularVelocity, up);
        float sideSlip = Mathf.Atan2(local.x, local.z);
        float wheelbase = Mathf.Max(1f, Mathf.Abs(corners[0].Rest.z - corners[2].Rest.z));
        float yawLimit = 9.3f / local.z;
        float desiredYaw = Mathf.Clamp(local.z * Mathf.Tan(steering.RequestedRoadAngle) / wheelbase, -yawLimit, yawLimit);
        float error = yaw - desiredYaw - sideSlip * 2.35f;
        filteredYawError = Mathf.Lerp(filteredYawError, error, 1f - Mathf.Exp(-20f * dt));
        float assist = Mathf.InverseLerp(.054f, .285f, Mathf.Abs(filteredYawError)) * Mathf.InverseLerp(18f, 34f, local.z);
        // Intervention through the engine and a single brake leaves the tyre contact to generate yaw.
        target = Mathf.Min(target, 1f - .65f * assist);
        float response = target < tractionScale ? 27f : 6.5f;
        tractionScale = Mathf.Lerp(tractionScale, target, 1f - Mathf.Exp(-response * dt));
        stabilityBrake = .48f * assist;
        int wheel = filteredYawError > 0f ? 0 : 1;
        return stabilityBrake > 0f && corners[wheel].Ground.Surface ? wheel : -1;
    }

    private void ApplyAntiRoll(int leftIndex, float stiffness)
    {
        if (!WheelAttached(leftIndex) || !WheelAttached(leftIndex + 1)) return;
        var left = corners[leftIndex];
        var right = corners[leftIndex + 1];
        Vector3 up = body.rotation * Vector3.up;
        Vector3 leftPickup = body.position + body.rotation * left.Rest;
        Vector3 rightPickup = body.position + body.rotation * right.Rest;
        float travel = Vector3.Dot(right.Hub.position - rightPickup - (left.Hub.position - leftPickup), up);
        float rate = Vector3.Dot(right.Hub.linearVelocity - left.Hub.linearVelocity -
            Vector3.Cross(body.angularVelocity, rightPickup - leftPickup), up);
        Vector3 force = up * Mathf.Clamp(stiffness * travel + 700f * rate, -3100f, 3100f);
        left.Hub.AddForce(force);
        right.Hub.AddForce(-force);
        body.AddForceAtPosition(-force, leftPickup);
        body.AddForceAtPosition(force, rightPickup);
    }

    private void StepAxleDrive(float dt, bool reverse, bool brake, bool clutchPedal, float integrity, float frontIntegrity,
        float rearIntegrity, float rearSpeed)
    {
        float frontSpeed = (WheelSpeed(corners[0]) + WheelSpeed(corners[1])) * .5f;
        float axleSpeed = Mathf.Lerp(rearSpeed, frontSpeed, tuning.frontDrive);
        float torque;
        if (tuning.electricDrive)
        {
            Gear = 1;
            engineSpeed = Mathf.Abs(axleSpeed) * tuning.finalDrive;
            float available = 1f - Mathf.InverseLerp(tuning.redlineRpm * .90f, tuning.redlineRpm, EngineRpm);
            Torque = clutchPedal ? 0f : tuning.EngineTorque(EngineRpm) * pedals.Throttle * tractionScale * available * integrity;
            torque = Torque * tuning.finalDrive * tuning.transmissionEfficiency * (reverse ? -1f : 1f);
        }
        else
        {
            float road = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward) / tuning.rearWheelRadius;
            torque = UpdateAxleEngine(dt, clutchPedal ? 0f : pedals.Throttle * tractionScale, reverse, brake, axleSpeed, road) * integrity;
        }

        for (int i = 0; i < corners.Length; i++)
        {
            var flange = DrivingFlange(i);
            if (!flange) continue;
            float share = i < 2 ? tuning.frontDrive * frontIntegrity : (1f - tuning.frontDrive) * rearIntegrity;
            float output = torque * share * .5f;
            drive[i] = output;
            Vector3 axis = flange.rotation * Vector3.right;
            flange.AddTorque(axis * output);
            body.AddTorque(-axis * output);
        }
    }

    private void StepCrank(float dt, bool reverse, bool clutchPedal, bool lineLock, float engineIntegrity, Vector2 wheelSpeed)
    {
        shiftTime = Mathf.Max(0f, shiftTime - dt);
        float idle = IdleRpm / ToRpm;
        if (reverse != reverseSelected)
        {
            reverseSelected = reverse;
            Gear = 1;
            shiftTime = .15f;
            clutchEngagement = 0f;
        }
        float inputSpeed = Mathf.Max(0f, driveline.InputSpeed);
        float propSpeed = Mathf.Min(Mathf.Max(0f, driveline.GearboxOutputSpeed),
            Mathf.Max(0f, (wheelSpeed.x + wheelSpeed.y) * .5f * tuning.finalDrive) + 8f);
        if (!reverse && !lineLock && shiftTime == 0f && driveline.MainConnected)
        {
            float gearRpm = propSpeed * tuning.gearRatios[Gear - 1] * ToRpm;
            float upshift = Mathf.Clamp(tuning.ratedPowerRpm * 1.10f, tuning.redlineRpm * .82f, tuning.redlineRpm * .93f);
            if (pedals.Throttle > .32f && gearRpm > upshift && Gear < tuning.gearRatios.Length)
            {
                Gear++;
                shiftTime = .17f;
            }
            else if (Gear > 1 && gearRpm < 2800f)
            {
                Gear--;
                shiftTime = .13f;
            }
        }

        float limiter = 1f - Mathf.InverseLerp(tuning.redlineRpm * .963f, tuning.redlineRpm, EngineRpm);
        float shiftTorque = shiftTime > 0f ? .12f : 1f;
        Torque = tuning.EngineTorque(EngineRpm) * pedals.Throttle * tractionScale * limiter * shiftTorque * engineIntegrity;
        float idleControl = Mathf.Clamp((idle - engineSpeed) * 10f, 0f, 140f);
        float friction = 15f + engineSpeed * .103f;
        float engagement = Mathf.Max(Mathf.InverseLerp(idle * .85f, idle * 1.72f, inputSpeed),
            pedals.Throttle * Mathf.Lerp(.08f, 1f, Mathf.InverseLerp(idle, idle * 1.95f, engineSpeed)));
        bool disengaged = clutchPedal || shiftTime > 0f || pedals.Pressure > .12f && pedals.Throttle < .12f;
        clutchEngagement = disengaged ? 0f :
            Mathf.MoveTowards(clutchEngagement, engagement, dt * (engagement < clutchEngagement ? 22f : 6f));
        float gearRatio = reverse ? -tuning.reverseRatio : tuning.gearRatios[Gear-1];
        var left = DrivingFlange(2);
        var right = DrivingFlange(3);
        engineSpeed = Mathf.Min(tuning.redlineRpm * 1.10f / ToRpm, driveline.Step(engineSpeed, EngineInertia,
            Torque + idleControl - friction, clutchEngagement * tuning.peakTorqueNm * 1.25f, gearRatio, shiftTime == 0f, left, right,
            new Vector2(corners[2].SpinInertia, corners[3].SpinInertia), wheelSpeed, dt));
    }

    private Rigidbody DrivingFlange(int index) => WheelAttached(index) && corners[index].DriveFlangeMount ?
        corners[index].DriveFlange : null;

    private void ApplySpring(Corner corner)
    {
        Vector3 axis=body.transform.up;
        Vector3 anchor=body.transform.TransformPoint(corner.Rest);
        float displacement=Vector3.Dot(corner.Hub.position-anchor,axis);
        float velocity=Vector3.Dot(corner.Hub.linearVelocity-body.GetPointVelocity(anchor),axis);
        float bump=Mathf.InverseLerp(corner.Travel*.72f,corner.Travel,displacement);
        float load=corner.StaticLoad+corner.Spring*displacement+corner.Damper*velocity+bump*bump*4700f;
        load=Mathf.Clamp(load,-corner.StaticLoad*.75f,corner.StaticLoad*4.5f);
        body.AddForceAtPosition(axis*load,anchor);
        corner.Hub.AddForce(-axis*load);
    }

    private float UpdateAxleEngine(float dt,float throttle,bool reverse,bool brake,float rearSpeed,float roadSpeed)
    {
        shiftTime=Mathf.Max(0f,shiftTime-dt);
        float ratio=tuning.finalDrive*(reverse?-tuning.reverseRatio:tuning.gearRatios[Gear-1]);
        float shaftSpeed=Mathf.Max(0f,rearSpeed*ratio);
        if(!reverse&&shiftTime==0f)
        {
            float rpm=shaftSpeed*ToRpm;
            if(throttle>.5f&&rpm>tuning.redlineRpm-450f&&roadSpeed*ratio*ToRpm>tuning.redlineRpm*.73f&&Gear<tuning.gearRatios.Length)
            {
                Gear++;
                shiftTime=.18f;
            }
            else if(Gear>1&&rpm<2900f)
            {
                Gear--;
                shiftTime=.14f;
            }
        }

        float idle=IdleRpm/ToRpm;
        float max=tuning.redlineRpm/ToRpm;
        float limiter=1f-Mathf.InverseLerp(tuning.redlineRpm-700f,tuning.redlineRpm,EngineRpm);
        float idleAssist=Mathf.Clamp((idle-engineSpeed)*10f,0f,130f);
        float shaftTolerance=Mathf.Lerp(.30f,1f,Mathf.InverseLerp(idle*.55f,idle*1.48f,shaftSpeed));
        float capacity=tuning.peakTorqueNm*(throttle>.5f?shaftTolerance:.32f);
        if(brake&&shaftSpeed<idle*1.08f||shiftTime>0f)capacity=0f;
        float coupled=Mathf.Clamp((engineSpeed-shaftSpeed)*4.8f,-capacity,capacity);
        if(throttle<.5f&&shaftSpeed<idle)coupled=0f;
        clutchTorque=Mathf.MoveTowards(clutchTorque,coupled,tuning.peakTorqueNm*8f*dt);
        Torque=tuning.EngineTorque(EngineRpm)*throttle*limiter;
        float friction=15f+engineSpeed*.103f;
        engineSpeed=Mathf.Clamp(engineSpeed+(Torque+idleAssist-friction-clutchTorque)*dt/EngineInertia,idle*.70f,max);
        return clutchTorque*ratio*tuning.transmissionEfficiency;
    }

    private void ApplyTyre(Corner corner,Vector3 axis,float wheelSpeed,float dt)
    {
        float effectiveRadius = corner.Tire.PressureLoss >= .72f ? corner.Radius * .90f : corner.Radius;
        float nominal = corner.StaticLoad + (HubMass + WheelMass) * Physics.gravity.magnitude;
        if (!ReadContact(corner, effectiveRadius, nominal, dt, out var contact))
        {
            corner.FilteredLoad = 0f;
            corner.Tire.Step(false, corner.Hub.rotation * Vector3.up, 0f, dt);
            return;
        }
        Grounded=true;
        Vector3 right=Vector3.ProjectOnPlane(axis,contact.Normal).normalized;
        Vector3 forward=Vector3.Cross(right,contact.Normal);
        var roadBody = contact.Surface.attachedRigidbody;
        Vector3 road=roadBody ? roadBody.GetPointVelocity(contact.Point):Vector3.zero;
        Vector3 relative=corner.Wheel.linearVelocity-road;
        float lateral=Vector3.Dot(relative,right);
        float rolling=Vector3.Dot(relative,forward);
        float longitudinal=effectiveRadius*wheelSpeed-rolling;
        var surface=contact.Surface.TryGetComponent<SprintRoadSurface>(out var roadSurface)?
            roadSurface.Surface:SprintRoadSurface.Kind.Asphalt;
        groundedContacts++;
        if (surface != SprintRoadSurface.Kind.Asphalt) roughContacts++;
        float sample=Mathf.Clamp(contact.Load,nominal*.45f,nominal*1.72f);
        if(corner.FilteredLoad<=0f)corner.FilteredLoad=nominal;
        corner.FilteredLoad=Mathf.Lerp(corner.FilteredLoad,sample,1f-Mathf.Exp(-18f*dt));
        float normalForce=corner.FilteredLoad;
        float limit=normalForce*compound.Friction(surface)*1.19f*tuning.grip * Mathf.Lerp(1f, .45f, corner.Tire.PressureLoss);
        // Bound the explicit friction step by the impulse that cancels slip.
        float inertiaInverse=effectiveRadius*effectiveRadius/corner.SpinInertia+1f/(body.mass*.25f+WheelMass);
        float forceLimit=Mathf.Abs(longitudinal)/Mathf.Max(.0001f,dt*inertiaInverse);
        float driveForce=Mathf.Clamp(longitudinal*2700f,-forceLimit,forceLimit);
        float coefficient = surface == SprintRoadSurface.Kind.Asphalt ? .011f : surface == SprintRoadSurface.Kind.Gravel ? .027f : .042f;
        float rollingLoss = coefficient * normalForce * compound.RollingResistance * Mathf.Clamp(rolling / 1.7f, -1f, 1f);
        // Use slip angle at speed and cap the low-speed slope for the explicit wheel step.
        float corneringSlope = Mathf.Min(2400f, 10.5f * limit / Mathf.Max(4f, Mathf.Abs(rolling)));
        float sideForce = -lateral * corneringSlope;
        Vector2 demand = new(driveForce - rollingLoss, sideForce);
        // Combined slip shares the same friction budget with a progressive approach to saturation.
        float combined = demand.magnitude / Mathf.Max(limit, 1f);
        Vector2 forces = demand / Mathf.Pow(1f + combined * combined * combined * combined, .25f);
        Vector3 patch = corner.Wheel.worldCenterOfMass - contact.Normal * effectiveRadius;
        Vector3 driveForceAtPatch = forward * forces.x, sideForceAtPatch = right * forces.y;
        // The lateral pressure distribution trails the axle and produces a passive
        // self-aligning moment without steering the hub from code.
        float trail = .041f * Mathf.Clamp(rolling / 4f, -1f, 1f) *
            (1f - .42f * Mathf.InverseLerp(.08f, .56f, Mathf.Abs(lateral) / Mathf.Max(4f, Mathf.Abs(rolling))));
        Vector3 trailOffset = forward * trail;
        corner.Wheel.AddForceAtPosition(driveForceAtPatch, patch);
        corner.Wheel.AddForceAtPosition(sideForceAtPatch, patch - trailOffset);
        if (roadBody && !roadBody.isKinematic)
        {
            roadBody.AddForceAtPosition(-driveForceAtPatch, contact.Point);
            roadBody.AddForceAtPosition(-sideForceAtPatch, contact.Point - trailOffset);
        }
        float slipBase = Mathf.Max(4f, Mathf.Abs(rolling));
        corner.Ground = new GroundContact(contact.Surface, contact.Point, contact.Normal, normalForce, lateral/slipBase, longitudinal/slipBase);
        corner.Tire.Step(true, contact.Normal, normalForce/nominal, dt);
        Slip=Mathf.Max(Slip,(Mathf.Abs(lateral)+Mathf.Abs(longitudinal))/slipBase);
    }

    private bool ReadContact(Corner corner, float radius, float nominal, float dt, out GroundContact contact)
    {
        var sample = corner.Contact;
        Vector3 up = corner.Hub.rotation * Vector3.up;
        if (sample.Surface && Time.fixedTimeAsDouble - sample.SampleTime <= dt * 2.1f &&
            Vector3.Dot(up, sample.Normal) > .34f)
        {
            contact = new GroundContact(sample.Surface, sample.Point, sample.Normal, sample.Load);
            return true;
        }

        contact = default;
        // A sleeping or momentarily separated contact pair may not publish an impulse.
        // Only retain grip when a real supporting surface is still at the tire patch.
        float distance = radius + .023f;
        int hits = Physics.RaycastNonAlloc(corner.Wheel.position, -up, groundHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            var hit = groundHits[i];
            if (!hit.collider || hit.collider == corner.Shape || hit.distance >= distance ||
                Physics.GetIgnoreCollision(corner.Shape, hit.collider) || Vector3.Dot(up, hit.normal) < .45f) continue;
            var support = hit.collider.attachedRigidbody;
            Vector3 relative = corner.Wheel.linearVelocity - (support ? support.GetPointVelocity(hit.point) : Vector3.zero);
            if (Vector3.Dot(relative, hit.normal) > .65f) continue;
            distance = hit.distance;
            contact = new GroundContact(hit.collider, hit.point, hit.normal, nominal);
        }
        return contact.Surface;
    }

    private static float WheelSpeed(Corner corner) => corner.Bearing?
        Vector3.Dot(corner.Wheel.angularVelocity-corner.Hub.angularVelocity,corner.Hub.rotation * Vector3.right):0f;

    internal void UpdateVisuals()
    {
        foreach(var corner in corners)
        {
            corner.Visual.SetPositionAndRotation(corner.Wheel.transform.position,corner.Wheel.transform.rotation);
            corner.Tire.Render();
            corner.PhysicalSuspension?.UpdateVisuals();
        }
        steering.UpdateVisuals();
        frontFrame?.UpdateVisuals();
        rearFrame?.UpdateVisuals();
        driveline?.UpdateVisuals();
    }

    internal void ResetPose()
    {
        steering.ResetPose();
        frontFrame?.ResetPose();
        rearFrame?.ResetPose();
        driveline?.ResetPose();
        pedals.Reset();
        foreach(var corner in corners)
        {
            Vector3 center=body.transform.TransformPoint(corner.Rest);
            foreach(var rigid in new[]{corner.Hub,corner.Wheel})
            {
                rigid.linearVelocity=Vector3.zero;
                rigid.angularVelocity=Vector3.zero;
                rigid.position=center;
                rigid.rotation=body.rotation;
                rigid.transform.SetPositionAndRotation(center,body.rotation);
            }
            if (corner.Brake != null)
            {
                ResetBrake(corner.Brake.Disc, center, corner.Brake.DiscOffset);
                ResetBrake(corner.Brake.Caliper, center, corner.Brake.CaliperOffset);
            }
            if (corner.DriveFlangeMount) ResetBrake(corner.DriveFlange, center, Vector3.zero);
            corner.Contact.Clear();
            corner.Ground = default;
            corner.FilteredLoad=0f;
            corner.BrakePressureScale=1f;
            corner.PhysicalSuspension?.ResetPose();
        }
        Gear=1;
        tractionScale=1f;
        stabilityBrake=filteredYawError=0f;
        shiftTime=clutchEngagement=clutchTorque=Torque=Slip=0f;
        reverseSelected = false;
        engineSpeed = tuning.electricDrive ? 0f : IdleRpm/ToRpm;
        Grounded=false;
        UpdateVisuals();
    }

    private void ResetBrake(Rigidbody rigid, Vector3 wheelCenter, Vector3 offset)
    {
        rigid.position = wheelCenter + body.rotation * offset;
        rigid.rotation = body.rotation;
        rigid.linearVelocity = rigid.angularVelocity = Vector3.zero;
        rigid.transform.SetPositionAndRotation(rigid.position, rigid.rotation);
    }

    public void Dispose()
    {
        if(body) body.mass+=SeparatedMass;
        steering.Dispose();
        driveline?.Dispose();
        frontFrame?.Dispose();
        rearFrame?.Dispose();
        foreach(var corner in corners)
        {
            corner.PhysicalSuspension?.Dispose();
            corner.Tire.Dispose();
            if (corner.Brake != null)
            {
                if (corner.Brake.Visual) corner.Brake.Visual.ReleaseBrake();
                DestroyBody(corner.Brake.Disc);
                DestroyBody(corner.Brake.Caliper);
            }
            DestroyBody(corner.DriveFlange);
            DestroyBody(corner.Wheel);
            DestroyBody(corner.Hub);
        }
        foreach(var mesh in tyres)UnityEngine.Object.Destroy(mesh);
        foreach(var mesh in flatTyres)UnityEngine.Object.Destroy(mesh);
        foreach(var mesh in brakeShapes)UnityEngine.Object.Destroy(mesh);
        UnityEngine.Object.Destroy(material);
        if (mounts.Root) UnityEngine.Object.Destroy(mounts.Root.gameObject);
    }

    private static void DestroyBody(Rigidbody rigid)
    {
        if (!rigid) return;
        rigid.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(rigid.gameObject);
    }

    private static Mesh TyreShape(float radius,float width,float shoulder=.87f,string name="Convex physical tyre")
    {
        const int segments=32;
        var vertices=new Vector3[segments*4];
        var indices=new System.Collections.Generic.List<int>(segments*24);
        for(int ring=0;ring<4;ring++)
        {
            float x=width*(ring==0?-.50f:ring==1?-.36f:ring==2?.36f:.50f);
            float tyreRadius=radius*(ring==0||ring==3?shoulder:1f);
            for(int i=0;i<segments;i++)
            {
                float a=2f*Mathf.PI*i/segments;
                vertices[ring*segments+i]=new Vector3(x,Mathf.Cos(a)*tyreRadius,Mathf.Sin(a)*tyreRadius);
            }
        }
        for(int ring=0;ring<3;ring++)
        for(int i=0;i<segments;i++)
        {
            int a=ring*segments+i,b=ring*segments+(i+1)%segments;
            indices.AddRange(new[]{a,a+segments,b,b,a+segments,b+segments});
        }
        for(int i=1;i<segments-1;i++)
        {
            indices.AddRange(new[]{0,i,i+1});
            indices.AddRange(new[]{3*segments,3*segments+i+1,3*segments+i});
        }
        var mesh=new Mesh{name=name,vertices=vertices,triangles=indices.ToArray()};
        mesh.RecalculateBounds();
        return mesh;
    }
}
