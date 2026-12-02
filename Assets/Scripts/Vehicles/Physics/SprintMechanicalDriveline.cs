using System;
using System.Collections.Generic;
using UnityEngine;
using static SprintMechanicalMounts;

internal sealed class SprintMechanicalDriveline : IDisposable
{
    private class Part
    {
        internal Rigidbody Body;
        internal Transform View;
        internal Vector3 Rest, ViewRest, ViewOffset;
        internal Quaternion RestRotation, ViewRestRotation, ViewRotation;
        internal Joint[] Mounts;

        internal int Failed
        {
            get
            {
                int count = 0;
                foreach (var mount in Mounts) if (!mount) count++;
                return count;
            }
        }
    }

    private sealed class Shaft : Part
    {
        internal ConfigurableJoint Input, Output;
        internal Vector3 AxisIn, AxisOut;
        internal float Spin, SpinAngle;
        internal float Limit, WorkingAngle, Overload;
        internal bool Fractured;
        internal bool Connected => Input && Output && !Fractured;

        internal float Capacity
        {
            get
            {
                if (!Connected) return 0f;
                Vector3 axis = (Point(Output.connectedBody, Output.connectedAnchor) -
                    Point(Input.connectedBody, Input.connectedAnchor)).normalized;
                float angle = Mathf.Max(Vector3.Angle(axis, Input.connectedBody.rotation * AxisIn),
                    Vector3.Angle(axis, Output.connectedBody.rotation * AxisOut));
                return Limit * (1f - Mathf.InverseLerp(WorkingAngle * .62f, WorkingAngle, angle));
            }
        }

        internal void CheckTorsion(float torque, float slip, float capacity, float dt)
        {
            if (!Connected) return;
            float load = Mathf.Abs(torque) / Limit;
            // A shaft that is coasting through a gear change can have RPM mismatch
            // without carrying torque. Only a loaded joint can fail from torsional binding.
            float binding = (1f - Mathf.Clamp01(capacity / Limit)) * Mathf.InverseLerp(26f, 145f, Mathf.Abs(slip)) *
                Mathf.InverseLerp(.075f, .37f, load);
            Overload = Mathf.Max(0f, Overload + (load * load * .25f + binding * 2f - .37f) * dt);
            if (Overload < 1f) return;
            Fractured = true;
            UnityEngine.Object.Destroy(Output);
        }
    }

    private readonly Rigidbody chassis;
    private readonly List<Part> parts = new();
    private readonly Part engine, gearbox, support, differential;
    private readonly Shaft clutch, front, rear, left, right;
    private readonly FixedJoint bellHousing;
    private readonly float finalDrive;
    private readonly float[] speed = new float[8], inverseInertia = new float[8], impulse = new float[8], reactions = new float[7];
    private const int Crank = 0, Clutch = 1, FrontProp = 2, RearProp = 3, LeftShaft = 4, RightShaft = 5, LeftFlange = 6, RightFlange = 7;
    internal float Mass { get; }
    internal int FailedMounts
    {
        get
        {
            int count = 0;
            foreach (var part in parts) count += part.Failed;
            return count;
        }
    }
    internal bool MainConnected => bellHousing && clutch.Connected && front.Connected && rear.Connected;
    internal bool SideConnected(int index) => MainConnected && (index == 2 ? left.Connected : right.Connected);
    internal float OutputLeft { get; private set; }
    internal float OutputRight { get; private set; }

    internal static SprintMechanicalDriveline TryBuild(Rigidbody body, Rigidbody frontCarrier, Rigidbody rearCarrier, Rigidbody leftUpright, Rigidbody rightUpright,
        SprintMechanicalMounts mounts, SprintCarDefinition tuning)
    {
        var tags = body.GetComponentsInChildren<SprintAssemblyPart>();
        string[] names = { "N54 铝合金缸体与曲轴箱", "六速变速箱", "飞轮与离合器", "前传动轴 / 柔性联轴器", "中央支承",
            "后传动轴", "可变 M 差速器", "左后半轴", "右后半轴" };
        var views = Array.ConvertAll(names, name => Array.Find(tags, item => item.DisplayName == name));
        if (Array.Exists(views, view => !view)) return null;
        return new SprintMechanicalDriveline(body, frontCarrier, rearCarrier, leftUpright, rightUpright, mounts, tuning, views);
    }

