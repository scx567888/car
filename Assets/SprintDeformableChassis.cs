using System.Collections.Generic;
using UnityEngine;

internal sealed class SprintDeformableChassis
{
    private sealed class Volume
    {
        public Collider Collider;
        public Vector3 Center, Size;
        public float Radius;
    }

    private readonly List<Volume> volumes = new();

    public void Add(Collider collider)
    {
        if (collider is BoxCollider box)
            volumes.Add(new Volume { Collider = box, Center = box.center, Size = box.size });
        else if (collider is SphereCollider sphere)
            volumes.Add(new Volume { Collider = sphere, Center = sphere.center, Radius = sphere.radius });
    }

    public void Dent(Vector3 contact, Vector3 inward, float reach, float depth)
    {
        foreach (var volume in volumes)
        {
            if (!volume.Collider.enabled || !volume.Collider.gameObject.activeInHierarchy) continue;
            var frame = volume.Collider.transform;
            Vector3 point = frame.InverseTransformPoint(contact);
            Vector3 direction = frame.InverseTransformDirection(inward);
            if (volume.Collider is BoxCollider box)
            {
                var closest = new Bounds(box.center, box.size).ClosestPoint(point);
                float weight = Influence(Vector3.Distance(closest, point), reach);
                if (weight <= 0f) continue;

                int axis = DominantAxis(direction);
                float sign = Mathf.Sign(direction[axis]);
                var center = box.center;
                var size = box.size;
                if ((point[axis] - center[axis]) * sign > .07f) continue;

                // Move the struck face inward while keeping its opposite face anchored.
                float minimum = volume.Size[axis] * (volume.Size[axis] > 1.1f ? .54f : .28f);
                float squash = Mathf.Min(depth * weight * .80f, Mathf.Max(0f, size[axis] - minimum));
                size[axis] -= squash;
                center[axis] += sign * squash * .5f;
                box.size = size;
                box.center = center;
            }
            else if (volume.Collider is SphereCollider sphere)
            {
                float dist = Mathf.Max(0f, Vector3.Distance(point, sphere.center) - sphere.radius);
                float weight = Influence(dist, reach);
                if (weight <= 0f) continue;
                Vector3 offset = sphere.center - volume.Center + direction * (depth * weight * .65f);
                sphere.center = volume.Center + Vector3.ClampMagnitude(offset, .43f);
                sphere.radius = Mathf.Max(volume.Radius * .62f, sphere.radius - depth * weight * .18f);
            }
        }
    }

    public void Repair()
    {
        foreach (var volume in volumes)
        {
            if (volume.Collider is BoxCollider box)
            {
                box.center = volume.Center;
                box.size = volume.Size;
            }
            else if (volume.Collider is SphereCollider sphere)
            {
                sphere.center = volume.Center;
                sphere.radius = volume.Radius;
            }
        }
    }

    private static int DominantAxis(Vector3 v)
    {
        float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
        return x > y && x > z ? 0 : y > z ? 1 : 2;
    }

    private static float Influence(float distance, float reach) =>
        1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.04f, reach, distance));
}
