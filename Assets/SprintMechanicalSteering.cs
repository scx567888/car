using System;
using UnityEngine;
using Object = UnityEngine.Object;

internal sealed class SprintMechanicalSteering : IDisposable
{
    private sealed class TieRod
    {
        internal Rigidbody Body;
        internal ConfigurableJoint Inner, Outer;
        internal SprintBmwLinkVisual Visual;
        internal Vector3 Rest, VisualPosition;
        internal Quaternion Rotation, VisualRotation;
        internal float HalfLength;
    }

    private const float Ratio = 12.5f;
    private const float PinionRadius = .0107f;
    private const float Travel = .077f;
    private const float ColumnInertia = .28f;
    private const float HousingMass = 5.5f, RackMass = 3.8f, ColumnMass = 2.6f, TieRodMass = 1.35f;
    internal const float Mass = HousingMass + RackMass + ColumnMass + 2f * TieRodMass;
    private readonly Rigidbody chassis, housing, rack, column;
    private readonly FixedJoint housingMount;
    private readonly ConfigurableJoint rackGuide;
    private readonly HingeJoint columnBearing;
    private readonly TieRod[] rods = new TieRod[2];
    private readonly Transform housingVisual;
    private readonly Vector3 housingVisualPosition;
    private readonly Quaternion housingVisualRotation;
    private readonly Vector3 rackRest, columnRest;
    private float lastTwist, columnRadians, driverCommand;

    internal float ColumnDegrees => columnRadians * Mathf.Rad2Deg;
    internal bool Connected(int side) => housingMount && columnBearing && rackGuide && rods[side].Inner && rods[side].Outer;
    internal int FailedMountCount => (housingMount ? 0 : 1) + (columnBearing ? 0 : 1) + (rackGuide ? 0 : 1) +
        (rods[0].Inner ? 0 : 1) + (rods[0].Outer ? 0 : 1) + (rods[1].Inner ? 0 : 1) + (rods[1].Outer ? 0 : 1);

    internal SprintMechanicalSteering(Rigidbody body, Rigidbody carrier, Rigidbody left, Rigidbody right, Transform[] wheels,
        Collider[] originalColliders, Collider[] tyres)
    {
        chassis = body;
        var links = body.GetComponentsInChildren<SprintBmwLinkVisual>();
        var tags = body.GetComponentsInChildren<SprintAssemblyPart>();
        housingVisual = Array.Find(tags, part => part.DisplayName == "Servotronic 转向机")?.transform;
        if (housingVisual)
        {
            housingVisualPosition = housingVisual.localPosition;
            housingVisualRotation = housingVisual.localRotation;
        }
        var leftVisual = Array.Find(links, link => link.Wheel == wheels[0] && IsTieRod(link));
        var rightVisual = Array.Find(links, link => link.Wheel == wheels[1] && IsTieRod(link));
        Vector3 leftInner = leftVisual ? leftVisual.transform.position : left.position + body.rotation * new Vector3(.43f, -.03f, .075f);
        Vector3 rightInner = rightVisual ? rightVisual.transform.position : right.position + body.rotation * new Vector3(-.43f, -.03f, .075f);
        rackRest = body.transform.InverseTransformPoint((leftInner + rightInner) * .5f);
        columnRest = new Vector3(-.35f, .70f, .47f);
        housing = CreateBody("Steering rack housing", rackRest, HousingMass);
        rack = CreateBody("Steering rack bar", rackRest, RackMass);
        column = CreateBody("Steering column and pinion", columnRest, ColumnMass);
        column.inertiaTensor = new Vector3(.35f, .35f, ColumnInertia);
        housingMount = housing.gameObject.AddComponent<FixedJoint>();
        housingMount.connectedBody = carrier;
        housingMount.breakForce = 42000f;
        housingMount.breakTorque = 8500f;
        var shape = housing.gameObject.AddComponent<BoxCollider>();
        shape.size = new Vector3(.57f, .071f, .074f);
        rackGuide = rack.gameObject.AddComponent<ConfigurableJoint>();
        rackGuide.connectedBody = housing;
        rackGuide.autoConfigureConnectedAnchor = false;
        rackGuide.xMotion = ConfigurableJointMotion.Limited;
        rackGuide.yMotion = rackGuide.zMotion = ConfigurableJointMotion.Locked;
        rackGuide.angularXMotion = rackGuide.angularYMotion = rackGuide.angularZMotion = ConfigurableJointMotion.Locked;
        rackGuide.linearLimit = new SoftJointLimit { limit = Travel, contactDistance = .003f };
        rackGuide.breakForce = 34500f;
        rackGuide.breakTorque = 5400f;
        columnBearing = column.gameObject.AddComponent<HingeJoint>();
        columnBearing.connectedBody = chassis;
        columnBearing.axis = Vector3.forward;
        columnBearing.breakForce = 12500f;
        columnBearing.breakTorque = 1300f;

        rods[0] = MakeTieRod(left, leftInner, leftVisual, -1f);
        rods[1] = MakeTieRod(right, rightInner, rightVisual, 1f);
        Collider[] shapes = { shape, rods[0].Body.GetComponent<Collider>(), rods[1].Body.GetComponent<Collider>() };
        for (int i = 0; i < shapes.Length; i++)
        {
            foreach (var own in originalColliders)
                if (own && own.enabled) Physics.IgnoreCollision(shapes[i], own);
            foreach (var tyre in tyres)
                Physics.IgnoreCollision(shapes[i], tyre);
            for (int j = 0; j < i; j++)
                Physics.IgnoreCollision(shapes[i], shapes[j]);
        }
    }