    private SprintMechanicalDriveline(Rigidbody body, Rigidbody frontCarrier, Rigidbody rearCarrier, Rigidbody leftUpright, Rigidbody rightUpright,
        SprintMechanicalMounts mounts, SprintCarDefinition tuning, SprintAssemblyPart[] views)
    {
        chassis = body;
        finalDrive = tuning.finalDrive;
        float lowGear = Mathf.Max(1f, Mathf.Abs(tuning.reverseRatio));
        foreach (float ratio in tuning.gearRatios) lowGear = Mathf.Max(lowGear, Mathf.Abs(ratio));
        // Size the upgraded driveline from the game's engine, including first-gear multiplication.
        float maxPropTorque = tuning.peakTorqueNm * lowGear;
        float halfShaftRating = Mathf.Max(4150f, maxPropTorque * finalDrive * .70f + 630f);
        engine = BuildCase(mounts, views[0], frontCarrier, 165f, new Vector3(.54f, .40f, .62f), new Vector3(0f, .05f, 0f),
            new[] { new Vector3(-.24f, -.08f, .05f), new Vector3(.24f, -.08f, .05f) }, 104000f);
        gearbox = BuildCase(mounts, views[1], chassis, 43.3f, new Vector3(.24f, .19f, .50f), new Vector3(0f, 0f, -.31f),
            new[] { new Vector3(-.105f, -.075f, -.47f), new Vector3(.105f, -.075f, -.47f) }, 57500f);
        bellHousing = gearbox.Body.gameObject.AddComponent<FixedJoint>();
        bellHousing.connectedBody = engine.Body;
        bellHousing.breakForce = 120000f;
        bellHousing.breakTorque = 14900f;
        Array.Resize(ref gearbox.Mounts, gearbox.Mounts.Length + 1);
        gearbox.Mounts[^1] = bellHousing;

        support = BuildCase(mounts, views[4], chassis, 1.7f, new Vector3(.18f, .08f, .09f), Vector3.up * .023f,
            new[] { new Vector3(-.092f, .065f, 0f), new Vector3(.092f, .065f, 0f) }, 46500f);
        // The two transverse bolt centres constrain translation but leave pitch free.
        // The bonded rubber carrier also reacts to pitch at its mounting face.
        var supportBush = (ConfigurableJoint)support.Mounts[0];
        supportBush.angularXMotion = ConfigurableJointMotion.Limited;
        supportBush.lowAngularXLimit = new SoftJointLimit { limit = -6f, contactDistance = .6f };
        supportBush.highAngularXLimit = new SoftJointLimit { limit = 6f, contactDistance = .6f };
        supportBush.angularXLimitSpring = new SoftJointLimitSpring { spring = 14800f, damper = 190f };
        supportBush.angularXDrive = new JointDrive { positionSpring = 4200f, positionDamper = 125f, maximumForce = 1900f };
        supportBush.breakTorque = 3800f;
        differential = BuildCase(mounts, views[6], rearCarrier, 28f, new Vector3(.30f, .22f, .34f), Vector3.zero,
            new[] { new Vector3(-.12f, .065f, -.086f), new Vector3(.12f, .065f, -.086f), Vector3.forward * .16f }, 80000f);

        Vector3 back = chassis.rotation * Vector3.back;
        Vector3 clutchPoint = views[2].transform.position;
        clutch = BuildShaft(mounts, views[2], engine.Body, gearbox.Body, clutchPoint - back * .027f, clutchPoint + back * .028f,
            12f, .105f, .020f, Mathf.Max(1350f, tuning.peakTorqueNm * 1.65f), 13f, 88000f, 108000f);
        // The bellhousing already locates the engine and gearbox. Leave clearance at the
        // clutch pilot support so those two constraints do not fight over a short shaft.
        clutch.Input.axis = Vector3.forward;
        clutch.Input.secondaryAxis = Vector3.up;
        clutch.Input.angularYMotion = clutch.Input.angularZMotion = ConfigurableJointMotion.Locked;
        clutch.Output.yMotion = clutch.Output.zMotion = ConfigurableJointMotion.Limited;
        clutch.Body.inertiaTensor = new Vector3(.13f, .13f, .12f);
        Vector3 gearboxEnd = views[3].transform.position;
        Vector3 middle = views[4].transform.position;
        Vector3 final = views[6].transform.TransformPoint(Vector3.forward * .22f);
        front = BuildShaft(mounts, views[3], gearbox.Body, support.Body, gearboxEnd, middle,
            5.2f, .037f, .044f, Mathf.Max(3100f, maxPropTorque * 1.40f), 24f, 103000f, 106000f);
        rear = BuildShaft(mounts, views[5], front.Body, differential.Body, middle, final,
            5.4f, .036f, .052f, Mathf.Max(4000f, maxPropTorque * 1.48f), 33f, 103000f, 95000f);
        left = HalfShaft(mounts, views[7], leftUpright, -1f, halfShaftRating);
        right = HalfShaft(mounts, views[8], rightUpright, 1f, halfShaftRating);
        foreach (var part in parts) Mass += part.Body.mass;
    }

