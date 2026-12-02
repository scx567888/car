using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public sealed class SprintVehicle : MonoBehaviour
{
    [SerializeField] private Transform[] wheelVisuals;
    [SerializeField] private SprintCarDefinition[] garage;
    [SerializeField] private SprintCarDefinition opponentDefinition;

    private const float DirectionShiftDelay = .20f;
    private const float IdleRpm = 950f;
    private static int activeChassis;
    private static float previousFixedStep;
    private readonly Vector3[] wheelMounts = new Vector3[4];
    private readonly Pose[] wheelVisualRest = new Pose[4];

    private SprintCarDefinition tuning;
    private SprintTireCompound compound;
    private SprintVehicleDamage damage;
    private SprintMechanicalChassis mechanical;
    private Rigidbody body;
    private SprintVehicleLighting vehicleLighting;
    private SprintVehiclePresentation presentation;
    private SprintVehicleAudio sound;
    private PhysicsMaterial bodyContactMaterial;
    private float shiftHold, brakePressure;
    private Vector3 lastVelocity;
    private bool ownsPhysicsStep;

    public SprintCarDefinition Tuning => tuning;
    public Rigidbody Body => body ? body : (body = GetComponent<Rigidbody>());
    public Transform DriverEye => presentation ? presentation.DriverEye : null;
    public float Wheelbase => Mathf.Abs(wheelMounts[0].z - wheelMounts[2].z);
    public float MaximumSteeringAngle => 34f * tuning.steeringResponse;
    public bool HasFlat => mechanical?.HasFlat ?? false;
    public float Speed => Body.linearVelocity.magnitude;
    public float IndicatedSpeed => mechanical?.IndicatedSpeed ?? 0f;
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

    internal bool HasPlayerDriver => garage != null && garage.Length > 0;
    internal SprintVehicleAudio Sound => sound ? sound : (sound = GetComponent<SprintVehicleAudio>());
    internal float RoughRoadAudio => mechanical?.RoughRoadAudio ?? 0f;
    internal int MechanicalFailedMountCount => mechanical?.FailedMountCount ?? 0;
    internal float MechanicalSeparatedMass => mechanical?.SeparatedMass ?? 0f;
    internal bool HasPhysicalDriveline => mechanical?.HasPhysicalDriveline ?? false;
    internal bool HasPhysicalCarriers => mechanical?.HasPhysicalCarriers ?? false;
    internal bool DriveInterrupted => mechanical?.DriveInterrupted ?? false;
    internal Vector2? MechanicalRearTorque => mechanical?.RearOutputTorque;
    internal float SteeringCommandRange => MaximumSteeringAngle * (HasPhysicalCarriers ? .60f : .94f);

    internal Collider[] ContactShapes()
    {
        var shell = GetComponentsInChildren<Collider>();
        if (mechanical == null) return shell;
        var runningGear = mechanical.ContactShapes;
        var result = new Collider[shell.Length + runningGear.Count];
        shell.CopyTo(result, 0);
        for (int i = 0; i < runningGear.Count; i++) result[shell.Length + i] = runningGear[i];
        return result;
    }

    public int WheelCondition(int index)
    {
        if (mechanical == null) return 0;
        if (!mechanical.WheelAttached(index)) return 3;
        if (mechanical.WheelFlat(index)) return 2;
        return mechanical.WheelSteeringConnected(index) && mechanical.WheelBrakeConnected(index) &&
            mechanical.WheelDriveConnected(index) && !mechanical.AlignmentDamaged(index) ? 0 : 1;
    }

    private void Awake()
    {
        tuning = HasPlayerDriver ? garage[SprintCarDefinition.SelectedIndex(garage.Length)] : opponentDefinition;
        if (!tuning) tuning = ScriptableObject.CreateInstance<SprintCarDefinition>();
        compound = HasPlayerDriver ? SprintTireCompound.For(tuning) : SprintTireCompound.Options[1];
        // Existing scene files still contain the former wheel components. The rigid-body
        // wheels are the sole running wheels, so disable those serialized components.
        foreach (var collider in GetComponentsInChildren<WheelCollider>(true)) collider.enabled = false;

        var bodywork = tuning.model ? ConfigureModel(tuning) : transform.Find("Mid-engine Supercar");
        for (int i = 0; i < wheelMounts.Length; i++)
        {
            var wheel = wheelVisuals[i];
            wheelMounts[i] = transform.InverseTransformPoint(wheel.position);
            wheelVisualRest[i] = new Pose(wheel.localPosition, wheel.localRotation);
        }

        Body.mass = tuning.mass;
        Body.angularDamping = .22f;
        Body.linearDamping = .0015f;
        Body.maxDepenetrationVelocity = 3.2f;
        Body.solverIterations = 10;
        Body.solverVelocityIterations = 4;
        Body.maxLinearVelocity = Mathf.Max(Body.maxLinearVelocity, tuning.topSpeedKph / 3.6f * 1.15f);
        float balance = Mathf.Lerp(wheelMounts[2].z, wheelMounts[0].z, tuning.frontMassBalance);
        Body.centerOfMass = new Vector3(0, tuning.centerOfMassHeight, balance);
        Body.maxAngularVelocity = 25f;
        if (bodywork)
        {
            bodyContactMaterial = new PhysicsMaterial("Body contact")
            {
                dynamicFriction = .22f, staticFriction = .27f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum
            };
            foreach (var collider in GetComponents<Collider>())
                if (collider.enabled) collider.sharedMaterial = bodyContactMaterial;
            damage = gameObject.AddComponent<SprintVehicleDamage>();
            damage.Bind(bodywork, vehicleLighting);
        }
        Body.ResetInertiaTensor();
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
        for (int i = 0; i < wheelVisuals.Length; i++)
            wheelVisuals[i] = rotating.GetChild(i);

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

    private void EnsureChassis()
    {
        if (mechanical != null) return;
        if (!ownsPhysicsStep)
        {
            if (activeChassis++ == 0)
            {
                previousFixedStep = Time.fixedDeltaTime;
                Time.fixedDeltaTime = Mathf.Min(previousFixedStep, 1f / 150f);
            }
            ownsPhysicsStep = true;
        }

        for (int i = 0; i < wheelMounts.Length; i++)
            wheelVisuals[i].SetLocalPositionAndRotation(wheelVisualRest[i].position, wheelVisualRest[i].rotation);
        var setup = HasPlayerDriver ? SprintChassisSetup.Load(tuning) : SprintChassisSetup.Standard;
        mechanical = new SprintMechanicalChassis(Body, tuning, compound, setup, wheelVisuals, wheelMounts, GetComponentsInChildren<Collider>());
    }

    public void RepairDamage()
    {
        mechanical?.Dispose();
        mechanical = null;
        if (damage) damage.Repair();
        EnsureChassis();
    }

    public void ResetPose(Vector3 position, Quaternion rotation)
    {
        Body.linearVelocity = lastVelocity = LocalAcceleration = Vector3.zero;
        Body.angularVelocity = Vector3.zero;
        Body.position = position;
        Body.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        shiftHold = brakePressure = 0f;
        ReverseEngaged = Grounded = false;
        Gear = 1;
        EngineRpm = tuning.electricDrive ? 0f : IdleRpm;
        EngineLoad = TireSlip = DeliveredTorque = 0f;
        EnsureChassis();
        mechanical.ResetPose();
    }

    public void Drive(float dt, bool accelerator, bool brake, float steering, bool allowReverse = true)
    {
        EnsureChassis();
        Vector3 velocity = Body.linearVelocity;
        Vector3 forward = Body.rotation * Vector3.forward;
        Vector3 up = Body.rotation * Vector3.up;
        float speed = velocity.magnitude;
        float longitudinal = Vector3.Dot(velocity, forward);
        Vector3 acceleration = Quaternion.Inverse(Body.rotation) *
            Vector3.ClampMagnitude((velocity - lastVelocity) / Mathf.Max(dt, .001f), 34f);
        lastVelocity = velocity;
        LocalAcceleration = Vector3.Lerp(LocalAcceleration, acceleration, 1f - Mathf.Exp(-8f * dt));

        bool requestReverse = allowReverse && brake && !accelerator;
        bool requestForward = accelerator && !brake;
        bool directionRequested = ReverseEngaged ? requestForward : requestReverse;
        if (!allowReverse)
        {
            ReverseEngaged = false;
            shiftHold = 0f;
        }
        else if (directionRequested && mechanical.CanSelectDirection)
        {
            shiftHold += dt;
            if (shiftHold >= DirectionShiftDelay)
            {
                ReverseEngaged = requestReverse;
                shiftHold = 0f;
            }
        }
        else shiftHold = 0f;

        bool waitingForForward = requestForward && ReverseEngaged;
        bool reverseThrottle = requestReverse && ReverseEngaged;
        bool lineLock = HasPlayerDriver && accelerator && brake && allowReverse;
        float acceleratorCommand = waitingForForward ? 0f : accelerator ? 1f : reverseThrottle ? .42f : 0f;
        mechanical.Step(dt, acceleratorCommand, brake && !reverseThrottle || waitingForForward, ReverseEngaged, waitingForForward, lineLock,
            steering, MaximumSteeringAngle, damage ? damage.EngineIntegrity : 1f,
            damage ? damage.AxleIntegrity(true) : 1f, damage ? damage.AxleIntegrity(false) : 1f);
        brakePressure = mechanical.BrakePressure;
        Gear = mechanical.Gear;
        EngineRpm = mechanical.EngineRpm;
        DeliveredTorque = mechanical.Torque;
        Grounded = mechanical.Grounded;
        TireSlip = mechanical.Slip;
        EngineLoad = Mathf.MoveTowards(EngineLoad, Mathf.Max(.05f, mechanical.Throttle), 6.2f * dt);

        if (speed < .1f) return;
        float crossflowSquared = Mathf.Clamp01(1f - longitudinal * longitudinal / (speed * speed));
        Body.AddForce(-velocity * (speed * tuning.aerodynamicDrag * (1f + crossflowSquared * 1.6f)));
        if (Vector3.Dot(up, Vector3.up) <= .3f || longitudinal <= 0f) return;
        float downforce = Mathf.Min(longitudinal * longitudinal * tuning.downforce, tuning.mass * 6.4f);
        Vector3 frontAxle = Body.position + Body.rotation * (Vector3.forward * wheelMounts[0].z);
        Vector3 rearAxle = Body.position + Body.rotation * (Vector3.forward * wheelMounts[2].z);
        Body.AddForceAtPosition(-up * (downforce * tuning.frontDownforceBalance), frontAxle);
        Body.AddForceAtPosition(-up * (downforce * (1f - tuning.frontDownforceBalance)), rearAxle);
    }

    internal bool TryGetRearGround(int side, out SprintMechanicalChassis.GroundContact contact)
    {
        contact = default;
        return mechanical != null && mechanical.TryGetGround(side + 2, out contact);
    }

    public void RollAssist(float input)
    {
        Quaternion rotation = Body.rotation;
        if (Mathf.Abs(input) < .01f || Speed > 8f || Vector3.Dot(rotation * Vector3.up, Vector3.up) > .48f) return;
        Vector3 rollAxis = rotation * Vector3.forward;
        float rate = Vector3.Dot(Body.angularVelocity, rollAxis);
        float effort = Mathf.Clamp((-input * 1.65f - rate) * 2f, -1f, 1f);
        Body.AddTorque(rollAxis * (effort * (Body.mass + MechanicalSeparatedMass) * Physics.gravity.magnitude * 1.65f));
    }

    private void OnDestroy()
    {
        mechanical?.Dispose();
        if (ownsPhysicsStep && --activeChassis == 0)
            Time.fixedDeltaTime = previousFixedStep;
        if (bodyContactMaterial) Destroy(bodyContactMaterial);
    }

    private void LateUpdate()
    {
        if (vehicleLighting)
        {
            vehicleLighting.UpdateLamps(BrakeLoad, ReverseEngaged);
            vehicleLighting.UpdateDrivingIndicators();
        }
        if (presentation)
        {
            presentation.SetGauges(IndicatedSpeed * 3.6f, EngineRpm);
            presentation.SetDriverControls(0f, mechanical?.BrakePedalTravel ?? 0f, mechanical?.AcceleratorTravel ?? 0f,
                mechanical?.ColumnDegrees);
        }
        mechanical?.UpdateVisuals();
    }
}