    private static bool IsTieRod(SprintBmwLinkVisual link) =>
        link.TryGetComponent<SprintAssemblyPart>(out var part) &&
        part.ServiceStation == SprintAssemblyPart.Station.FrontAxle && part.DisplayName.EndsWith("转向横拉杆", StringComparison.Ordinal);

    private TieRod MakeTieRod(Rigidbody upright, Vector3 inner, SprintBmwLinkVisual visual, float side)
    {
        Vector3 pickup = visual ? visual.WheelPickup : new Vector3(-side * .125f, -.031f, .124f);
        Vector3 outer = upright.position + upright.rotation * pickup;
        Vector3 center = (inner + outer) * .5f;
        Vector3 rest = chassis.transform.InverseTransformPoint(center);
        Quaternion rotation = Quaternion.FromToRotation(chassis.transform.up, (outer - inner).normalized) * chassis.rotation;
        var rod = CreateBody(side < 0 ? "Left steering tie rod" : "Right steering tie rod", rest, TieRodMass);
        rod.rotation = rotation;
        rod.transform.rotation = rotation;
        var shape = rod.gameObject.AddComponent<CapsuleCollider>();
        shape.radius = .015f;
        float length = Vector3.Distance(inner, outer);
        shape.height = length + 2f * shape.radius;
        var tie = new TieRod
        {
            Body = rod, Rest = rest, Rotation = Quaternion.Inverse(chassis.rotation) * rotation,
            Inner = BallJoint(rod, rack, inner, 23000f), Outer = BallJoint(rod, upright, outer, 18500f),
            Visual = visual, HalfLength = length * .5f
        };
        if (visual)
        {
            tie.VisualPosition = visual.transform.localPosition;
            tie.VisualRotation = visual.transform.localRotation;
            visual.enabled = false;
        }
        return tie;
    }

    private Rigidbody CreateBody(string label, Vector3 localCenter, float mass)
    {
        var item = new GameObject(label, typeof(Rigidbody));
        Vector3 center = chassis.transform.TransformPoint(localCenter);
        item.transform.SetPositionAndRotation(center, chassis.rotation);
        var rigid = item.GetComponent<Rigidbody>();
        rigid.position = center;
        rigid.rotation = chassis.rotation;
        rigid.mass = mass;
        rigid.inertiaTensor = Vector3.one * .08f;
        rigid.interpolation = RigidbodyInterpolation.Interpolate;
        rigid.maxLinearVelocity = chassis.maxLinearVelocity;
        rigid.maxDepenetrationVelocity = chassis.maxDepenetrationVelocity;
        rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rigid.solverIterations = 20;
        rigid.solverVelocityIterations = 10;
        rigid.linearVelocity = chassis.GetPointVelocity(center);
        rigid.angularVelocity = chassis.angularVelocity;
        return rigid;
    }

    private static ConfigurableJoint BallJoint(Rigidbody rod, Rigidbody other, Vector3 pivot, float strength)
    {
        var joint = rod.gameObject.AddComponent<ConfigurableJoint>();
        joint.connectedBody = other;
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = rod.transform.InverseTransformPoint(pivot);
        joint.connectedAnchor = other.transform.InverseTransformPoint(pivot);
        joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
        joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
        joint.breakForce = strength;
        return joint;
    }