    private Shaft HalfShaft(SprintMechanicalMounts mounts, SprintAssemblyPart view, Rigidbody upright, float side, float rating)
    {
        Vector3 outer = Point(upright, Vector3.right * (-side * .105f));
        return BuildShaft(mounts, view, differential.Body, upright, view.transform.position, outer,
            6f, .034f, .095f, rating, 46f, 76000f, 83000f);
    }

    private Part BuildCase(SprintMechanicalMounts mounts, SprintAssemblyPart view, Rigidbody carrier, float mass, Vector3 size, Vector3 center,
        Vector3[] anchors, float strength)
    {
        var frame = view.transform;
        var rigid = mounts.Body(mounts.Drivetrain, view.DisplayName + " · 壳体", frame.position, chassis.rotation, mass, Vector3.one * mass * .045f);
        var part = new Part { Body = rigid, Mounts = new Joint[anchors.Length] };
        BindView(part, frame);
        var shape = rigid.gameObject.AddComponent<BoxCollider>();
        shape.size = size;
        shape.center = center;
        mounts.AddShape(shape);
        for (int i = 0; i < anchors.Length; i++)
        {
            part.Mounts[i] = Bush(rigid, carrier, Point(rigid, anchors[i]), strength, 620000f, 6900f, .030f);
        }
        return part;
    }

    private Shaft BuildShaft(SprintMechanicalMounts mounts, SprintAssemblyPart view, Rigidbody input, Rigidbody output,
        Vector3 from, Vector3 to, float mass, float radius, float plunge, float torque, float angle, float inStrength, float outStrength)
    {
        Vector3 span = to - from;
        float length = span.magnitude;
        Vector3 direction = span / length;
        var rotation = Quaternion.LookRotation(direction, chassis.rotation * Vector3.up);
        // The transverse inertia depends on tube length, especially between the gearbox and centre support.
        float transverseInertia = Mathf.Max(.079f, mass * (length * length + 3f * radius * radius) / 12f);
        var rigid = mounts.Body(mounts.Drivetrain, view.DisplayName + " · 转动件", (from + to) * .5f, rotation, mass,
            new Vector3(transverseInertia, transverseInertia, .028f));
        rigid.maxAngularVelocity = 1000f;
        var shape = rigid.gameObject.AddComponent<CapsuleCollider>();
        shape.direction = 2;
        shape.radius = radius;
        shape.height = length + radius * 2f;
        mounts.AddShape(shape);
        var inputJoint = At(rigid, input, from, inStrength);
        var outputJoint = At(rigid, output, to, outStrength);
        outputJoint.axis = Vector3.forward;
        outputJoint.secondaryAxis = Vector3.up;
        outputJoint.xMotion = ConfigurableJointMotion.Limited;
        outputJoint.linearLimit = new SoftJointLimit { limit = plunge, contactDistance = .008f };
        var shaft = new Shaft
        {
            Body = rigid, Input = inputJoint, Output = outputJoint, Mounts = new Joint[] { inputJoint, outputJoint },
            AxisIn = Quaternion.Inverse(input.rotation) * direction, AxisOut = Quaternion.Inverse(output.rotation) * direction,
            Limit = torque, WorkingAngle = angle
        };
        BindView(shaft, view.transform);
        return shaft;
    }

