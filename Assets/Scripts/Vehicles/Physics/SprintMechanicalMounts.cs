using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class SprintMechanicalMounts
{
    private readonly Rigidbody chassis;
    private readonly Collider[] original;
    private readonly List<Collider> shapes;
    internal Transform Root { get; }
    internal Transform FrontAxle { get; }
    internal Transform RearAxle { get; }
    internal Transform Drivetrain { get; }
    internal Transform Steering { get; }
    internal Transform[] Corners { get; } = new Transform[4];
    internal IReadOnlyList<Collider> Shapes => shapes;

    internal SprintMechanicalMounts(Rigidbody chassis, Collider[] original)
    {
        this.chassis = chassis;
        this.original = original;
        shapes = new List<Collider>();
        // Independent rigidbodies are connected by joints, under a stationary ownership root.
        Root = new GameObject(chassis.name + " · Mechanical assembly").transform;
        SceneManager.MoveGameObjectToScene(Root.gameObject, chassis.gameObject.scene);
        FrontAxle = Group(Root, "Front axle");
        RearAxle = Group(Root, "Rear axle");
        Drivetrain = Group(Root, "Powertrain");
        Steering = Group(FrontAxle, "Steering");
        Corners[0] = Group(FrontAxle, "Front left");
        Corners[1] = Group(FrontAxle, "Front right");
        Corners[2] = Group(RearAxle, "Rear left");
        Corners[3] = Group(RearAxle, "Rear right");
    }

    private static Transform Group(Transform parent, string name)
    {
        var group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    internal Rigidbody Body(Transform group, string name, Vector3 position, Quaternion rotation, float mass, Vector3 inertia)
    {
        var item = new GameObject(name);
        item.transform.SetParent(group, false);
        item.transform.SetPositionAndRotation(position, rotation);
        var rigid = item.AddComponent<Rigidbody>();
        rigid.position = position;
        rigid.rotation = rotation;
        rigid.mass = mass;
        rigid.inertiaTensor = inertia;
        rigid.interpolation = RigidbodyInterpolation.Interpolate;
        rigid.maxLinearVelocity = chassis.maxLinearVelocity;
        rigid.maxDepenetrationVelocity = chassis.maxDepenetrationVelocity;
        rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rigid.solverIterations = 36;
        rigid.solverVelocityIterations = 16;
        rigid.linearVelocity = chassis.GetPointVelocity(position);
        rigid.angularVelocity = chassis.angularVelocity;
        return rigid;
    }

    internal void AddShape(Collider shape)
    {
        foreach (var own in original)
            if (own && own.enabled) Physics.IgnoreCollision(shape, own);
        foreach (var own in shapes)
            if (own && own.enabled) Physics.IgnoreCollision(shape, own);
        shapes.Add(shape);
    }

    internal static ConfigurableJoint At(Rigidbody part, Rigidbody support, Vector3 point, float force, float torque = float.PositiveInfinity)
    {
        var joint = part.gameObject.AddComponent<ConfigurableJoint>();
        joint.connectedBody = support;
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = LocalPoint(part, point);
        joint.connectedAnchor = LocalPoint(support, point);
        joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
        joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
        joint.breakForce = force;
        joint.breakTorque = torque;
        return joint;
    }

    internal static ConfigurableJoint Bush(Rigidbody part, Rigidbody support, Vector3 point, float force,
        float stiffness, float damping, float travel)
    {
        var joint = At(part, support, point, force);
        joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
        joint.linearLimit = new SoftJointLimit { limit = travel, contactDistance = .004f };
        joint.xDrive = joint.yDrive = joint.zDrive = new JointDrive
            { positionSpring = stiffness, positionDamper = damping, maximumForce = force };
        return joint;
    }

    internal static Vector3 LocalPoint(Rigidbody body, Vector3 point) => Quaternion.Inverse(body.rotation) * (point - body.position);
    internal static Vector3 Point(Rigidbody body, Vector3 point) => body.position + body.rotation * point;

    internal static void Place(Rigidbody rigid, Vector3 position, Quaternion rotation)
    {
        rigid.position = position;
        rigid.rotation = rotation;
        rigid.transform.SetPositionAndRotation(position, rotation);
        rigid.angularVelocity = rigid.linearVelocity = Vector3.zero;
    }

    internal static void Remove(Rigidbody rigid)
    {
        if (!rigid) return;
        rigid.gameObject.SetActive(false);
        Object.Destroy(rigid.gameObject);
    }
}
