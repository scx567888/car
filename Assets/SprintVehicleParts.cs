using System.Collections.Generic;
using UnityEngine;

internal sealed class SprintVehicleParts
{
    private sealed class Part
    {
        public SprintBreakawayPart.Kind Type;
        public Transform Model;
        public Collider Collider;
        public WheelCollider Wheel;
        public Bounds Bounds;
        public Bounds ImpactBounds;
        public bool Detached;
    }

    private readonly List<Part> parts = new();
    private readonly List<GameObject> debris = new();
    private readonly Rigidbody body;
    private readonly Collider[] ownerColliders;
    private Mesh wheelHull;

    public SprintVehicleParts(Transform model, Rigidbody body, Transform[] wheelModels, WheelCollider[] wheels,
        SprintDeformableChassis chassis)
    {
        this.body = body;
        var chassisContact = body.GetComponent<BoxCollider>()?.sharedMaterial;
        foreach (var marker in model.GetComponentsInChildren<SprintBreakawayPart>())
        {
            var bounds = ModelBounds(marker.transform, marker);
            if (bounds.size.sqrMagnitude < .005f) continue;
            var collider = marker.gameObject.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = AttachedSize(marker.Type, bounds);
            collider.sharedMaterial = chassisContact;
            chassis.Add(collider);
            parts.Add(new Part { Type = marker.Type, Model = marker.transform, Collider = collider, Bounds = bounds });
        }

        for (int i = 0; i < wheels.Length; i++)
        {
            if (!wheelModels[i]) continue;
            var wheel = wheels[i];
            var bounds = ModelBounds(wheelModels[i]);
            var knuckle = new GameObject("Wheel side impact collider").transform;
            knuckle.SetParent(body.transform, false);
            knuckle.localPosition = body.transform.InverseTransformPoint(wheelModels[i].position);
            // The WheelCollider supports the tire vertically. This shape handles strikes at
            // the hub, with rounded ends and clearance above short curbs.
            var shape = knuckle.gameObject.AddComponent<CapsuleCollider>();
            shape.direction = 2;
            shape.radius = Mathf.Clamp(bounds.size.x * .44f, .065f, wheel.radius * .38f);
            shape.height = wheel.radius * 1.34f;
            shape.sharedMaterial = chassisContact;
            var impactBounds = new Bounds(Vector3.zero, new Vector3(shape.radius * 2f, wheel.radius * 1.20f, shape.height));
            parts.Add(new Part { Type = SprintBreakawayPart.Kind.Wheel, Model = wheelModels[i], Collider = shape, Wheel = wheel,
                Bounds = bounds, ImpactBounds = impactBounds });
        }
        ownerColliders = body.GetComponentsInChildren<Collider>();
    }

    public void ApplyImpact(ContactPoint contact, float normalSpeed, float deltaSpeed)
    {
        Part closest = null;
        float best = float.PositiveInfinity;
        Vector3 normal = body.transform.InverseTransformDirection(contact.normal);
        foreach (var part in parts)
        {
            if (part.Detached || !part.Model.gameObject.activeInHierarchy) continue;
            bool direct = contact.thisCollider == part.Collider;
            var local = part.Collider.transform.InverseTransformPoint(contact.point);
            var bounds = part.Collider is BoxCollider panel ? new Bounds(panel.center, panel.size) : part.ImpactBounds;
            float distance = Mathf.Sqrt(bounds.SqrDistance(local));
            if (!CanDetach(part.Type, direct, distance, normal, normalSpeed, deltaSpeed)) continue;
            float score = direct ? -1f : distance;
            // A low strike centered on the hub can touch the nearby door proxy first.
            if (part.Wheel && Mathf.Abs(normal.x) > .65f && Mathf.Abs(local.y) < part.Wheel.radius * .57f &&
                Mathf.Abs(local.z) < part.Wheel.radius * .55f && distance < .12f)
                score = -1.1f;
            if (score >= best) continue;
            closest = part;
            best = score;
        }
        if (closest != null) Detach(closest, contact.normal, normalSpeed);
    }

    private static bool CanDetach(SprintBreakawayPart.Kind type, bool direct, float distance, Vector3 normal,
        float speed, float delta)
    {
        return type switch
        {
            SprintBreakawayPart.Kind.Mirror => speed >= 6.5f && delta >= .35f &&
                (direct || distance < .11f && Mathf.Abs(normal.x) > .50f),
            SprintBreakawayPart.Kind.Door => speed >= 12.5f && delta >= 2.2f &&
                (direct || distance < .18f && Mathf.Abs(normal.x) > .58f),
            SprintBreakawayPart.Kind.Hood => speed >= 19.0f && delta >= 5f &&
                (direct || distance < .72f && normal.z < -.68f),
            _ => speed >= 18.5f && delta >= 3.6f &&
                (direct || distance < .17f && Mathf.Abs(normal.x) > .65f)
        };
    }