    private void BindView(Part part, Transform frame)
    {
        part.View = frame;
        part.ViewRest = frame.localPosition;
        part.ViewRestRotation = frame.localRotation;
        part.ViewOffset = LocalPoint(part.Body, frame.position);
        part.ViewRotation = Quaternion.Inverse(part.Body.rotation) * frame.rotation;
        part.Rest = LocalPoint(chassis, part.Body.position);
        part.RestRotation = Quaternion.Inverse(chassis.rotation) * part.Body.rotation;
        parts.Add(part);
    }

    internal float InputSpeed => clutch.Input ? clutch.Spin : 0f;
    internal float GearboxOutputSpeed => front.Input ? front.Spin : 0f;

    internal float Step(float engineSpeed, float engineInertia, float crankTorque, float clutchCapacity, float gearRatio, bool gearEngaged,
        Rigidbody leftFlange, Rigidbody rightFlange, Vector2 flangeInertia, Vector2 flangeSpeed, float dt)
    {
        Array.Clear(impulse, 0, impulse.Length);
        Array.Clear(reactions, 0, reactions.Length);
        speed[Crank] = Mathf.Max(0f, engineSpeed + crankTorque * dt / engineInertia);
        inverseInertia[Crank] = 1f / engineInertia;
        ReadShaft(Clutch, clutch);
        ReadShaft(FrontProp, front);
        ReadShaft(RearProp, rear);
        ReadShaft(LeftShaft, left);
        ReadShaft(RightShaft, right);
        speed[LeftFlange] = flangeSpeed.x;
        speed[RightFlange] = flangeSpeed.y;
        inverseInertia[LeftFlange] = 1f / flangeInertia.x;
        inverseInertia[RightFlange] = 1f / flangeInertia.y;

        float clutchLimit = bellHousing ? Mathf.Min(clutchCapacity, clutch.Capacity) : 0f;
        float frontLimit = front.Capacity, rearLimit = rear.Capacity;
        float leftLimit = leftFlange ? left.Capacity : 0f, rightLimit = rightFlange ? right.Capacity : 0f;
        bool bothSides = leftLimit > 0f && rightLimit > 0f;
        if (!bothSides)
        {
            leftLimit = Mathf.Min(leftLimit, 630f);
            rightLimit = Mathf.Min(rightLimit, 630f);
        }

        // Iterate the gear and CV constraints in angular momentum space. No shaft is
        // commanded to a target RPM, so road loads travel back through the same path.
        for (int i = 0; i < 52; i++)
        {
            Couple(Crank, Clutch, 1f, clutchLimit * dt, 0);
            Couple(Clutch, FrontProp, gearRatio, gearEngaged && bellHousing && clutch.Connected ? frontLimit * dt : 0f, 1);
            Couple(FrontProp, RearProp, 1f, front.Connected ? rearLimit * dt : 0f, 2);
            CoupleDifferential(rearLimit * finalDrive * dt);
            if (leftLimit > 0f || rightLimit > 0f)
                Couple(LeftShaft, RightShaft, 1f, Mathf.Min(630f * dt, 35f * dt + .19f * Mathf.Abs(reactions[3])), 4);
            Couple(LeftShaft, LeftFlange, 1f, leftLimit * dt, 5);
            Couple(RightShaft, RightFlange, 1f, rightLimit * dt, 6);
        }

        SaveShaft(Clutch, clutch, -1f, dt);
        SaveShaft(FrontProp, front, -1f, dt);
        SaveShaft(RearProp, rear, -1f, dt);
        SaveShaft(LeftShaft, left, -1f, dt);
        SaveShaft(RightShaft, right, 1f, dt);
        ApplyImpulse(leftFlange, Vector3.right, impulse[LeftFlange]);
        ApplyImpulse(rightFlange, Vector3.right, impulse[RightFlange]);
        engine.Body.AddTorque(chassis.rotation * Vector3.forward * (-crankTorque * dt), ForceMode.Impulse);
        gearbox.Body.AddTorque(chassis.rotation * Vector3.forward * (reactions[1] / gearRatio - reactions[1]), ForceMode.Impulse);
        differential.Body.AddTorque(chassis.rotation *
            (Vector3.forward * (reactions[3] / finalDrive) - Vector3.right * reactions[3]), ForceMode.Impulse);

        OutputLeft = MainConnected ? reactions[5] / dt : 0f;
        OutputRight = MainConnected ? reactions[6] / dt : 0f;
        front.CheckTorsion(reactions[1] / dt, speed[Clutch] / gearRatio - speed[FrontProp], frontLimit, dt);
        rear.CheckTorsion(reactions[2] / dt, speed[FrontProp] - speed[RearProp], rearLimit, dt);
        left.CheckTorsion(OutputLeft, speed[LeftShaft] - speed[LeftFlange], left.Capacity, dt);
        right.CheckTorsion(OutputRight, speed[RightShaft] - speed[RightFlange], right.Capacity, dt);
        return speed[Crank];
    }

