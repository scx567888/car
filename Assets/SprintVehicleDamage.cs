using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public sealed class SprintVehicleDamage : MonoBehaviour
{
    private sealed class Panel
    {
        public MeshFilter Filter;
        public Mesh Original, Deformed;
        public Vector3[] Rest, Vertices;
        public Color32[] Finish;
    }

    private readonly List<Panel> panels = new();
    private readonly List<Light> headlights = new();
    private readonly SprintDeformableChassis chassis = new();
    private SprintVehicleParts breakaway;
    private Rigidbody body;
    private ParticleSystem sparks;
    private float length;
    private float lastHit = float.NegativeInfinity;
    private float lastScrape = float.NegativeInfinity;
    private float powerLoss;
    private bool[] lampStates;
    private Vector3 impactVector;
    private float impactAt = float.NegativeInfinity;
    public float PowerMultiplier => 1f - powerLoss * .18f;
    public Vector3 ImpactKick => impactVector * Mathf.Exp(-11f * (Time.time - impactAt));

    public void Bind(Transform bodywork, Transform[] wheelModels, WheelCollider[] wheels)
    {
        body = GetComponent<Rigidbody>();
        float rear = 0f, front = 0f;
        bool hasDoors = bodywork.GetComponentInChildren<SprintBreakawayPart>();
        foreach (var box in GetComponents<BoxCollider>())
        {
            if (hasDoors && box.size.z > 2f)
            {
                var size = box.size;
                size.x *= .85f;
                box.size = size;
            }
            chassis.Add(box);
            rear = Mathf.Min(rear, box.center.z - box.size.z * .5f);
            front = Mathf.Max(front, box.center.z + box.size.z * .5f);
        }
        length = Mathf.Max(front - rear, 3.8f);
        foreach (var sphere in GetComponents<SphereCollider>()) chassis.Add(sphere);
        breakaway = new SprintVehicleParts(bodywork, body, wheelModels, wheels, chassis);
        foreach (var filter in bodywork.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
            panels.Add(new Panel { Filter = filter, Original = filter.sharedMesh });
        }
        foreach (var lamp in GetComponentsInChildren<Light>())
            if (lamp.transform.localPosition.z > .6f && lamp.type == LightType.Spot)
                headlights.Add(lamp);
        lampStates = new bool[headlights.Count];
        for (int i = 0; i < headlights.Count; i++) lampStates[i] = headlights[i].enabled;
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (panels.Count == 0 || hit.contactCount == 0 || Time.fixedTime - lastHit < .060f) return;
        Vector3 velocity = hit.relativeVelocity;
        float strongest = 0f;
        ContactPoint impact = default;
        for (int i = 0; i < hit.contactCount; i++)
        {
            var contact = hit.GetContact(i);
            float approach = Mathf.Abs(Vector3.Dot(velocity, contact.normal));
            if (approach <= strongest || IsUnderside(contact)) continue;
            strongest = approach;
            impact = contact;
        }
        float deltaSpeed = hit.impulse.magnitude / Mathf.Max(body.mass, 1f);
        if (strongest < 2.7f || deltaSpeed < .45f) return;

        lastHit = Time.fixedTime;
        float severity = Mathf.Sqrt(Mathf.InverseLerp(2.6f, 29f, strongest) * Mathf.InverseLerp(.45f, 18f, deltaSpeed));
        impactVector = impact.normal * (.20f * severity) + Vector3.up * (.045f * severity);
        impactAt = Time.time;
        Vector3 localPoint = transform.InverseTransformPoint(impact.point);
        Vector3 normal = transform.InverseTransformDirection(impact.normal);
        float depth = Mathf.Lerp(.018f, .53f, Mathf.Pow(severity, 1.18f));
        float reach = Mathf.Lerp(.26f, 1.08f, severity);
        Deform(localPoint, normal, Vector3.zero, reach, depth, severity);
        chassis.Dent(impact.point, impact.normal, reach, depth);
        breakaway.ApplyImpact(impact, strongest, deltaSpeed);
        if (severity > .52f)
        {
            for (int i = 0; i < hit.contactCount; i++)
            {
                var secondary = hit.GetContact(i);
                float spacing = (secondary.point - impact.point).sqrMagnitude;
                if (spacing < .25f || spacing > 1.55f || Vector3.Dot(impact.normal, secondary.normal) < .65f) continue;
                Deform(transform.InverseTransformPoint(secondary.point),
                    transform.InverseTransformDirection(secondary.normal), Vector3.zero, reach * .63f, depth * .31f, severity * .55f);
                break;
            }
        }

        if (severity > .21f) EmitSparks(impact, Vector3.ProjectOnPlane(velocity, impact.normal), Mathf.RoundToInt(9 + severity * 19));
        float front = length * .27f;
        if (severity > .50f && Mathf.Abs(localPoint.z) > front)
            powerLoss = Mathf.Clamp01(powerLoss + severity * .48f);
        if (severity > .48f && localPoint.z > front)
            for (int i = 0; i < headlights.Count; i++)
                if (Mathf.Abs(headlights[i].transform.localPosition.x - localPoint.x) < (severity > .81f ? 1.8f : .77f))
                    headlights[i].enabled = false;
    }

    private void OnCollisionStay(Collision hit)
    {
        if (panels.Count == 0 || hit.contactCount == 0 || Time.fixedTime - lastScrape < .14f) return;
        if (hit.impulse.magnitude < body.mass * .09f) return;
        Vector3 velocity = hit.relativeVelocity;
        for (int i = 0; i < hit.contactCount; i++)
        {
            var contact = hit.GetContact(i);
            if (IsUnderside(contact) || Mathf.Abs(Vector3.Dot(contact.normal, transform.right)) < .60f) continue;
            Vector3 tangent = Vector3.ProjectOnPlane(velocity, contact.normal);
            if (tangent.sqrMagnitude < 52f) continue;

            lastScrape = Time.fixedTime;
            Vector3 along = transform.InverseTransformDirection(tangent.normalized);
            Vector3 inward = transform.InverseTransformDirection(contact.normal);
            float severity = Mathf.Lerp(.21f, .58f, Mathf.InverseLerp(7.2f, 30f, tangent.magnitude));
            Deform(transform.InverseTransformPoint(contact.point), inward, along, .31f, .024f, severity);
            chassis.Dent(contact.point, contact.normal, .31f, .024f);
            EmitSparks(contact, tangent, 7);
            break;
        }
    }

    private bool IsUnderside(ContactPoint contact)
    {
        Vector3 local = transform.InverseTransformPoint(contact.point);
        return local.y < .37f && Mathf.Abs(Vector3.Dot(contact.normal, transform.up)) > .62f;
    }

    private void Deform(Vector3 center, Vector3 inward, Vector3 along, float radius, float depth, float severity)
    {
        bool scraping = along.sqrMagnitude > .5f;
        Vector3 foldAxis = Vector3.Cross(inward, Vector3.up);
        if (foldAxis.sqrMagnitude < .08f) foldAxis = Vector3.Cross(inward, Vector3.forward);
        foldAxis.Normalize();
        foreach (var part in panels)
        {
            if (!part.Filter.gameObject.activeInHierarchy) continue;
            Matrix4x4 toCar = transform.worldToLocalMatrix * part.Filter.transform.localToWorldMatrix;
            Matrix4x4 toMesh = toCar.inverse;
            Vector3 boundsPoint = part.Original.bounds.ClosestPoint(toMesh.MultiplyPoint3x4(center));
            Vector3 delta = toCar.MultiplyPoint3x4(boundsPoint) - center;
            if (delta.sqrMagnitude > radius * radius * (along == Vector3.zero ? 1.4f : 4f)) continue;

            part.Rest ??= part.Original.vertices;
            part.Vertices ??= (Vector3[])part.Rest.Clone();
            part.Finish ??= new Color32[part.Rest.Length];
            bool changed = false;
            for (int i = 0; i < part.Rest.Length; i++)
            {
                Vector3 vertex = toCar.MultiplyPoint3x4(part.Rest[i]);
                Vector3 radial = vertex - center;
                Vector3 offset = radial - along * (Vector3.Dot(radial, along) * .59f);
                offset.y *= .78f;
                float distance = offset.magnitude;
                if (distance >= radius) continue;

                float weight = Mathf.SmoothStep(0f, 1f, 1f - distance / radius);
                float seam = Vector3.Dot(radial, foldAxis);
                float crease = 1f + Mathf.Sin(seam * 26f + radial.y * 16f) * severity * .22f;
                Vector3 prior = toCar.MultiplyVector(part.Vertices[i] - part.Rest[i]);
                Vector3 move = inward * (depth * crease * weight);
                if (!scraping)
                    move += (Vector3.down * .19f + foldAxis * (Mathf.Sin(seam * 18f) * .14f)) *
                        (depth * weight * (1f - Mathf.Abs(inward.y)));
                part.Vertices[i] = part.Rest[i] + toMesh.MultiplyVector(Vector3.ClampMagnitude(prior + move, .62f));
                var finish = part.Finish[i];
                finish.r = (byte)Mathf.Max(finish.r, Mathf.RoundToInt(Mathf.Clamp01(severity * weight * (scraping ? 1.8f : 1.23f)) * 255f));
                finish.g = (byte)Mathf.Max(finish.g, Mathf.RoundToInt(Mathf.Clamp01((prior + move).magnitude * 2.5f) * 255f));
                part.Finish[i] = finish;
                changed = true;
            }

            if (!changed) continue;
            if (!part.Deformed)
            {
                part.Deformed = Instantiate(part.Original);
                part.Deformed.name = part.Original.name + " (collision damage)";
                part.Deformed.MarkDynamic();
                part.Filter.sharedMesh = part.Deformed;
            }
            part.Deformed.SetVertices(part.Vertices);
            part.Deformed.SetColors(part.Finish);
            part.Deformed.RecalculateBounds();
            part.Deformed.RecalculateNormals();
        }
    }

    public void Repair()
    {
        if (lampStates == null) return;
        breakaway.Repair();
        chassis.Repair();
        foreach (var part in panels)
        {
            if (!part.Deformed) continue;
            part.Filter.sharedMesh = part.Original;
            Destroy(part.Deformed);
            part.Deformed = null;
            part.Vertices = null;
            part.Finish = null;
        }
        for (int i = 0; i < headlights.Count; i++) headlights[i].enabled = lampStates[i];
        if (sparks) sparks.Clear();
        powerLoss = 0f;
        impactVector = Vector3.zero;
        impactAt = float.NegativeInfinity;
        lastHit = lastScrape = float.NegativeInfinity;
    }

    private void EmitSparks(ContactPoint contact, Vector3 tangent, int count)
    {
        if (!sparks)
        {
            var sparkMaterial = Resources.Load<Material>("SprintImpactSparks");
            if (!sparkMaterial) return;
            var effect = new GameObject("Impact sparks");
            effect.SetActive(false);
            effect.transform.SetParent(transform, false);
            sparks = effect.AddComponent<ParticleSystem>();
            var settings = sparks.main;
            settings.playOnAwake = false;
            settings.loop = false;
            settings.duration = .6f;
            settings.maxParticles = 64;
            settings.gravityModifier = .82f;
            settings.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = sparks.shape;
            shape.enabled = false;
            var emission = sparks.emission;
            emission.enabled = false;
            var renderer = effect.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2.4f;
            renderer.velocityScale = .105f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            effect.SetActive(true);
        }

        Vector3 direction = tangent.normalized;
        float drag = Mathf.Min(tangent.magnitude * .22f, 8f);
        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            emit.position = contact.point + contact.normal * .045f;
            emit.velocity = direction * drag + contact.normal * Random.Range(.5f, 2.6f) +
                Random.insideUnitSphere * 3.2f + Vector3.up * Random.Range(.8f, 4.3f);
            emit.startLifetime = Random.Range(.17f, .48f);
            emit.startSize = Random.Range(.035f, .069f);
            emit.startColor = Color.Lerp(new Color(.99f,.36f,.07f), new Color(1f,.90f,.38f), Random.value);
            sparks.Emit(emit, 1);
        }
    }

    private void OnDestroy()
    {
        breakaway?.Dispose();
        foreach (var part in panels)
            if (part.Deformed) Destroy(part.Deformed);
    }
}
