using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class SprintMechanicalChassis : IDisposable
{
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
        public Vector3 Rest;
        public float Radius, Travel, StaticLoad, Spring, Damper, SpinInertia, FilteredLoad;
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
    private readonly SprintCarDefinition tuning;
    private readonly SprintTireCompound compound;
    private readonly PhysicsMaterial material;
    private readonly Mesh[] tyres = new Mesh[2];
    private readonly Mesh[] brakeShapes = new Mesh[2];
    private readonly SprintMechanicalSteering steering;
    private readonly float suspensionMass;
    private readonly SprintMechanicalDriveline driveline;
    private readonly SprintMechanicalAxleCarrier frontFrame, rearFrame;
    private readonly SprintMechanicalPedals pedals = new();
    private float clutchEngagement;
    private bool reverseSelected;
    private float engineSpeed=IdleRpm/ToRpm, shiftTime, clutchTorque;
    internal int Gear { get; private set; } = 1;
    internal float EngineRpm => engineSpeed*ToRpm;
    internal float Torque { get; private set; }
    internal float Slip { get; private set; }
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
    internal bool WheelDriveConnected(int index) => index < 2 || driveline == null ||
        (corners[index].DriveFlangeMount && driveline.SideConnected(index));
    internal bool HasPhysicalDriveline => driveline != null;
    internal Vector2? RearOutputTorque => driveline == null ? null : new Vector2(driveline.OutputLeft, driveline.OutputRight);
    internal bool HasPhysicalCarriers => frontFrame != null && rearFrame != null;

    internal SprintMechanicalChassis(Rigidbody chassis,SprintCarDefinition car,SprintTireCompound tyresSetting,
        Transform[] visualWheels,Vector3[] mounts,Collider[] originalColliders)
    {
        body=chassis;
        tuning=car;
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
        for(int i=0;i<corners.Length;i++)
        {
            bool front=i<2;
            float radius=front?car.frontWheelRadius:car.rearWheelRadius;
            // WheelCollider mount is above the hub at its normal ride height.
            Vector3 rest=mounts[i]-Vector3.up*(front?.15f:.16f);
            float linearTravel=(front?car.frontSuspensionTravel:car.rearSuspensionTravel)*.50f;
            float supportedMass=body.mass*.5f*(front?car.frontMassBalance:1f-car.frontMassBalance);
            float frequency=car.SpringFrequency(front)*2f*Mathf.PI;
            var corner=new Corner
            {
                Visual=visualWheels[i],Rest=rest,Radius=radius,Travel=linearTravel,
                StaticLoad=supportedMass*Physics.gravity.magnitude,Spring=supportedMass*frequency*frequency,
                Damper=2f*car.suspensionDampingRatio*supportedMass*frequency,
                SpinInertia=.70f*WheelMass*radius*radius
            };
            corners[i]=corner;
            Vector3 center=body.transform.TransformPoint(rest);
            corner.Hub=CreateBody("Mechanical upright "+i,center,HubMass);
            corner.Wheel=CreateBody("Mechanical wheel "+i,center,WheelMass);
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
            corner.Bearing=CreateBearing(corner);
            foreach(var original in originalColliders)
                if(original && original.enabled)Physics.IgnoreCollision(shape,original);
            for(int j=0;j<i;j++)Physics.IgnoreCollision(shape,corners[j].Shape);
        }
        var runningColliders = new List<Collider>(Array.ConvertAll(corners, corner => corner.Shape));
        foreach (var view in body.GetComponentsInChildren<SprintBmwHubVisual>())
        {
            int index = Array.IndexOf(visualWheels, view.Wheel);
            if (index < 0 || !view.Caliper || !view.Disc) continue;
            corners[index].Brake = CreateBrake(corners[index], view, index, originalColliders, runningColliders);
        }
        var mountBuilder = new SprintMechanicalMounts(body, originalColliders, runningColliders);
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
                corner.StaticLoad, corner.Spring, corner.Damper, corner.Travel, mountBuilder, links, struts);
            if (corner.PhysicalSuspension == null)
                corner.Suspension = CreateSuspension(corner, i < 2);
            else
                suspensionMass += corner.PhysicalSuspension.Mass;
        }
        driveline = SprintMechanicalDriveline.TryBuild(body, frontCarrier, rearCarrier, corners[2].Hub, corners[3].Hub, mountBuilder, car.finalDrive);
        if (driveline != null)
        {
            for (int i = 2; i < corners.Length; i++)
            {
                var corner = corners[i];
                corner.DriveFlange = CreateBody("Rear axle drive flange " + i, corner.Wheel.position, 2.5f);
                corner.DriveFlange.inertiaTensor = new Vector3(.041f, .027f, .027f);
                corner.DriveFlange.linearVelocity = corner.Wheel.linearVelocity;
                corner.DriveFlange.angularVelocity = corner.Wheel.angularVelocity;
                corner.Wheel.mass -= corner.DriveFlange.mass;
                corner.Wheel.inertiaTensor -= corner.DriveFlange.inertiaTensor;
                corner.DriveFlangeMount = Bolt(corner.DriveFlange, corner.Wheel, 96000f, 15600f);
            }
        }
        steering = new SprintMechanicalSteering(body, frontCarrier, corners[0].Hub, corners[1].Hub, visualWheels, originalColliders,
            runningColliders.ToArray());
        body.mass -= PhysicalMass;
    }

    private float PhysicalMass => SprintMechanicalSteering.Mass + suspensionMass + (driveline?.Mass ?? 0f) +
        (frontFrame?.Mass ?? 0f) + (rearFrame?.Mass ?? 0f);
    internal float SeparatedMass => 4f * (HubMass + WheelMass) + PhysicalMass;

    private Brake CreateBrake(Corner corner, SprintBmwHubVisual visual, int index, Collider[] originalColliders,
        List<Collider> runningColliders)
    {
        Vector3 discOffset = visual.Wheel.InverseTransformPoint(visual.Disc.position);
        Vector3 caliperOffset = Quaternion.Inverse(visual.transform.rotation) * (visual.Caliper.position - visual.transform.position);
        // These masses are already included in the original wheel and upright budgets.
        var disc = CreateBody("Mechanical brake disc " + index, corner.Wheel.position + body.rotation * discOffset, index < 2 ? 8.4f : 7.6f);
        var caliper = CreateBody("Mechanical brake caliper " + index, corner.Hub.position + body.rotation * caliperOffset, index < 2 ? 4.2f : 3.6f);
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
        foreach (var shape in new Collider[] { rotorShape, caliperShape })
        {
            foreach (var own in originalColliders)
                if (own && own.enabled) Physics.IgnoreCollision(shape, own);
            foreach (var own in runningColliders)
                Physics.IgnoreCollision(shape, own);
            runningColliders.Add(shape);
        }
        visual.BindBrake(disc.transform, caliper.transform, corner.Hub.transform);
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

    private Rigidbody CreateBody(string name,Vector3 center,float mass)
    {
        var item=new GameObject(name,typeof(Rigidbody));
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
        bearing.breakForce=81000f;
        bearing.breakTorque=47000f;
        return bearing;
    }

    internal void Step(float dt, float accelerator, bool brake, bool reverse, bool clutchPedal, float steer, float maximum, float engineIntegrity)
    {
        pedals.Step(accelerator, brake, dt);
        steering.Step(steer, maximum, dt);
        float rearLeft=WheelSpeed(corners[2]),rearRight=WheelSpeed(corners[3]);
        float leftDrive = 0f, rightDrive = 0f;
        if (driveline != null)
        {
            StepCrank(dt, reverse, clutchPedal, engineIntegrity, new Vector2(rearLeft, rearRight));
            leftDrive = driveline.OutputLeft;
            rightDrive = driveline.OutputRight;
        }
        else
        {
            float road = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward) / tuning.rearWheelRadius;
            float axleTorque = UpdateFallbackPowertrain(dt, pedals.Throttle, reverse, brake, (rearLeft + rearRight) * .5f, road) * engineIntegrity;
            if (WheelAttached(2) && WheelAttached(3))
            {
                float bias = Mathf.Clamp((rearLeft-rearRight)*8f,-Mathf.Abs(axleTorque)*.22f,Mathf.Abs(axleTorque)*.22f);
                leftDrive = axleTorque*.5f-bias;
                rightDrive = axleTorque*.5f+bias;
            }
        }
        Grounded=false;
        Slip=0f;
        for(int i=0;i<corners.Length;i++)
        {
            var corner=corners[i];
            if (corner.PhysicalSuspension != null) corner.PhysicalSuspension.Step(dt);
            else if(corner.Suspension) ApplySpring(corner);
            if(!WheelAttached(i)) continue;
            float drive=i<2?0f:i==2?leftDrive:rightDrive;
            Vector3 axis=corner.Hub.rotation * Vector3.right;
            float wheelSpeed=WheelSpeed(corner);
            if (corner.Brake?.Connected == true)
            {
                var disc = corner.Brake.Disc;
                var caliper = corner.Brake.Caliper;
                bool front = i < 2;
                float linePressure = pedals.Pressure;
                if (!front && linePressure > .32f) linePressure = .32f + (linePressure - .32f) * .58f;
                float pressure = linePressure * SprintMechanicalPedals.MaximumPressure;
                float pistonRadius = front ? .029f : .024f;
                float radius = front ? .146f : .140f;
                float brakeLimit = 2f * pressure * Mathf.PI * pistonRadius * pistonRadius * .38f * radius * tuning.brakeStrength;
                float discSpeed = Vector3.Dot(disc.angularVelocity - caliper.angularVelocity, axis);
                float discTorque = Mathf.Clamp(discSpeed * corner.SpinInertia / .017f + drive, -brakeLimit, brakeLimit);
                disc.AddTorque(-axis * discTorque);
                caliper.AddTorque(axis * discTorque);
            }
            if (driveline == null) ApplyFallbackWheelTorque(corner, i, axis, drive, wheelSpeed, dt);
            ApplyTyre(corner,axis,wheelSpeed,dt);
        }
    }

    private void ApplyFallbackWheelTorque(Corner corner, int index, Vector3 axis, float drive, float wheelSpeed, float dt)
    {
        float torque = drive - .065f * wheelSpeed;
        if (corner.Brake == null)
        {
            float limit = pedals.Pressure * tuning.BrakeTorque(index < 2);
            torque -= Mathf.Clamp(wheelSpeed * corner.SpinInertia / dt, -limit, limit);
        }
        corner.Wheel.AddTorque(axis * torque);
        corner.Hub.AddTorque(-axis * torque);
    }

    private void StepCrank(float dt, bool reverse, bool clutchPedal, float engineIntegrity, Vector2 wheelSpeed)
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
        if (!reverse && shiftTime == 0f && driveline.MainConnected)
        {
            float gearRpm = propSpeed * tuning.gearRatios[Gear - 1] * ToRpm;
            if (pedals.Throttle > .32f && gearRpm > tuning.redlineRpm - 510f && Gear < tuning.gearRatios.Length)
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

        float limiter = 1f - Mathf.InverseLerp(tuning.redlineRpm - 510f, tuning.redlineRpm, EngineRpm);
        Torque = tuning.EngineTorque(EngineRpm) * pedals.Throttle * limiter * engineIntegrity;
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

    private float UpdateFallbackPowertrain(float dt,float throttle,bool reverse,bool brake,float rearSpeed,float roadSpeed)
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
        var contact=corner.Contact;
        if(!contact.Surface || Time.fixedTime-contact.SampleTime>dt*1.65f) return;
        Grounded=true;
        Vector3 right=Vector3.ProjectOnPlane(axis,contact.Normal).normalized;
        Vector3 forward=Vector3.Cross(right,contact.Normal);
        var roadBody = contact.Surface.attachedRigidbody;
        Vector3 road=roadBody ? roadBody.GetPointVelocity(contact.Point):Vector3.zero;
        Vector3 relative=corner.Wheel.linearVelocity-road;
        float lateral=Vector3.Dot(relative,right);
        float rolling=Vector3.Dot(relative,forward);
        float longitudinal=corner.Radius*wheelSpeed-rolling;
        var surface=contact.Surface.TryGetComponent<SprintRoadSurface>(out var roadSurface)?
            roadSurface.Surface:SprintRoadSurface.Kind.Asphalt;
        float nominal=corner.StaticLoad+(HubMass+WheelMass)*Physics.gravity.magnitude;
        float sample=Mathf.Clamp(contact.Load,nominal*.45f,nominal*1.72f);
        if(corner.FilteredLoad<=0f)corner.FilteredLoad=nominal;
        corner.FilteredLoad=Mathf.Lerp(corner.FilteredLoad,sample,1f-Mathf.Exp(-18f*dt));
        float normalForce=corner.FilteredLoad;
        float limit=normalForce*compound.Friction(surface)*1.19f*tuning.grip;
        // Bound the explicit friction step by the impulse that cancels slip.
        float inertiaInverse=corner.Radius*corner.Radius/corner.SpinInertia+1f/(body.mass*.25f+WheelMass);
        float forceLimit=Mathf.Abs(longitudinal)/Mathf.Max(.0001f,dt*inertiaInverse);
        float driveForce=Mathf.Clamp(longitudinal*2700f,-forceLimit,forceLimit);
        float sideForce=-lateral*2400f;
        var forces=Vector2.ClampMagnitude(new Vector2(driveForce,sideForce),limit);
        Vector3 force = forward*forces.x + right*forces.y;
        corner.Wheel.AddForceAtPosition(force,corner.Wheel.worldCenterOfMass-contact.Normal*corner.Radius);
        if (roadBody && !roadBody.isKinematic) roadBody.AddForceAtPosition(-force, contact.Point);
        Slip=Mathf.Max(Slip,(Mathf.Abs(lateral)+Mathf.Abs(longitudinal))/Mathf.Max(4f,Mathf.Abs(rolling)));
    }

    private static float WheelSpeed(Corner corner) => corner.Bearing?
        Vector3.Dot(corner.Wheel.angularVelocity-corner.Hub.angularVelocity,corner.Hub.rotation * Vector3.right):0f;

    internal void UpdateVisuals()
    {
        foreach(var corner in corners)
        {
            corner.Visual.SetPositionAndRotation(corner.Wheel.transform.position,corner.Wheel.transform.rotation);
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
            corner.FilteredLoad=0f;
            corner.PhysicalSuspension?.ResetPose();
        }
        Gear=1;
        shiftTime=clutchEngagement=clutchTorque=Torque=Slip=0f;
        reverseSelected = false;
        engineSpeed=IdleRpm/ToRpm;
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
        foreach(var mesh in brakeShapes)UnityEngine.Object.Destroy(mesh);
        UnityEngine.Object.Destroy(material);
    }

    private static void DestroyBody(Rigidbody rigid)
    {
        if (!rigid) return;
        rigid.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(rigid.gameObject);
    }

    private static Mesh TyreShape(float radius,float width,float shoulder=.87f,string name="Convex physical tyre")
    {
        const int segments=24;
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