    private void Detach(Part part, Vector3 inward, float speed)
    {
        Vector3 center = part.Model.TransformPoint(part.Bounds.center);
        Vector3 outward = -inward;
        var kind = part.Type;
        var loose = new GameObject("Detached " + part.Model.name, typeof(Rigidbody));
        loose.transform.SetPositionAndRotation(center + outward * .12f + Vector3.up * .095f, part.Model.rotation);
        var visual = Object.Instantiate(part.Model.gameObject, loose.transform, false);
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = part.Model.lossyScale;
        visual.transform.localPosition = -Vector3.Scale(part.Bounds.center, visual.transform.localScale);
        foreach (var attachedShape in visual.GetComponentsInChildren<Collider>(true))
            attachedShape.enabled = false;

        Collider shape;
        if (kind == SprintBreakawayPart.Kind.Wheel)
        {
            var wheelShape = loose.AddComponent<MeshCollider>();
            if (!wheelHull) wheelHull = MakeWheelHull();
            wheelShape.sharedMesh = wheelHull;
            wheelShape.convex = true;
            // The reusable cylinder is one meter long and one meter in diameter.
            wheelShape.transform.localScale = new Vector3(Mathf.Max(.16f, part.Bounds.size.x),
                part.Wheel.radius * 2f, part.Wheel.radius * 2f);
            visual.transform.localScale = new Vector3(1f / loose.transform.localScale.x,
                1f / loose.transform.localScale.y, 1f / loose.transform.localScale.z);
            visual.transform.localPosition = -Vector3.Scale(part.Bounds.center, visual.transform.localScale);
            shape = wheelShape;
        }
        else
        {
            var panel = loose.AddComponent<BoxCollider>();
            var size = part.Bounds.size;
            if (kind == SprintBreakawayPart.Kind.Door) size.x = Mathf.Min(size.x, .16f);
            if (kind == SprintBreakawayPart.Kind.Hood) size.y = Mathf.Min(size.y, .13f);
            panel.size = new Vector3(Mathf.Max(.055f,size.x), Mathf.Max(.055f,size.y), Mathf.Max(.055f,size.z));
            shape = panel;
        }

        var rigid = loose.GetComponent<Rigidbody>();
        rigid.mass = kind switch
        {
            SprintBreakawayPart.Kind.Wheel => 19f,
            SprintBreakawayPart.Kind.Door => 29f,
            SprintBreakawayPart.Kind.Hood => 17f,
            _ => 2.4f
        };
        rigid.collisionDetectionMode = kind == SprintBreakawayPart.Kind.Wheel ?
            CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.ContinuousDynamic;
        rigid.interpolation = RigidbodyInterpolation.Interpolate;
        var along = Vector3.ProjectOnPlane(body.GetPointVelocity(center), inward);
        rigid.linearVelocity = along * .87f + outward * Mathf.Clamp(speed * .16f, 1.8f, 6.3f) +
            Vector3.up * (kind == SprintBreakawayPart.Kind.Hood ? 3.2f : 1.3f);
        rigid.angularVelocity = body.angularVelocity + Vector3.Cross(Vector3.up, outward) * 5f +
            (kind == SprintBreakawayPart.Kind.Wheel ? part.Model.right * 12f : Vector3.up * 1.8f);
        foreach (var owner in ownerColliders)
            if (owner && owner.enabled && !(owner is WheelCollider))
                Physics.IgnoreCollision(shape, owner);
        part.Detached = true;
        part.Collider.enabled = false;
        part.Model.gameObject.SetActive(false);
        if (part.Wheel)
        {
            part.Wheel.motorTorque = part.Wheel.brakeTorque = 0f;
            part.Wheel.enabled = false;
        }
        debris.RemoveAll(item => !item);
        debris.Add(loose);
        Object.Destroy(loose, 24f);
    }

    public void Repair()
    {
        ClearDebris();
        foreach (var part in parts)
        {
            if (!part.Detached) continue;
            part.Model.gameObject.SetActive(true);
            part.Collider.enabled = true;
            if (part.Wheel) part.Wheel.enabled = true;
            part.Detached = false;
        }
    }

    public void Dispose()
    {
        ClearDebris();
        if (wheelHull) Object.Destroy(wheelHull);
    }

    private void ClearDebris()
    {
        foreach (var item in debris)
        {
            if (!item) continue;
            item.SetActive(false);
            Object.Destroy(item);
        }
        debris.Clear();
    }

    private static Vector3 AttachedSize(SprintBreakawayPart.Kind type, Bounds bounds)
    {
        var size = bounds.size;
        if (type == SprintBreakawayPart.Kind.Door) size.x = Mathf.Min(size.x, .25f);
        if (type == SprintBreakawayPart.Kind.Hood) size.y = Mathf.Clamp(size.y, .08f, .20f);
        return Vector3.Max(size, Vector3.one * .04f);
    }

    private static Bounds ModelBounds(Transform part, SprintBreakawayPart marker = null)
    {
        bool first = true;
        Bounds result = default;
        foreach (var filter in part.GetComponentsInChildren<MeshFilter>())
        {
            if (marker && filter.GetComponentInParent<SprintBreakawayPart>() != marker) continue;
            var mesh = filter.sharedMesh;
            var local = part.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            if (!mesh) continue;
            var bounds = mesh.bounds;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                var p = local.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z)));
                if (first) { result = new Bounds(p, Vector3.zero); first = false; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    private static Mesh MakeWheelHull()
    {
        const int segments = 14;
        var points = new Vector3[segments * 2];
        var faces = new List<int>();
        for (int i = 0; i < segments; i++)
        {
            float angle = 2f * Mathf.PI * i / segments;
            var ring = new Vector3(.5f, Mathf.Cos(angle) * .5f, Mathf.Sin(angle) * .5f);
            points[i] = ring;
            points[i + segments] = new Vector3(-.5f, ring.y, ring.z);
            int next = (i + 1) % segments;
            faces.AddRange(new[] { i, i + segments, next, next, i + segments, next + segments });
            if (i > 0 && i < segments - 1)
                faces.AddRange(new[] { 0, i, i + 1, segments, i + 1 + segments, i + segments });
        }
        var mesh = new Mesh { name = "Detached wheel rigidbody hull", vertices = points, triangles = faces.ToArray() };
        mesh.RecalculateBounds();
        return mesh;
    }
}
