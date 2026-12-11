using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

internal sealed class SprintWheelColliderChassis : ISprintChassis
{
    private sealed class Wheel
    {
        internal WheelCollider Collider;
        internal SphereCollider ImpactShape;
        internal Transform Visual;
        internal SprintTire Tire;
        internal Vector3 Rest, MountDamage, AppliedDamage;
        internal float Radius, StaticLoad, Integrity = 1f;

        internal float Toe => Mathf.Clamp(AppliedDamage.x * 23f + AppliedDamage.z * Mathf.Sign(Rest.x) * 45f, -7f, 7f);
        internal float SurfaceGrip = -1f;
        internal SprintMechanicalChassis.GroundContact Ground;
        internal GameObject Debris;
    }

    private const float WheelMass = 22f;
    private const float SuspensionTarget = .46f;
    private const float MaximumMountOffset = .16f;
    private readonly SprintVehicle vehicle;
    private readonly Rigidbody body;
    private readonly SprintCarDefinition car;
    private readonly SprintTireCompound compound;
    private readonly SprintChassisSetup setup;
    private readonly SprintMechanicalDriveline driveline;
    private readonly SprintMechanicalPedals pedals = new();
    private readonly Wheel[] wheels = new Wheel[4];
    private readonly Transform root;
    private readonly SprintVehicleAssetRig assetRig;
    private float steerAngle, driveThrottle, frontIntegrity = 1f, rearIntegrity = 1f;

    public int Gear => driveline.Gear;
    public float EngineRpm => driveline.EngineRpm;
    public float Torque => driveline.Torque;
    public float Slip { get; private set; }
    public float RoughRoadAudio { get; private set; }
    public bool Grounded { get; private set; }
    public float Throttle => driveThrottle;
    public float BrakePressure => pedals.Pressure;
    public float BrakePedalTravel => pedals.BrakeTravel;
    public float AcceleratorTravel => pedals.AcceleratorTravel;
    public float ColumnDegrees => steerAngle * 12f;
    public bool HasPhysicalCarriers => false;
    public float SeparatedMass { get; private set; }
    public IReadOnlyList<Collider> ContactShapes => Array.Empty<Collider>();
    public bool CanSelectDirection => Mathf.Abs(LongitudinalSpeed) < 1.2f;
    public Vector2 RearOutputTorque => new(wheels[2].Collider.motorTorque, wheels[3].Collider.motorTorque);
    public bool HasFlat => Array.Exists(wheels, wheel => wheel.Tire.Flat);
    public int FailedMountCount => (int)(SeparatedMass / WheelMass);
    public bool DriveInterrupted => !HasDrive(0) && !HasDrive(1) && !HasDrive(2) && !HasDrive(3);