    private void Couple(int input, int output, float ratio, float limit, int joint)
    {
        if (limit <= 0f) return;
        float slip = speed[input] / ratio - speed[output];
        float response = inverseInertia[input] / (ratio * ratio) + inverseInertia[output];
        float applied = ConstraintImpulse(joint, slip / response, limit);
        Integrate(input, -applied / ratio);
        Integrate(output, applied);
    }

    private void CoupleDifferential(float limit)
    {
        if (limit <= 0f) return;
        float slip = speed[RearProp] / finalDrive - (speed[LeftShaft] + speed[RightShaft]) * .5f;
        float response = inverseInertia[RearProp] / (finalDrive * finalDrive) +
            .25f * (inverseInertia[LeftShaft] + inverseInertia[RightShaft]);
        float applied = ConstraintImpulse(3, slip / response, limit);
        Integrate(RearProp, -applied / finalDrive);
        Integrate(LeftShaft, .5f * applied);
        Integrate(RightShaft, .5f * applied);
    }

    private float ConstraintImpulse(int joint, float correction, float limit)
    {
        float total = Mathf.Clamp(reactions[joint] + correction, -limit, limit);
        float applied = total - reactions[joint];
        reactions[joint] = total;
        return applied;
    }

    private void Integrate(int part, float value)
    {
        impulse[part] += value;
        speed[part] += value * inverseInertia[part];
    }

    private void ReadShaft(int index, Shaft shaft)
    {
        speed[index] = shaft.Input ? shaft.Spin : shaft.Spin * .995f;
        inverseInertia[index] = 1f / shaft.Body.inertiaTensor.z;
    }

    private void SaveShaft(int index, Shaft shaft, float direction, float dt)
    {
        // Spin is an axial degree of freedom of the momentum solver. Rotating its
        // structural colliders at shaft RPM would also rotate the load-bearing joint frames.
        shaft.Spin = speed[index];
        shaft.SpinAngle = Mathf.Repeat(shaft.SpinAngle + shaft.Spin * direction * dt * Mathf.Rad2Deg, 360f);
    }

    private static void ApplyImpulse(Rigidbody body, Vector3 axis, float value)
    {
        if (body && value != 0f)
            body.AddTorque(body.rotation * axis * value, ForceMode.Impulse);
    }

    internal void UpdateVisuals()
    {
        foreach (var part in parts)
        {
            if (!part.View || !part.Body) continue;
            Transform frame = part.Body.transform;
            Quaternion spin = part is Shaft shaft ? Quaternion.AngleAxis(shaft.SpinAngle, Vector3.forward) : Quaternion.identity;
            part.View.SetPositionAndRotation(frame.TransformPoint(spin * part.ViewOffset), frame.rotation * spin * part.ViewRotation);
        }
    }

    internal void ResetPose()
    {
        foreach (var part in parts)
        {
            if (part.Failed < part.Mounts.Length)
                Place(part.Body, Point(chassis, part.Rest), chassis.rotation * part.RestRotation);
        }
        clutch.Spin = front.Spin = rear.Spin = left.Spin = right.Spin = 0f;
        OutputLeft = OutputRight = 0f;
    }

    public void Dispose()
    {
        foreach (var part in parts)
        {
            if (part.View) part.View.SetLocalPositionAndRotation(part.ViewRest, part.ViewRestRotation);
            Remove(part.Body);
        }
    }
}