    internal void Step(float input, float maximumRoadAngle, float dt)
    {
        if (!columnBearing) return;
        Quaternion rotation = Quaternion.Inverse(chassis.rotation) * column.rotation;
        float twist = Mathf.Atan2(rotation.z, rotation.w) * 2f * Mathf.Rad2Deg;
        columnRadians += Mathf.DeltaAngle(lastTwist, twist) * Mathf.Deg2Rad;
        lastTwist = twist;
        Vector3 columnAxis = chassis.transform.forward;
        Vector3 rackAxis = housing.rotation * Vector3.right;
        float angularSpeed = Vector3.Dot(column.angularVelocity - chassis.angularVelocity, columnAxis);
        float speed = chassis.linearVelocity.magnitude;
        float assist = Mathf.Lerp(1f, .30f, Mathf.InverseLerp(4f, 36f, speed));
        float target = Mathf.Clamp(input, -1f, 1f) * maximumRoadAngle * Mathf.Deg2Rad * Ratio;
        driverCommand = Mathf.MoveTowards(driverCommand, target, Mathf.Lerp(19f, 7f, Mathf.InverseLerp(8f, 55f, speed)) * dt);
        float inputTorque = Mathf.Clamp(15f * (driverCommand - columnRadians) - 3.05f * angularSpeed, -34f, 34f);
        column.AddTorque(columnAxis * inputTorque);
        chassis.AddTorque(-columnAxis * inputTorque);

        if (!housingMount || !rackGuide) return;
        float displacement = Vector3.Dot(rack.position - housing.position, rackAxis);
        float rackSpeed = Vector3.Dot(rack.linearVelocity - housing.linearVelocity, rackAxis);
        float meshError = columnRadians * PinionRadius - displacement;
        float meshSpeed = angularSpeed * PinionRadius - rackSpeed;
        const float stiffness = 175000f, damping = 850f;
        // Implicit gain keeps the pinion mesh stable at the same fixed step as the chassis.
        float inverseMass = 1f / rack.mass + 1f / housing.mass + PinionRadius * PinionRadius / ColumnInertia;
        float force = (stiffness * meshError + (damping + stiffness * dt) * meshSpeed) /
            (1f + dt * inverseMass * (damping + stiffness * dt));
        const float manualLimit = 6700f;
        force = Mathf.Clamp(force, -manualLimit, manualLimit);
        rackGuide.xDrive = new JointDrive { positionSpring = 87000f, positionDamper = 2380f, maximumForce = 6600f * assist };
        rackGuide.targetPosition = Vector3.left * Mathf.Clamp(columnRadians * PinionRadius, -Travel, Travel);
        rack.AddForce(rackAxis * force);
        housing.AddForce(-rackAxis * force);
        column.AddTorque(-columnAxis * (force * PinionRadius));
        chassis.AddTorque(columnAxis * (force * PinionRadius));
    }

    internal void UpdateVisuals()
    {
        if (housingVisual) housingVisual.SetPositionAndRotation(housing.transform.position, housing.transform.rotation);
        foreach (var rod in rods)
        {
            if (!rod.Visual) continue;
            Transform physical = rod.Body.transform;
            rod.Visual.transform.SetPositionAndRotation(physical.position - physical.up * rod.HalfLength, physical.rotation);
        }
    }

    internal void ResetPose()
    {
        Reset(housing, rackRest, Quaternion.identity);
        Reset(rack, rackRest, Quaternion.identity);
        Reset(column, columnRest, Quaternion.identity);
        foreach (var rod in rods) Reset(rod.Body, rod.Rest, rod.Rotation);
        driverCommand = lastTwist = columnRadians = 0f;
    }

    private void Reset(Rigidbody rigid, Vector3 position, Quaternion rotation)
    {
        rigid.linearVelocity = rigid.angularVelocity = Vector3.zero;
        rigid.position = chassis.transform.TransformPoint(position);
        rigid.rotation = chassis.rotation * rotation;
        rigid.transform.SetPositionAndRotation(rigid.position, rigid.rotation);
    }

    public void Dispose()
    {
        if (housingVisual) housingVisual.SetLocalPositionAndRotation(housingVisualPosition, housingVisualRotation);
        foreach (var rod in rods)
        {
            if (rod.Visual)
            {
                rod.Visual.transform.SetLocalPositionAndRotation(rod.VisualPosition, rod.VisualRotation);
                rod.Visual.enabled = true;
            }
            Destroy(rod.Body);
        }
        Destroy(housing);
        Destroy(rack);
        Destroy(column);
    }

    private static void Destroy(Rigidbody rigid)
    {
        if (!rigid) return;
        rigid.gameObject.SetActive(false);
        Object.Destroy(rigid.gameObject);
    }
}