    private float LongitudinalSpeed => Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);

    internal SprintWheelColliderChassis(SprintVehicle vehicle, SprintCarDefinition car, SprintTireCompound compound,
        SprintChassisSetup setup, Transform[] visuals, Vector3[] mounts)
    {
        this.vehicle = vehicle;
        body = vehicle.Body;
        this.car = car;
        this.compound = compound;
        this.setup = setup;
        if (visuals[0]) assetRig = visuals[0].GetComponentInParent<SprintVehicleAssetRig>();
        driveline = new SprintMechanicalDriveline(car);
        root = new GameObject("WheelCollider chassis").transform;
        root.SetParent(vehicle.transform, false);
        for (int index = 0; index < wheels.Length; index++)
        {
            bool front = index < 2;
            float radius = front ? car.frontWheelRadius : car.rearWheelRadius;
            float travel = (front ? car.frontSuspensionTravel : car.rearSuspensionTravel) * .78f;
            float supportedMass = car.mass * .5f * (front ? car.frontMassBalance : 1f - car.frontMassBalance);
            float springSetting = front ? setup.FrontSpring : setup.RearSpring;
            float angularFrequency = Mathf.Max(1.85f, car.SpringFrequency(front)) * Mathf.Sqrt(springSetting) * (2f * Mathf.PI);
            float compression = Physics.gravity.magnitude / (angularFrequency * angularFrequency);
            var wheel = new Wheel
            {
                Radius = radius,
                Rest = mounts[index],
                Visual = visuals[index],
                Tire = new SprintTire(radius, visuals[index]),
                StaticLoad = supportedMass * Physics.gravity.magnitude
            };
            wheels[index] = wheel;

            var mount = new GameObject("Suspension " + index).transform;
            mount.SetParent(root, false);
            mount.localPosition = wheel.Rest + Vector3.up * (travel * (1f - SuspensionTarget) - compression);
            wheel.Collider = mount.gameObject.AddComponent<WheelCollider>();
            wheel.Collider.radius = radius;
            wheel.Collider.mass = WheelMass;
            wheel.Collider.suspensionDistance = travel;
            wheel.Collider.suspensionSpring = new JointSpring
            {
                spring = supportedMass * angularFrequency * angularFrequency,
                damper = 2f * supportedMass * angularFrequency * car.suspensionDampingRatio,
                targetPosition = SuspensionTarget
            };
            wheel.Collider.sprungMass = supportedMass;
            wheel.Collider.forceAppPointDistance = .22f;
            wheel.Collider.wheelDampingRate = .8f;
            SetGrip(wheel, car.grip * compound.DryFriction);

            // Rim-sized compound collision shape for lateral strikes. The suspension ray
            // carries the vehicle; this shape sits above the tread's normal ground contact.
            var rim = new GameObject("Wheel impact " + index).transform;
            rim.SetParent(root, false);
            rim.localPosition = wheel.Rest + Vector3.up * (radius * .18f);
            wheel.ImpactShape = rim.gameObject.AddComponent<SphereCollider>();
            wheel.ImpactShape.radius = radius * .60f;
            wheel.ImpactShape.sharedMaterial = vehicle.GetComponent<BoxCollider>()?.sharedMaterial;
        }
        wheels[0].Collider.ConfigureVehicleSubsteps(7f, 5, 3);
        body.ResetInertiaTensor();
    }

    public void Step(float dt, float accelerator, bool brake, bool reverse, bool clutchPedal, bool lineLock,
        float steer, float maximum, float engineIntegrity, float frontIntegrity, float rearIntegrity)
    {
        this.frontIntegrity = frontIntegrity;
        this.rearIntegrity = rearIntegrity;
        pedals.Step(accelerator, brake, dt);
        driveThrottle = Mathf.Lerp(driveThrottle, accelerator, 1f - Mathf.Exp(-24f * dt));
        float speed = Mathf.Abs(LongitudinalSpeed);
        float steeringRange = Mathf.Lerp(maximum * .92f, maximum * .27f, Mathf.InverseLerp(7f, 36f, speed));
        steerAngle = Mathf.MoveTowards(steerAngle, steer * steeringRange, setup.SteeringRate * 125f * dt);
        float roadSpeed = LongitudinalSpeed / Mathf.Lerp(car.rearWheelRadius, car.frontWheelRadius, car.frontDrive);
        // Vehicle speed keeps unloaded or spinning wheels from holding the engine at the limiter.
        float torque = driveline.Step(dt, driveThrottle, reverse, clutchPedal || DriveInterrupted, lineLock,
            roadSpeed, roadSpeed, engineIntegrity);
        Grounded = false;
        Slip = 0f;
        int roadContacts = 0, roughContacts = 0;
        for (int index = 0; index < wheels.Length; index++)
        {
            var wheel = wheels[index];
            if (!wheel.Collider.enabled) continue;
            bool front = index < 2;
            wheel.AppliedDamage = Vector3.MoveTowards(wheel.AppliedDamage, wheel.MountDamage, .85f * dt);
            wheel.Collider.center = wheel.AppliedDamage;
            wheel.ImpactShape.center = wheel.AppliedDamage;
            wheel.Collider.steerAngle = (front ? steerAngle : 0f) + wheel.Toe;

            bool grounded = wheel.Collider.GetGroundHit(out var contact);
            wheel.Ground = grounded ? new SprintMechanicalChassis.GroundContact(contact.collider, contact.point, contact.normal,
                contact.force, contact.sidewaysSlip, contact.forwardSlip) : default;
            var surface = grounded && contact.collider.TryGetComponent<SprintRoadSurface>(out var road)
                ? road.Surface : SprintRoadSurface.Kind.Asphalt;
            if (grounded)
            {
                Grounded = true;
                roadContacts++;
                if (surface != SprintRoadSurface.Kind.Asphalt) roughContacts++;
                Slip = Mathf.Max(Slip, Mathf.Abs(contact.forwardSlip) + Mathf.Abs(contact.sidewaysSlip));
            }
            wheel.Tire.Step(grounded, grounded ? contact.normal : body.rotation * Vector3.up,
                grounded ? contact.force / wheel.StaticLoad : 0f, dt);
            float pressureLoss = wheel.Tire.PressureLoss;
            wheel.Collider.radius = wheel.Radius * Mathf.Lerp(1f, .9f, pressureLoss);
            SetGrip(wheel, car.grip * compound.Friction(surface) * Mathf.Lerp(1f, .48f, pressureLoss) *
                Mathf.Lerp(.78f, 1f, wheel.Integrity));

            float output = torque * DriveShare(index) * DriveIntegrity(index) * .5f;
            if (!lineLock && output * (reverse ? -1f : 1f) > 0f)
            {
                float normalLoad = grounded
                    ? Mathf.Clamp(Mathf.Lerp(wheel.StaticLoad, contact.force, .45f), wheel.StaticLoad * .75f, wheel.StaticLoad * 1.35f)
                    : wheel.StaticLoad * .25f;
                float limit = normalLoad * wheel.Collider.radius * wheel.SurfaceGrip * 1.56f;
                output = Mathf.Clamp(output, -limit, limit);
            }
            wheel.Collider.motorTorque = output;
            float brakeScale = !lineLock && speed > 5f && grounded
                ? Mathf.Lerp(1f, .35f, Mathf.InverseLerp(.30f, .65f, Mathf.Abs(contact.forwardSlip))) : 1f;
            // Release the native brake completely after the filtered pedal reaches rest.
            wheel.Collider.brakeTorque = (lineLock && !front) || pedals.Pressure < .003f ? 0f :
                car.BrakeTorque(front) * setup.BrakePressure * pedals.Pressure * brakeScale;
        }
        RoughRoadAudio = roadContacts > 0 ? (float)roughContacts / roadContacts : 0f;
    }

    private static void SetGrip(Wheel wheel, float grip)
    {
        if (Mathf.Abs(wheel.SurfaceGrip - grip) < .002f) return;
        wheel.SurfaceGrip = grip;
        wheel.Collider.forwardFriction = new WheelFrictionCurve
        {
            extremumSlip = .24f, extremumValue = 1.49f, asymptoteSlip = .65f, asymptoteValue = 1.05f, stiffness = grip
        };
        wheel.Collider.sidewaysFriction = new WheelFrictionCurve
        {
            extremumSlip = .22f, extremumValue = 1.23f, asymptoteSlip = .55f, asymptoteValue = .83f, stiffness = grip
        };
    }

    private float DriveShare(int index) => index < 2 ? car.frontDrive : 1f - car.frontDrive;
    private float DriveIntegrity(int index) => index < 2 ? frontIntegrity : rearIntegrity;
    private bool HasDrive(int index) => wheels[index].Collider.enabled && DriveShare(index) * DriveIntegrity(index) > .001f;

    internal void ApplyImpact(Vector3 point, Vector3 inward, float reach, float depth, float speed, float deltaSpeed, bool pressure)
    {
        foreach (var wheel in wheels)
        {
            if (!wheel.Collider.enabled) continue;
            float distance = Vector3.Distance(point, wheel.Rest + wheel.MountDamage);
            float influence = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(wheel.Radius * .65f, reach + .15f, distance));
            float stroke = depth * influence;
            if (stroke < .005f) continue;

            wheel.MountDamage = Vector3.ClampMagnitude(wheel.MountDamage + inward * (stroke * .48f), MaximumMountOffset);
            wheel.Integrity = Mathf.Max(0f, wheel.Integrity - stroke * 1.7f);

            bool direct = distance < wheel.Radius + .28f;
            bool crush = pressure && direct && stroke >= .20f;
            bool hardStrike = !pressure && direct && speed > 14f * compound.ImpactTolerance && deltaSpeed > 4f;
            if (crush || hardStrike) wheel.Tire.Puncture();

            // Wear can bend a mount, but separating the wheel requires a severe, local load.
            bool severeStrike = hardStrike && speed > 23f * compound.ImpactTolerance && deltaSpeed > 9f && stroke > .08f;
            if ((crush || severeStrike) && (wheel.Integrity < .30f || stroke > .25f))
                ReleaseWheel(wheel);
        }
    }

    private void ReleaseWheel(Wheel wheel)
    {
        wheel.Collider.GetWorldPose(out var position, out var rotation);
        float spin = wheel.Collider.rpm * (2f * Mathf.PI / 60f);
        wheel.Collider.motorTorque = wheel.Collider.brakeTorque = 0f;
        wheel.Collider.enabled = wheel.ImpactShape.enabled = false;
        wheel.Ground = default;
        wheel.Debris = Object.Instantiate(wheel.Visual.gameObject, position, rotation);
        wheel.Debris.name = "Detached " + wheel.Visual.name;
        wheel.Debris.transform.localScale = wheel.Visual.lossyScale;
        var shape = wheel.Debris.AddComponent<SphereCollider>();
        shape.radius = wheel.Radius * .90f / Mathf.Max(.001f, Mathf.Abs(wheel.Debris.transform.lossyScale.y));
        var debrisBody = wheel.Debris.AddComponent<Rigidbody>();
        debrisBody.mass = WheelMass;
        debrisBody.maxAngularVelocity = 180f;
        debrisBody.interpolation = RigidbodyInterpolation.Interpolate;
        debrisBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        debrisBody.linearVelocity = body.GetPointVelocity(position);
        debrisBody.angularVelocity = body.angularVelocity + rotation * Vector3.right * spin;
        wheel.Visual.gameObject.SetActive(false);
        wheel.Debris.AddComponent<SprintLooseVehiclePart>().Release(new Collider[] { shape }, vehicle.ContactShapes(), null);
        body.mass -= WheelMass;
        SeparatedMass += WheelMass;
        body.ResetInertiaTensor();
    }

    public int WheelCondition(int index)
    {
        var wheel = wheels[index];
        if (!wheel.Collider.enabled) return 3;
        if (wheel.Tire.Flat) return 2;
        return wheel.MountDamage.sqrMagnitude > .018f * .018f || (DriveShare(index) > .001f && !HasDrive(index)) ? 1 : 0;
    }

    public bool TryGetGround(int index, out SprintMechanicalChassis.GroundContact contact)
    {
        contact = wheels[index].Ground;
        return contact.Surface;
    }

    public float IndicatedSpeed => Mathf.Abs(LongitudinalSpeed);

    public void ResetPose()
    {
        driveline.Reset();
        pedals.Reset();
        steerAngle = driveThrottle = Slip = RoughRoadAudio = 0f;
        Grounded = false;
        foreach (var wheel in wheels)
        {
            wheel.Ground = default;
            if (!wheel.Collider.enabled) continue;
            wheel.Collider.motorTorque = 0f;
            wheel.Collider.brakeTorque = 0f;
            wheel.Collider.rotationSpeed = 0f;
            wheel.Collider.steerAngle = wheel.Toe;
        }
    }

    public void UpdateVisuals()
    {
        for (int index = 0; index < wheels.Length; index++)
        {
            var wheel = wheels[index];
            if (!wheel.Collider.enabled) continue;
            wheel.Collider.GetWorldPose(out var position, out var rotation);
            wheel.Visual.SetPositionAndRotation(position, rotation);
            if (assetRig)
            {
                var nonRolling = wheel.Collider.transform.rotation * Quaternion.AngleAxis(wheel.Collider.steerAngle, Vector3.up);
                var rollingUp = Quaternion.Inverse(nonRolling) * rotation * Vector3.up;
                float roll = Vector3.SignedAngle(Vector3.up, rollingUp, Vector3.right);
                assetRig.FollowWheelCollider(index, position, nonRolling, roll);
            }
            if (wheel.Tire.Flat) wheel.Tire.Render();
        }
    }

    public void Dispose()
    {
        if (root) root.gameObject.SetActive(false);
        foreach (var wheel in wheels)
        {
            if (wheel.Debris)
            {
                wheel.Debris.SetActive(false);
                Object.Destroy(wheel.Debris);
            }
            wheel.Tire.Dispose();
            if (wheel.Visual) wheel.Visual.gameObject.SetActive(true);
        }
        if (body) body.mass += SeparatedMass;
        if (root) Object.Destroy(root.gameObject);
    }
}
