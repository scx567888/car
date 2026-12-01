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
    private SprintVehicleDamage damage;

    public SprintCarDefinition Tuning => tuning;
    public float Wheelbase => Mathf.Abs(wheels[0].transform.localPosition.z - wheels[2].transform.localPosition.z);
    public float SteeringLimitFor(float speed) => SteeringLimit(speed) * (tuning ? tuning.steeringResponse : 1f);

    private const float ReverseShiftDelay = .26f;
    private const float IdleRpm = 950f;
    private static readonly float[] GearRatios = { 3.70f, 2.47f, 1.81f, 1.39f, 1.10f, .87f, .68f };
    private readonly float[] wheelSpin = new float[4];
    private readonly float[] wheelSteer = new float[4];
    private readonly float[] traction = { 1f, 1f, 1f, 1f };
    private readonly float[] suspension = new float[4];
    private readonly bool[] contacts = new bool[4];
    private Rigidbody body;
    private float steerAngle, shiftHold, appliedTorque, brakePressure, shiftTimer;
    private Vector3 lastVelocity;
    private SprintVehicleLighting vehicleLighting;
    private readonly Collider[] previousGround = new Collider[4];
    private readonly SprintRoadSurface.Kind[] surfaces = new SprintRoadSurface.Kind[4];
    private bool snapWheels = true;

    public Rigidbody Body => body ? body : (body = GetComponent<Rigidbody>());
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

    public static float SteeringLimit(float speed)
    {
        float parkingAngle = 24f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 23f, speed)));
        float roadAngle = Mathf.Lerp(10f, 3.4f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(17f, 68f, speed)));
        return parkingAngle + roadAngle;
    }

    private void Awake()
    {
        tuning = garage != null && garage.Length > 0
            ? garage[SprintCarDefinition.SelectedIndex(garage.Length)] : opponentDefinition;
        if (!tuning) tuning = ScriptableObject.CreateInstance<SprintCarDefinition>();
        var bodywork = tuning.model ? ConfigureModel(tuning) : transform.Find("Mid-engine Supercar");
        Body.mass = tuning.mass;
        if (bodywork)
        {
            damage = gameObject.AddComponent<SprintVehicleDamage>();
            damage.Bind(bodywork, wheelVisuals, wheels);
        }
        Body.angularDamping = .55f;
        Body.linearDamping = .011f;
        float balance = Mathf.Lerp(wheels[2].transform.localPosition.z, wheels[0].transform.localPosition.z, tuning.frontMassBalance);
        Body.centerOfMass = new Vector3(0, .30f, balance);
        Body.ResetInertiaTensor();
        Body.inertiaTensor = Vector3.Scale(Body.inertiaTensor, new Vector3(1.24f, 1.41f, 1.34f));
        wheels[0].ConfigureVehicleSubsteps(12f, 14, 12);
        for (int i = 0; i < wheels.Length; i++)
        {
            var wheel = wheels[i];
            wheel.suspensionDistance = i < 2 ? .32f : .34f;
            wheel.forceAppPointDistance = .12f;
            wheel.ResetSprungMasses();
            float sprungMass = wheel.sprungMass;
            float frequency = (i < 2 ? 1.39f : 1.53f) * tuning.suspensionFrequency;
            float angularFrequency = 2f * Mathf.PI * frequency;
            var spring = wheel.suspensionSpring;
            spring.spring = sprungMass * angularFrequency * angularFrequency;
            spring.damper = 2f * .51f * sprungMass * angularFrequency;
            spring.targetPosition = .49f;
            wheel.suspensionSpring = spring;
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
        model.name = selected.displayName;
        vehicleLighting = model.GetComponent<SprintVehicleLighting>();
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

        foreach (Transform child in transform)
        {
            if (child.name != "Headlamp") continue;
            Vector3 position = child.localPosition;
            position.z *= length;
            child.localPosition = position;
        }
        return model.Find("Bodywork");
    }

    public void RepairDamage()
    {
        if (damage) damage.Repair();
    }

    public void ResetPose(Vector3 position, Quaternion rotation)
    {
        Body.linearVelocity = Vector3.zero;
        lastVelocity = LocalAcceleration = Vector3.zero;
        Body.angularVelocity = Vector3.zero;
        Body.position = position;
        Body.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        snapWheels = true;
        steerAngle = shiftHold = appliedTorque = shiftTimer = 0f;
        brakePressure = 1f;
        ReverseEngaged = false;
        Gear = 1;
        EngineRpm = IdleRpm;
        EngineLoad = TireSlip = 0f;
        for (int i = 0; i < wheels.Length; i++)
        {
            wheelSpin[i] = wheelSteer[i] = 0f;
            traction[i] = 1f;
            previousGround[i] = null;
            wheels[i].motorTorque = 0f;
            wheels[i].brakeTorque = 2150f;
            wheels[i].steerAngle = 0f;
        }
    }

    public void Drive(float dt, bool throttle, bool brake, float steering, bool allowReverse = true)
    {
        Vector3 velocity = Body.linearVelocity;
        Vector3 acceleration = transform.InverseTransformDirection(Vector3.ClampMagnitude((velocity - lastVelocity) / Mathf.Max(dt, .001f), 34f));
        lastVelocity = velocity;
        LocalAcceleration = Vector3.Lerp(LocalAcceleration, acceleration, 1f - Mathf.Exp(-8f * dt));
        float speed = velocity.magnitude;
        float longitudinal = Vector3.Dot(velocity, transform.forward);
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

        float maxSteer = ReverseEngaged ? 30f : SteeringLimitFor(speed);
        float targetAngle = Mathf.Clamp(steering, -1f, 1f) * maxSteer;
        float steerRate = Mathf.Lerp(157f, 37f, Mathf.InverseLerp(7f, 45f, speed));
        if (targetAngle * steerAngle < 0f || Mathf.Abs(targetAngle) < Mathf.Abs(steerAngle))
            steerRate = Mathf.Lerp(190f, 82f, Mathf.InverseLerp(12f, 52f, speed));
        steerAngle = Mathf.MoveTowards(steerAngle, targetAngle, steerRate * dt);
        SteerFrontWheels(steerAngle);

        UpdateEngine(dt, longitudinal, driving || reversing);
        float speedRatio = Mathf.Abs(longitudinal) * 3.6f / Mathf.Max(tuning.topSpeedKph, 1f);
        float engineCurve = Mathf.Lerp(.79f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(950f, 4200f, EngineRpm))) *
            Mathf.Lerp(1f, .92f, Mathf.InverseLerp(6300f, 7600f, EngineRpm));
        float driveTorque = tuning.wheelTorque * engineCurve * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.88f, 1.09f, speedRatio)));
        if (damage) driveTorque *= damage.PowerMultiplier;
        driveTorque *= Mathf.Lerp(1f, .79f, (Gear - 1) / 4f);
        if (shiftTimer > 0f) driveTorque *= Mathf.Lerp(1f, .40f, Mathf.Clamp01(shiftTimer / .115f));
        float reverseTorque = -2300f * (1f - Mathf.InverseLerp(6f, 9f, Mathf.Abs(longitudinal)));
        float targetTorque = reversing ? reverseTorque : driving ? driveTorque : 0f;
        if (braking || (targetTorque != 0f && Mathf.Sign(appliedTorque) != Mathf.Sign(targetTorque))) appliedTorque = 0f;
        appliedTorque = Mathf.MoveTowards(appliedTorque, targetTorque, tuning.wheelTorque * (driving || reversing ? 5.2f : 8.8f) * dt);
        brakePressure = Mathf.MoveTowards(brakePressure, braking ? 1f : 0f, (braking ? 10f : 17f) * dt);

        int groundedWheels = 0;
        int asphaltWheels = 0;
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
                if (surfaces[i] == SprintRoadSurface.Kind.Asphalt) asphaltWheels++;
                rollingResistance += RollingResistance(surfaces[i], speed);
                slip = Mathf.Max(slip, Mathf.Max(Mathf.Abs(hit.sidewaysSlip), longitudinalSlip * .58f));
                suspension[i] = Mathf.Clamp01((-wheel.transform.InverseTransformPoint(hit.point).y - wheel.radius) / wheel.suspensionDistance);
                float bumpStop = Mathf.InverseLerp(.19f, .015f, suspension[i]);
                if (bumpStop > 0f)
                    Body.AddForceAtPosition(hit.normal * (bumpStop * bumpStop * wheel.sprungMass * 4.8f), hit.point);
            }
            else
            {
                suspension[i] = 1f;
            }

            float limitGrip = touching ? Mathf.Lerp(1f, .63f, Mathf.InverseLerp(.25f, .81f, longitudinalSlip)) : .28f;
            if (reversing) limitGrip = Mathf.Max(.73f, limitGrip);
            traction[i] = Mathf.MoveTowards(traction[i], limitGrip, (limitGrip < traction[i] ? 6.5f : 3.0f) * dt);
            float torqueShare = (front ? tuning.frontDrive : 1f - tuning.frontDrive) * .5f;
            wheel.motorTorque = appliedTorque * torqueShare * traction[i];

            float brakeTorque = (front ? 2530f : 1860f) * tuning.brakeStrength;
            if (braking && speed > 6f && touching)
                brakeTorque *= Mathf.Lerp(1f, .66f, Mathf.InverseLerp(.43f, .91f, longitudinalSlip));
            float engineBraking = !driving && !reversing && !braking ?
                (18f + 145f * engineCurve * Mathf.InverseLerp(3f, 13f, speed) / Mathf.Sqrt(Gear)) * torqueShare : 0f;
            wheel.brakeTorque = brakePressure * brakeTorque + engineBraking;
            if (touching)
            {
                float loadRatio = hit.force / Mathf.Max(wheel.sprungMass * Physics.gravity.magnitude, 1f);
                float loadGrip = Mathf.Lerp(1.09f, .88f, Mathf.InverseLerp(.42f, 1.65f, loadRatio));
                float combinedGrip = Mathf.Lerp(1f, .78f, Mathf.InverseLerp(.24f, .82f, longitudinalSlip));
                SetGrip(wheel, front, surfaces[i], loadGrip, combinedGrip, dt);
            }
        }

        Grounded = groundedWheels > 0;
        TireSlip = Mathf.MoveTowards(TireSlip, groundedWheels > 0 ? slip : 0f, 4.3f * dt);
        Body.AddForce(-velocity * (speed * .47f));
        if (groundedWheels > 0)
        {
            Vector3 up = supportingWheels > 0 ? supportingNormal.normalized : groundNormal.normalized;
            if (supportingWheels > 0)
            {
                float aeroSupport = Mathf.Lerp(.57f, 1f, supportingWheels / 4f);
                Body.AddForce(-up * (Mathf.Min(speed * speed * tuning.downforce, Body.mass * 6.4f) * aeroSupport));
            }
            Vector3 groundVelocity = Vector3.ProjectOnPlane(velocity, up);
            Body.AddForce(-groundVelocity.normalized *
                (Body.mass * Physics.gravity.magnitude * rollingResistance * .25f * Mathf.InverseLerp(0f, 2.5f, groundVelocity.magnitude)));
            ApplyAntiRoll(0, 1, 4920f);
            ApplyAntiRoll(2, 3, 3910f);
            if (supportingWheels >= 2 && speed > 3f && wheels[0].enabled && wheels[1].enabled &&
                wheels[2].enabled && wheels[3].enabled)
                DampenWheelLift(supportingNormal.normalized);

            // Mild stability assistance on pavement, without a target heading.
            if (asphaltWheels >= 3 && speed > 8f)
            {
                Vector3 right = Vector3.ProjectOnPlane(transform.right, up).normalized;
                float lateral = Vector3.Dot(velocity, right);
                float excess = Mathf.Max(0f, Mathf.Abs(lateral) - (1.15f + speed * .057f));
                float lateralAssist = Mathf.InverseLerp(8f, 10f, speed);
                Body.AddForce(-right * (Mathf.Sign(lateral) * Mathf.Min(excess * .88f, 2.9f) * lateralAssist),
                    ForceMode.Acceleration);
                float yaw = Vector3.Dot(Body.angularVelocity, up);
                float yawLimit = (15.1f * tuning.grip + .35f * Mathf.Min(speed * speed * tuning.downforce / Body.mass, 6.4f)) /
                    Mathf.Max(13f, Mathf.Abs(longitudinal));
                float excessYaw = yaw - Mathf.Clamp(yaw, -yawLimit, yawLimit);
                Body.AddTorque(-up * Mathf.Clamp(excessYaw * 7.5f, -5f, 5f), ForceMode.Acceleration);
            }
        }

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
        foreach (var wheel in wheels)
        {
            if (!wheel.enabled) continue;
            actualRpm += Mathf.Abs(wheel.rpm);
            attachedWheels++;
        }
        actualRpm = attachedWheels > 0 ? actualRpm / attachedWheels : roadRpm;
        float wheelRpm = Mathf.Lerp(roadRpm, Mathf.Clamp(actualRpm, roadRpm * .66f, roadRpm + 135f), .27f);
        shiftTimer = Mathf.Max(0f, shiftTimer - dt);
        if (!ReverseEngaged && shiftTimer == 0f)
        {
            float rpmInGear = roadRpm * GearRatios[Gear - 1] * 4.2f;
            if (rpmInGear > 7120f && Gear < GearRatios.Length)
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

        float ratio = ReverseEngaged ? 3.26f : GearRatios[Gear - 1];
        float idle = underLoad ? 1520f : IdleRpm;
        float target = Mathf.Clamp(wheelRpm * ratio * 4.2f, idle, 7600f);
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

    private void DampenWheelLift(Vector3 supportUp)
    {
        var axis = transform.forward;
        float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(supportUp, axis), transform.up, axis);
        float lean = Mathf.Abs(roll);
        if (lean < 10f || lean > 58f) return;

        // Catch the outward roll during wheel lift while the suspension still has support.
        float rate = Vector3.Dot(Body.angularVelocity, axis) * Mathf.Sign(roll);
        float strength = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 25f, lean));
        strength *= 1f - Mathf.InverseLerp(37f, 58f, lean);
        float correction = Mathf.Min(16f, (lean - 10f) * .22f + Mathf.Max(0f, rate) * 8f);
        Body.AddTorque(-axis * (Mathf.Sign(roll) * strength * correction), ForceMode.Acceleration);
    }

    private static float RollingResistance(SprintRoadSurface.Kind surface, float speed)
    {
        float speedLoad = speed * speed;
        return surface switch
        {
            SprintRoadSurface.Kind.Asphalt => .015f + speedLoad * .000002f,
            SprintRoadSurface.Kind.Gravel => .060f + speedLoad * .000105f,
            _ => .101f + speedLoad * .000169f
        };
    }

    private void SetGrip(WheelCollider wheel, bool front, SprintRoadSurface.Kind surface,
        float loadGrip, float combinedGrip, float dt)
    {
        float surfaceGrip = surface switch
        {
            SprintRoadSurface.Kind.Asphalt => 1f,
            SprintRoadSurface.Kind.Gravel => .74f,
            _ => .55f
        };
        bool loose = surface != SprintRoadSurface.Kind.Asphalt;
        var lateral = wheel.sidewaysFriction;
        lateral.extremumSlip = loose ? .23f : .17f;
        lateral.extremumValue = 1.18f;
        lateral.asymptoteSlip = loose ? .68f : .59f;
        lateral.asymptoteValue = loose ? .91f : front ? .99f : 1.08f;
        float axleGrip = (front ? 2.20f : 2.32f) * tuning.grip;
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

    private void LateUpdate()
    {
        if (vehicleLighting) vehicleLighting.UpdateLamps(BrakeLoad, ReverseEngaged);
        var inverseRotation = Quaternion.Inverse(Body.rotation);
        Vector3 physicsPosition = Body.position;
        float settle = snapWheels ? 1f : 1f - Mathf.Exp(-26f * Time.deltaTime);
        for (int i = 0; i < wheels.Length; i++)
        {
            var visual = wheelVisuals[i];
            if (!visual || !wheels[i].enabled) continue;
            var wheel = wheels[i];
            wheel.GetWorldPose(out var position, out _);
            Vector3 local = inverseRotation * (position - physicsPosition);
            var current = visual.localPosition;
            current.y = Mathf.Lerp(current.y, local.y, settle);
            visual.localPosition = current;
            wheelSpin[i] = Mathf.Repeat(wheelSpin[i] + wheel.rpm * 6f * Time.deltaTime, 360f);
            wheelSteer[i] = Mathf.Lerp(wheelSteer[i], wheel.steerAngle, settle);
            visual.localRotation = Quaternion.Euler(wheelSpin[i], wheelSteer[i], 0);
        }
        snapWheels = false;
    }
}

