using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public sealed class SprintVehicle : MonoBehaviour
{
    [SerializeField] private WheelCollider[] wheels;
    [SerializeField] private Transform[] wheelVisuals;
    [SerializeField] private PhysicsMaterial asphalt;
    [SerializeField] private SprintCarDefinition[] garage;
    [SerializeField] private SprintCarDefinition opponentDefinition;
    private SprintCarDefinition tuning;
    private SprintTireCompound compound;
    private SprintVehicleDamage damage;
    private SprintMechanicalChassis mechanical;
    private float mechanicalPreviousStep;
    private bool reversePedalHeld;
    public bool UsesMechanicalChassis => mechanical != null;
    public bool CanUseMechanicalChassis => tuning && tuning.model && !tuning.electricDrive;

    public SprintCarDefinition Tuning => tuning;
    public float Wheelbase => Mathf.Abs(wheels[0].transform.localPosition.z - wheels[2].transform.localPosition.z);
    public float MaximumSteeringAngle => 34f * (tuning ? tuning.steeringResponse : 1f);
    public float SteeringLockAtSpeed(float speed)
    {
        float speedFactor = Mathf.Max(0f, speed - 4f) / 16f;
        const float minimumFraction = .105f;
        return MaximumSteeringAngle * (minimumFraction + (1f - minimumFraction) /
            (1f + Mathf.Pow(speedFactor, 1.58f)));
    }

    private const float ReverseShiftDelay = .26f;
    private const float IdleRpm = 950f;
    public static float SpringFrequency(bool front, SprintCarDefinition car) => car.SpringFrequency(front);
    public const float PeakLateral = 1.18f;
    public static float AxleGrip(bool front, SprintCarDefinition car) => (front ? 1.96f : 2.09f) * car.grip;
    private readonly float[] traction = { 1f, 1f, 1f, 1f };
    private readonly float[] suspension = new float[4];
    private readonly bool[] contacts = new bool[4];
    private readonly Vector3[] wheelMounts = new Vector3[4];
    private readonly Vector3[] wheelDamageOffset = new Vector3[4];
    private readonly float[] wheelToe = new float[4];
    private Rigidbody body;
    private float steerAngle, shiftHold, appliedTorque, brakePressure, shiftTimer;
    private Vector3 lastVelocity;
    private SprintVehicleLighting vehicleLighting;
    private SprintVehiclePresentation presentation;
    private PhysicsMaterial bodyContactMaterial;
    private readonly Collider[] previousGround = new Collider[4];
    private readonly SprintRoadSurface.Kind[] surfaces = new SprintRoadSurface.Kind[4];

    public Rigidbody Body => body ? body : (body = GetComponent<Rigidbody>());
    public Transform DriverEye => presentation ? presentation.DriverEye : null;
    private readonly SprintTire[] tires = new SprintTire[4];
    private readonly float[] spin = new float[4];
    private readonly float[] visualTravel = new float[4];
    public bool HasFlat => System.Array.Exists(tires,t => t != null && t.Flat);
    public float Speed => Body.linearVelocity.magnitude;
    public bool Grounded { get; private set; }
    public bool ReverseEngaged { get; private set; }
    public int Gear { get; private set; } = 1;
    public float EngineRpm { get; private set; } = IdleRpm;
    public float EngineLoad { get; private set; }
    public float TireSlip { get; private set; }
    public float BrakeLoad => brakePressure;
    public Vector3 LocalAcceleration { get; private set; }
    public Vector3 ImpactKick => damage ? damage.ImpactKick : Vector3.zero;
    public SprintVehicleLighting Lights => vehicleLighting;
    public float DeliveredTorque { get; private set; }
    public SprintVehicleDamage Damage => damage;
    internal int MechanicalFailedMountCount => mechanical?.FailedMountCount ?? 0;
    internal float MechanicalSeparatedMass => mechanical?.SeparatedMass ?? 0f;
    internal bool HasPhysicalDriveline => mechanical?.HasPhysicalDriveline ?? false;
    internal bool HasPhysicalCarriers => mechanical?.HasPhysicalCarriers ?? false;
    internal Vector2? MechanicalRearTorque => mechanical?.RearOutputTorque;
    public int WheelCondition(int index) => mechanical != null ?
        (!mechanical.WheelAttached(index) ? 3 : mechanical.WheelSteeringConnected(index) &&
            mechanical.WheelBrakeConnected(index) && mechanical.WheelDriveConnected(index) && !mechanical.AlignmentDamaged(index) ? 0 : 1) :
        !wheels[index].enabled ? 3 : tires[index]?.Flat == true ? 2 : wheelDamageOffset[index].sqrMagnitude > .0001f ? 1 : 0;


    private void Awake()
    {
        tuning = garage != null && garage.Length > 0
            ? garage[SprintCarDefinition.SelectedIndex(garage.Length)] : opponentDefinition;
        if (!tuning) tuning = ScriptableObject.CreateInstance<SprintCarDefinition>();
        compound = garage != null && garage.Length > 0 ? SprintTireCompound.For(tuning) : SprintTireCompound.Options[1];
        var bodywork = tuning.model ? ConfigureModel(tuning) : transform.Find("Mid-engine Supercar");
        Body.mass = tuning.mass;
        Body.angularDamping = .22f;
        Body.linearDamping = .0015f;
        Body.maxDepenetrationVelocity = 3.2f;
        Body.solverIterations = 10;
        Body.solverVelocityIterations = 4;
        Body.maxLinearVelocity = Mathf.Max(Body.maxLinearVelocity, tuning.topSpeedKph / 3.6f * 1.15f);
        float balance = Mathf.Lerp(wheels[2].transform.localPosition.z, wheels[0].transform.localPosition.z, tuning.frontMassBalance);
        Body.centerOfMass = new Vector3(0,tuning.centerOfMassHeight,balance);
        Body.maxAngularVelocity = 25f;
        if (bodywork)
        {
            bodyContactMaterial = new PhysicsMaterial("Body contact")
            {
                dynamicFriction = .22f, staticFriction = .27f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            foreach (var collider in GetComponents<Collider>())
                if (!(collider is WheelCollider)) collider.sharedMaterial = bodyContactMaterial;
            damage = gameObject.AddComponent<SprintVehicleDamage>();
            damage.Bind(bodywork, wheelVisuals, wheels, vehicleLighting);
        }
        Body.ResetInertiaTensor();
        wheels[0].ConfigureVehicleSubsteps(12f, 14, 12);
        for (int i = 0; i < wheels.Length; i++)
        {
            var wheel = wheels[i];
            wheelMounts[i] = wheel.transform.localPosition;
            wheel.suspensionDistance = i < 2 ? tuning.frontSuspensionTravel : tuning.rearSuspensionTravel;
            wheel.forceAppPointDistance = .25f;
            // Rolling losses are modeled separately from bearing drag.
            wheel.wheelDampingRate = .06f;
            wheel.ResetSprungMasses();
            float sprungMass = wheel.sprungMass;
            float frequency = SpringFrequency(i < 2, tuning);
            float angularFrequency = 2f * Mathf.PI * frequency;
            var spring = wheel.suspensionSpring;
            spring.spring = sprungMass * angularFrequency * angularFrequency;
            spring.damper = 2f * tuning.suspensionDampingRatio * sprungMass * angularFrequency;
            spring.targetPosition = .49f;
            wheel.suspensionSpring = spring;
            tires[i] = new SprintTire(wheel,wheelVisuals[i]);
        }
    }

    private Transform ConfigureModel(SprintCarDefinition selected)
    {
        var currentBodywork = transform.Find("Mid-engine Supercar");
        var currentWheels = transform.Find("Wheel visuals");
        // Older rival prefabs store their body panels directly under the vehicle.
        foreach (Transform child in transform)
            if (child.TryGetComponent<MeshRenderer>(out var legacyPanel))
                legacyPanel.enabled = false;
        var model = Instantiate(selected.model, transform, false).transform;
        SprintCarPaint.Apply(model.gameObject, selected);
        model.name = selected.displayName;
        vehicleLighting = model.GetComponent<SprintVehicleLighting>();
        presentation = model.GetComponent<SprintVehiclePresentation>();
        var rotating = model.Find("Wheel visuals");
        if (currentBodywork) currentBodywork.gameObject.SetActive(false);
        if (currentWheels) currentWheels.gameObject.SetActive(false);
        for (int i = 0; i < wheels.Length; i++)
        {
            wheelVisuals[i] = rotating.GetChild(i);
            float radius = i < 2 ? selected.frontWheelRadius : selected.rearWheelRadius;
            wheels[i].radius = radius;
            wheels[i].transform.localPosition = wheelVisuals[i].localPosition + Vector3.up * (i < 2 ? .15f : .16f);
        }

        float width = selected.collisionWidth / 1.74f;
        float length = selected.collisionLength / 4.33f;
        var shapeScale = new Vector3(width, 1f, length);
        foreach (var box in GetComponents<BoxCollider>())
        {
            box.center = Vector3.Scale(box.center, shapeScale);
            box.size = Vector3.Scale(box.size, shapeScale);
        }
        foreach (var corner in GetComponents<SphereCollider>())
            corner.center = Vector3.Scale(corner.center, shapeScale);

        bool player = garage != null && garage.Length > 0;
        bool lightsOn = false;
        foreach (Transform child in transform)
        {
            if (child.name != "Headlamp") continue;
            Vector3 position = child.localPosition;
            position.z *= length;
            child.localPosition = position;
            if (child.TryGetComponent<Light>(out var lamp) && lamp.enabled)
            {
                lightsOn = true;
                if (player && presentation) lamp.enabled = false;
            }
        }
        if (vehicleLighting) vehicleLighting.ConfigureIllumination(player,lightsOn);
        return model.Find("Bodywork");
    }

    public void RepairDamage()
    {
        if(mechanical != null)
        {
            // Rebuild failed joints and align the unsprung masses at the current pose.
            StopMechanical();
            if (damage) damage.Repair();
            StartMechanical();
            return;
        }
        if (damage) damage.Repair();
        for (int i = 0; i < wheels.Length; i++)
        {
            tires[i]?.Repair();
            wheelDamageOffset[i] = Vector3.zero;
            wheelToe[i] = 0f;
            wheels[i].transform.localPosition = wheelMounts[i];
        }
    }

    internal bool ToggleMechanicalChassis()
    {
        if(!CanUseMechanicalChassis) return false;
        if(mechanical != null) StopMechanical();
        else
        {
            RepairDamage();
            StartMechanical();
        }
        return true;
    }

    private void StartMechanical()
    {
        foreach(var wheel in wheels) wheel.enabled=false;
        if(damage) damage.SetWheelContactEnabled(false);
        mechanical=new SprintMechanicalChassis(Body,tuning,compound,wheelVisuals,wheelMounts,GetComponentsInChildren<Collider>());
        mechanicalPreviousStep = Time.fixedDeltaTime;
        if (mechanical.HasPhysicalDriveline)
            Time.fixedDeltaTime = Mathf.Min(mechanicalPreviousStep, 1f / 150f);
    }

    private void StopMechanical()
    {
        mechanical.Dispose();
        mechanical=null;
        Time.fixedDeltaTime = mechanicalPreviousStep;
        foreach(var wheel in wheels) wheel.enabled=true;
        if(damage) damage.SetWheelContactEnabled(true);
    }

    internal void BendSuspension(Vector3 point, Vector3 normal, float severity)
    {
        if (severity < .36f) return;
        Vector3 local = transform.InverseTransformPoint(point);
        Vector3 direction = transform.InverseTransformDirection(normal);
        for (int i = 0; i < wheels.Length; i++)
        {
            if (!wheels[i].enabled) continue;
            float distance = Vector3.Distance(local, wheelMounts[i] - Vector3.up * .17f);
            float weight = (1f - Mathf.InverseLerp(.12f, 1.1f, distance)) * severity;
            if (weight < .18f) continue;
            Vector3 displacement = (direction + Vector3.up * .18f) * (.20f * weight);
            wheelDamageOffset[i] = Vector3.ClampMagnitude(wheelDamageOffset[i] + displacement, .26f);
            wheels[i].transform.localPosition = wheelMounts[i] + wheelDamageOffset[i];
            wheelToe[i] = Mathf.Clamp(wheelToe[i] + (direction.x * .7f + direction.z * Mathf.Sign(wheelMounts[i].x)) * weight * 9f, -13f, 13f);
        }
    }

    public void ResetPose(Vector3 position, Quaternion rotation)
    {
        Body.linearVelocity = Vector3.zero;
        lastVelocity = LocalAcceleration = Vector3.zero;
        Body.angularVelocity = Vector3.zero;
        Body.position = position;
        Body.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        steerAngle = shiftHold = appliedTorque = shiftTimer = 0f;
        brakePressure = 1f;
        ReverseEngaged = false;
        reversePedalHeld = false;
        Gear = 1;
        EngineRpm = IdleRpm;
        EngineLoad = TireSlip = 0f;
        DeliveredTorque = 0f;
        for (int i = 0; i < wheels.Length; i++)
        {
            traction[i] = 1f;
            previousGround[i] = null;
            suspension[i] = 1f;
            wheels[i].motorTorque = 0f;
            wheels[i].brakeTorque = 2150f;
            wheels[i].steerAngle = 0f;
        }
        mechanical?.ResetPose();
    }

    public void Drive(float dt, bool throttle, bool brake, float steering, bool allowReverse = true)
    {
        Vector3 velocity = Body.linearVelocity;
        Vector3 acceleration = transform.InverseTransformDirection(Vector3.ClampMagnitude((velocity - lastVelocity) / Mathf.Max(dt, .001f), 34f));
        lastVelocity = velocity;
        LocalAcceleration = Vector3.Lerp(LocalAcceleration, acceleration, 1f - Mathf.Exp(-8f * dt));
        float speed = velocity.magnitude;
        float longitudinal = Vector3.Dot(velocity, transform.forward);
        if (mechanical != null)
        {
            DriveMechanical(dt, throttle, brake, steering, allowReverse, velocity, speed, longitudinal);
            return;
        }
        bool requestsReverse = allowReverse && brake && !throttle;
        if (requestsReverse && !ReverseEngaged && Mathf.Abs(longitudinal) < .64f && speed < 1.35f)
        {
            shiftHold += dt;
            ReverseEngaged = shiftHold >= ReverseShiftDelay;
        }
        else
        {
            shiftHold = 0f;
        }

        bool changingToDrive = ReverseEngaged && throttle && !brake;
        if (!allowReverse || (changingToDrive && longitudinal > -.62f)) ReverseEngaged = false;
        bool reversing = requestsReverse && ReverseEngaged;
        bool braking = (brake && !reversing) || (changingToDrive && ReverseEngaged);
        bool driving = !braking && !ReverseEngaged && throttle;

        float maxSteer = Mathf.Min(ReverseEngaged ? 30f : MaximumSteeringAngle,
            SteeringLockAtSpeed(Mathf.Abs(longitudinal)));
        float targetAngle = Mathf.Clamp(steering, -1f, 1f) * maxSteer;
        steerAngle = StepSteering(steerAngle, targetAngle, Mathf.Abs(longitudinal), dt);
        SteerFrontWheels(steerAngle);
        for (int i = 0; i < wheels.Length; i++)
            wheels[i].steerAngle = (i < 2 ? wheels[i].steerAngle : 0f) + wheelToe[i];

        UpdateEngine(dt, longitudinal, driving || reversing);
        float speedRatio = Mathf.Abs(longitudinal) * 3.6f / Mathf.Max(tuning.topSpeedKph, 1f);
        float crankTorque = tuning.EngineTorque(EngineRpm);
        float engineCurve = crankTorque / tuning.peakTorqueNm;
        float axleTorque = crankTorque * tuning.finalDrive * tuning.transmissionEfficiency;
        if (damage) axleTorque *= damage.EngineIntegrity;
        float driveTorque = axleTorque * tuning.gearRatios[Gear - 1] * (1f - Mathf.InverseLerp(.999f, 1f, speedRatio));
        if (shiftTimer > 0f) driveTorque *= Mathf.Lerp(1f, .40f, Mathf.Clamp01(shiftTimer / .115f));
        float reverseTorque = -axleTorque * tuning.reverseRatio * (1f - Mathf.InverseLerp(6f, 9f, Mathf.Abs(longitudinal)));
        float targetTorque = reversing ? reverseTorque : driving ? driveTorque : 0f;
        DeliveredTorque = driving || reversing ? crankTorque * (damage ? damage.PowerMultiplier : 1f) : 0f;
        if (braking || (targetTorque != 0f && Mathf.Sign(appliedTorque) != Mathf.Sign(targetTorque))) appliedTorque = 0f;
        appliedTorque = Mathf.MoveTowards(appliedTorque, targetTorque, tuning.peakTorqueNm * tuning.gearRatios[0] * tuning.finalDrive * (driving || reversing ? 5.2f : 8.8f) * dt);
        brakePressure = Mathf.MoveTowards(brakePressure, braking ? 1f : 0f, (braking ? 10f : 17f) * dt);

        int groundedWheels = 0;
        float rollingResistance = 0f;
        float slip = 0f;
        Vector3 groundNormal = Vector3.zero;
        Vector3 supportingNormal = Vector3.zero;
        int supportingWheels = 0;
        for (int i = 0; i < wheels.Length; i++)
        {
            var wheel = wheels[i];
            if (!wheel.enabled)
            {
                contacts[i] = false;
                suspension[i] = 1f;
                previousGround[i] = null;
                continue;
            }
            bool front = i < 2;
            bool touching = wheel.GetGroundHit(out var hit);
            contacts[i] = touching;
            tires[i].Step(touching,hit,dt);
            spin[i] = Mathf.Repeat(spin[i] + wheel.rpm * 6f * dt,360f);
            float longitudinalSlip = touching ? Mathf.Abs(hit.forwardSlip) : 0f;
            if (touching)
            {
                groundedWheels++;
                groundNormal += hit.normal;
                if (Vector3.Dot(hit.normal, -Physics.gravity.normalized) > .55f)
                {
                    supportingNormal += hit.normal;
                    supportingWheels++;
                }
                if (previousGround[i] != hit.collider)
                {
                    previousGround[i] = hit.collider;
                    surfaces[i] = hit.collider.TryGetComponent<SprintRoadSurface>(out var surface) ? surface.Surface :
                        asphalt && hit.collider.sharedMaterial == asphalt ? SprintRoadSurface.Kind.Asphalt :
                        SprintRoadSurface.Kind.Soil;
                }
                rollingResistance += RollingResistance(surfaces[i], speed);
                slip = Mathf.Max(slip, Mathf.Max(Mathf.Abs(hit.sidewaysSlip), longitudinalSlip * .58f));
                suspension[i] = Mathf.Clamp01((wheel.center.y - wheel.transform.InverseTransformPoint(hit.point).y -
                    wheel.radius) / wheel.suspensionDistance);
                ApplyBumpStop(wheel, hit, suspension[i]);
            }
            else
            {
                suspension[i] = 1f;
            }
            if (damage) damage.UpdateWheelContact(i, suspension[i]);

            float limitGrip = touching ? Mathf.Lerp(1f, .63f, Mathf.InverseLerp(.25f, .81f, longitudinalSlip)) : .28f;
            if (reversing) limitGrip = Mathf.Max(.73f, limitGrip);
            traction[i] = Mathf.MoveTowards(traction[i], limitGrip, (limitGrip < traction[i] ? 6.5f : 3.0f) * dt);
            float torqueShare = (front ? tuning.frontDrive : 1f - tuning.frontDrive) * .5f;
            wheel.motorTorque = appliedTorque * torqueShare * traction[i] * (damage ? damage.AxleIntegrity(front) : 1f);

            float brakeTorque = tuning.BrakeTorque(front);
            if (braking && speed > 6f && touching)
                brakeTorque *= Mathf.Lerp(1f, .66f, Mathf.InverseLerp(.43f, .91f, longitudinalSlip));
            float engineBraking = !driving && !reversing && !braking ?
                (18f + 145f * engineCurve * Mathf.InverseLerp(3f, 13f, speed) / Mathf.Sqrt(Gear)) * torqueShare : 0f;
            wheel.brakeTorque = brakePressure * brakeTorque + engineBraking;
            if (touching)
            {
                if (suspension[i] < .035f && hit.force > wheel.sprungMass * 9.81f * 12f * compound.ImpactTolerance &&
                    Vector3.Dot(Body.GetPointVelocity(hit.point),hit.normal) < -11f) tires[i].Puncture();
                float loadRatio = hit.force / Mathf.Max(wheel.sprungMass * Physics.gravity.magnitude, 1f);
                float loadGrip = Mathf.Lerp(1.09f, .88f, Mathf.InverseLerp(.42f, 1.65f, loadRatio));
                float combinedGrip = Mathf.Lerp(1f, .78f, Mathf.InverseLerp(.24f, .82f, longitudinalSlip));
                SetGrip(wheel, front, surfaces[i], loadGrip * (tires[i].Flat ? .42f : 1f), combinedGrip, dt);
            }
        }

        Grounded = groundedWheels > 0;
        TireSlip = Mathf.MoveTowards(TireSlip, groundedWheels > 0 ? slip : 0f, 4.3f * dt);
        if (speed > .1f)
        {
            float airflowAlongBody = Vector3.Dot(velocity,transform.forward);
            float crossflowSquared = Mathf.Clamp01(1f - airflowAlongBody*airflowAlongBody/(speed*speed));
            Body.AddForce(-velocity * (speed * tuning.aerodynamicDrag * (1f + crossflowSquared*1.6f)));
            float downforce = Mathf.Min(airflowAlongBody*airflowAlongBody*tuning.downforce,Body.mass*6.4f);
            if (Vector3.Dot(transform.up,Vector3.up) > .3f && airflowAlongBody > 0f)
            {
                // Split aero loads across the axle line so pitch and suspension react to the load.
                Body.AddForceAtPosition(-transform.up * (downforce*tuning.frontDownforceBalance),transform.TransformPoint(Vector3.forward * Wheelbase*.5f));
                Body.AddForceAtPosition(-transform.up * (downforce*(1f-tuning.frontDownforceBalance)),transform.TransformPoint(Vector3.back * Wheelbase*.5f));
            }
        }
        if (groundedWheels > 0)
        {
            Vector3 up = supportingWheels > 0 ? supportingNormal.normalized : groundNormal.normalized;
            Vector3 groundVelocity = Vector3.ProjectOnPlane(velocity, up);
            Body.AddForce(-groundVelocity.normalized *
                (Body.mass * Physics.gravity.magnitude * rollingResistance * compound.RollingResistance * .25f *
                Mathf.InverseLerp(0f, 2.5f, groundVelocity.magnitude)));
            ApplyAntiRoll(0, 1, 3500f);
            ApplyAntiRoll(2, 3, 2800f);
        }

    }

    private void DriveMechanical(float dt, bool accelerator, bool brake, float steering, bool allowReverse,
        Vector3 velocity, float speed, float longitudinal)
    {
        if (!allowReverse || accelerator && !brake && longitudinal > -1.7f)
            ReverseEngaged = false;
        if (!brake || accelerator || !allowReverse)
            reversePedalHeld = false;

        if (allowReverse && brake && !accelerator && !reversePedalHeld && Mathf.Abs(longitudinal) < .64f && speed < 1.35f)
        {
            shiftHold += dt;
            if (shiftHold >= ReverseShiftDelay)
                ReverseEngaged = reversePedalHeld = true;
        }
        else
        {
            shiftHold = 0f;
        }

        // W only moves the accelerator. While the car is still rolling backwards too
        // fast to select first, the simulated driver holds the clutch open.
        bool clutchPedal = accelerator && !brake && ReverseEngaged;
        float acceleratorCommand = accelerator ? 1f : reversePedalHeld ? .31f : 0f;
        mechanical.Step(dt, acceleratorCommand, brake && !reversePedalHeld, ReverseEngaged,
            clutchPedal, steering, MaximumSteeringAngle, damage ? damage.PowerMultiplier : 1f);
        brakePressure = mechanical.BrakePressure;
        Gear = mechanical.Gear;
        EngineRpm = mechanical.EngineRpm;
        DeliveredTorque = mechanical.Torque;
        Grounded = mechanical.Grounded;
        TireSlip = mechanical.Slip;
        EngineLoad = Mathf.MoveTowards(EngineLoad, Mathf.Max(.05f, mechanical.Throttle), 6.2f * dt);
        Body.AddForce(-velocity * (speed * tuning.aerodynamicDrag));
    }

    private static float StepSteering(float angle, float target, float speed, float dt)
    {
        float roadSpeed = Mathf.InverseLerp(8f, 58f, speed);
        float returnRate = Mathf.Lerp(260f, 200f, roadSpeed);
        float turnRate = Mathf.Lerp(230f, 145f, roadSpeed);

        if (target * angle < 0f)
        {
            float timeToCenter = Mathf.Abs(angle) / returnRate;
            if (dt <= timeToCenter)
                return Mathf.MoveTowards(angle, 0f, returnRate * dt);
            angle = 0f;
            dt -= timeToCenter;
        }

        if (Mathf.Abs(target) <= Mathf.Abs(angle))
            return Mathf.MoveTowards(angle, target, returnRate * dt);

        return Mathf.MoveTowards(angle, target, turnRate * dt);
    }

    private void SteerFrontWheels(float angle)
    {
        if (Mathf.Abs(angle) < .35f)
        {
            wheels[0].steerAngle = wheels[1].steerAngle = angle;
            return;
        }

        float wheelbase = Wheelbase;
        float halfAxle = Mathf.Abs(wheels[0].transform.localPosition.x);
        float turnRadius = wheelbase / Mathf.Tan(Mathf.Abs(angle) * Mathf.Deg2Rad);
        float inside = Mathf.Atan(wheelbase / (turnRadius - halfAxle)) * Mathf.Rad2Deg;
        float outside = Mathf.Atan(wheelbase / (turnRadius + halfAxle)) * Mathf.Rad2Deg;
        wheels[0].steerAngle = angle > 0 ? outside : -inside;
        wheels[1].steerAngle = angle > 0 ? inside : -outside;
    }

    private void UpdateEngine(float dt, float longitudinal, bool underLoad)
    {
        float roadRpm = Mathf.Abs(longitudinal) * 60f / (2f * Mathf.PI * (wheels[0].radius + wheels[2].radius) * .5f);
        float actualRpm = 0f;
        int attachedWheels = 0;
        for (int i = 0; i < wheels.Length; i++)
        {
            var wheel = wheels[i];
            if (!wheel.enabled || (i < 2 ? tuning.frontDrive : 1f - tuning.frontDrive) <= 0f) continue;
            actualRpm += Mathf.Abs(wheel.rpm);
            attachedWheels++;
        }
        actualRpm = attachedWheels > 0 ? actualRpm / attachedWheels : roadRpm;
        float wheelRpm = Mathf.Lerp(roadRpm, Mathf.Clamp(actualRpm, roadRpm * .66f, roadRpm + 135f), .27f);
        shiftTimer = Mathf.Max(0f, shiftTimer - dt);
        if (!ReverseEngaged && shiftTimer == 0f)
        {
            float rpmInGear = roadRpm * tuning.gearRatios[Gear - 1] * tuning.finalDrive;
            if (rpmInGear > tuning.redlineRpm - 250f && Gear < tuning.gearRatios.Length)
            {
                Gear++;
                shiftTimer = .115f;
            }
            else if (Gear > 1 && rpmInGear < (underLoad ? 3420f : 2640f))
            {
                Gear--;
                shiftTimer = .12f;
            }
        }

        float ratio = ReverseEngaged ? tuning.reverseRatio : tuning.gearRatios[Gear - 1];
        float idle = tuning.electricDrive ? 0f : underLoad ? 1520f : IdleRpm;
        float target = Mathf.Clamp(wheelRpm * ratio * tuning.finalDrive, idle, tuning.redlineRpm);
        EngineRpm = Mathf.Lerp(EngineRpm, target, 1f - Mathf.Exp(-(shiftTimer > 0 ? 20f : 11f) * dt));
        float load = underLoad ? (shiftTimer > 0 ? .44f : 1f) : .05f;
        EngineLoad = Mathf.MoveTowards(EngineLoad, load, 6.2f * dt);
    }

    private void ApplyAntiRoll(int left, int right, float stiffness)
    {
        if (!contacts[left] || !contacts[right]) return;
        float travel = suspension[left] - suspension[right];
        float progressive = Mathf.InverseLerp(.36f, .82f, Mathf.Abs(travel));
        float force = travel * stiffness * (1f + progressive * .72f) * tuning.mass / 1550f;
        Body.AddForceAtPosition(-transform.up * force, wheels[left].transform.position);
        Body.AddForceAtPosition(transform.up * force, wheels[right].transform.position);
    }

    private void ApplyBumpStop(WheelCollider wheel, WheelHit hit, float extension)
    {
        Vector3 axis = wheel.transform.up;
        float compression = 1f - Mathf.Clamp01(extension / .20f);
        if (compression <= 0f || Vector3.Dot(axis, hit.normal) < .55f) return;
        Rigidbody surface = hit.collider.attachedRigidbody;
        Vector3 relativeSpeed = Body.GetPointVelocity(hit.point) - (surface ? surface.GetPointVelocity(hit.point) : Vector3.zero);
        float descent = Mathf.Max(0f, -Vector3.Dot(relativeSpeed, axis));
        float load = wheel.sprungMass * (compression * compression * 8f + compression * Mathf.Min(5f,descent * 1.8f));
        Body.AddForceAtPosition(axis * load, hit.point);
    }

    private static float RollingResistance(SprintRoadSurface.Kind surface, float speed)
    {
        float speedLoad = speed * speed;
        return surface switch
        {
            SprintRoadSurface.Kind.Asphalt => .015f + speedLoad * .000002f,
            SprintRoadSurface.Kind.Gravel => .043f + speedLoad * .000032f,
            _ => .073f + speedLoad * .000063f
        };
    }

    private void SetGrip(WheelCollider wheel, bool front, SprintRoadSurface.Kind surface,
        float loadGrip, float combinedGrip, float dt)
    {
        float surfaceGrip = compound.Friction(surface);
        bool loose = surface != SprintRoadSurface.Kind.Asphalt;
        var lateral = wheel.sidewaysFriction;
        lateral.extremumSlip = loose ? .23f : .17f;
        lateral.extremumValue = PeakLateral;
        lateral.asymptoteSlip = loose ? .68f : .59f;
        lateral.asymptoteValue = loose ? .84f : front ? .83f : .91f;
        float axleGrip = AxleGrip(front, tuning);
        float lateralGrip = axleGrip * surfaceGrip * loadGrip * combinedGrip;
        lateral.stiffness = Mathf.MoveTowards(lateral.stiffness, lateralGrip, 8.2f * dt);
        wheel.sidewaysFriction = lateral;
        var forward = wheel.forwardFriction;
        float forwardGrip = 1.54f * surfaceGrip * loadGrip;
        forward.stiffness = Mathf.MoveTowards(forward.stiffness, forwardGrip, 7.8f * dt);
        wheel.forwardFriction = forward;
    }

    public bool TryGetRearGround(int side, out WheelHit hit)
    {
        var wheel = wheels[side + 2];
        if (wheel.enabled) return wheel.GetGroundHit(out hit);
        hit = default;
        return false;
    }

    public void RollAssist(float input)
    {
        Quaternion rotation = Body.rotation;
        if (Mathf.Abs(input)<.01f || Vector3.Dot(rotation * Vector3.up,Vector3.up)>.48f) return;
        if (Speed > 8f || mechanical == null && Grounded && (contacts[0] && contacts[1] || contacts[2] && contacts[3])) return;
        Vector3 rollAxis = rotation * Vector3.forward;
        float rate=Vector3.Dot(Body.angularVelocity,rollAxis);
        float desired=-input*1.65f;
        float effort = Mathf.Clamp((desired-rate)*2f,-1f,1f);
        Body.AddTorque(rollAxis * (effort * (Body.mass + MechanicalSeparatedMass) * Physics.gravity.magnitude * 1.65f), ForceMode.Force);
    }

    private void OnCollisionEnter(Collision impact) => InspectTireImpact(impact);

    private void InspectTireImpact(Collision impact)
    {
        if(mechanical != null) return;
        if (impact.impulse.magnitude < Body.mass * 2.8f) return;
        for (int k=0;k<impact.contactCount;k++)
        {
            var contact=impact.GetContact(k);
            float approach=Mathf.Abs(Vector3.Dot(contact.normal,impact.relativeVelocity));
            if (approach < 14f * compound.ImpactTolerance || Mathf.Abs(Vector3.Dot(transform.up,contact.normal)) > .72f) continue;
            for(int i=0;i<wheels.Length;i++)
            {
                if (tires[i]==null || !wheels[i].enabled) continue;
                Vector3 hub = wheels[i].transform.TransformPoint(wheels[i].center - Vector3.up*suspension[i]*wheels[i].suspensionDistance);
                Vector3 near = Quaternion.Inverse(wheels[i].transform.rotation * Quaternion.Euler(0,wheels[i].steerAngle,0)) * (contact.point-hub);
                float radial=new Vector2(near.y,near.z).magnitude;
                if (Mathf.Abs(near.x) < .19f && radial < wheels[i].radius + .045f &&
                    (Mathf.Abs(Vector3.Dot(transform.right,contact.normal)) > .54f || approach > 24f))
                    tires[i].Puncture();
            }
        }
    }

    private void OnDestroy()
    {
        if (mechanical != null)
        {
            mechanical.Dispose();
            Time.fixedDeltaTime = mechanicalPreviousStep;
        }
        foreach(var tire in tires) tire?.Dispose();
        if (bodyContactMaterial) Destroy(bodyContactMaterial);
    }

    private void LateUpdate()
    {
        if (vehicleLighting)
        {
            vehicleLighting.UpdateLamps(BrakeLoad, ReverseEngaged);
            vehicleLighting.UpdateDrivingIndicators();
        }
        if (presentation) presentation.SetGauges(Speed*3.6f,EngineRpm);
        if (presentation) presentation.SetDriverControls(steerAngle / 34f, mechanical?.BrakePedalTravel ?? BrakeLoad,
            mechanical?.AcceleratorTravel ?? Mathf.InverseLerp(.05f,1f,EngineLoad),
            mechanical?.ColumnDegrees);
        if(mechanical != null)
        {
            mechanical.UpdateVisuals();
            return;
        }

        for (int i = 0; i < wheels.Length; i++)
        {
            var visual = wheelVisuals[i];
            if (!visual || !wheels[i].enabled) continue;
            var wheel = wheels[i];
            float target = contacts[i] ? suspension[i] : 1f;
            visualTravel[i] = Mathf.MoveTowards(visualTravel[i],target,Time.deltaTime * (contacts[i] ? 12f : 5f));
            var hub = wheel.transform.localPosition + wheel.center;
            hub.y -= visualTravel[i] * wheel.suspensionDistance;
            visual.localPosition = hub;
            visual.localRotation = Quaternion.Euler(0,wheel.steerAngle,0) * Quaternion.Euler(spin[i],0,0);
            tires[i].Render();
        }
    }
}
