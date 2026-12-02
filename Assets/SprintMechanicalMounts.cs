using System.Collections.Generic;
using UnityEngine;

internal sealed class SprintMechanicalMounts
{
    private readonly Rigidbody chassis;
    private readonly Collider[] original;
    private readonly List<Collider> shapes;

    internal SprintMechanicalMounts(Rigidbody chassis, Collider[] original, List<Collider> shapes)
    {
        this.chassis = chassis;
        this.original = original;
        this.shapes = shapes;
    }

    internal Rigidbody Body(string name, Vector3 position, Quaternion rotation, float mass, Vector3 inertia)
    {
        var item = new GameObject(name);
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
            Physics.IgnoreCollision(shape, own);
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
