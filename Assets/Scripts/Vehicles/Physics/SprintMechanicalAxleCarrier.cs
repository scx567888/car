using System;
using UnityEngine;
using static SprintMechanicalMounts;

internal sealed class SprintMechanicalAxleCarrier : IDisposable
{
    private readonly Rigidbody chassis;
    private readonly Transform view;
    private readonly Vector3 rest, viewRest;
    private readonly Quaternion viewRotation;
    private readonly ConfigurableJoint[] mounts = new ConfigurableJoint[4];
    internal Rigidbody Rigid { get; }
    internal float Mass { get; }
    internal int Failed
    {
        get
        {
            int count = 0;
            foreach (var mount in mounts) if (!mount) count++;
            return count;
        }
    }

    internal SprintMechanicalAxleCarrier(Rigidbody chassis, SprintAssemblyPart view, SprintMechanicalMounts builder, bool front)
    {
        this.chassis = chassis;
        this.view = view.transform;
        viewRest = this.view.localPosition;
        viewRotation = this.view.localRotation;
        rest = LocalPoint(chassis, this.view.position);
        Mass = front ? 17.6f : 23.2f;
        Rigid = builder.Body(front ? builder.FrontAxle : builder.RearAxle, view.DisplayName, this.view.position, chassis.rotation, Mass, new Vector3(1.1f, 4.2f, 3.2f));
        var center = Rigid.gameObject.AddComponent<BoxCollider>();
        center.size = new Vector3(.99f, .081f, .19f);
        builder.AddShape(center);
        for (int i = 0; i < mounts.Length; i++)
        {
            var mount = new Vector3(i % 2 == 0 ? -.49f : .49f, .104f, i < 2 ? -.21f : .21f);
            mounts[i] = Bush(Rigid, chassis, Point(Rigid, mount), front ? 110000f : 76000f,
                front ? 2300000f : 1060000f, front ? 9800f : 7700f, front ? .009f : .017f);
        }
    }

    internal void UpdateVisuals()
    {
        if (view) view.SetPositionAndRotation(Rigid.transform.position, Rigid.transform.rotation);
    }

    internal void ResetPose()
    {
        if (Failed < mounts.Length) Place(Rigid, Point(chassis, rest), chassis.rotation);
    }

    public void Dispose()
    {
        if (view) view.SetLocalPositionAndRotation(viewRest, viewRotation);
        Remove(Rigid);
    }
}
