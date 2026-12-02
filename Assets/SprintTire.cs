using System;
using System.Collections.Generic;
using UnityEngine;

// Vertical compliance is measured at the contact patch. The rim and brake meshes stay rigid.
internal sealed class SprintTire
{
    private sealed class Skin
    {
        public MeshFilter filter;
        public Mesh original, mesh;
        public Renderer renderer;
        public Vector3[] rest, points;
        public float radius;
    }

    private readonly List<Skin> skins = new();
    private readonly WheelCollider wheel;
    private readonly float radius;
    private float deflection, lastUpdate, pressureLoss;
    private Vector3 normal;
    private bool loaded;
    public bool Flat { get; private set; }

    public SprintTire(WheelCollider wheel, Transform visual)
    {
        this.wheel = wheel;
        radius = wheel.radius;
        foreach (var f in visual.GetComponentsInChildren<MeshFilter>())
        {
            string n = f.name.ToLowerInvariant();
            var material = f.GetComponent<Renderer>()?.sharedMaterial;
            if (!(n.Contains("rubber") || n.Contains("sidewall") || n.Contains("tread") ||
                material && material.name.StartsWith("Tireside",StringComparison.OrdinalIgnoreCase))) continue;
            if (!f.sharedMesh || !f.sharedMesh.isReadable) continue;
            skins.Add(new Skin { filter=f, renderer=f.GetComponent<Renderer>(), original=f.sharedMesh, radius=f.sharedMesh.bounds.extents.y });
        }
    }

    public void Puncture() => Flat = true;
    public void Repair()
    {
        Flat = false;
        deflection = pressureLoss = 0;
        wheel.radius = radius;
    }

    public void Step(bool grounded, WheelHit hit, float dt)
    {
        normal = grounded ? hit.normal : wheel.transform.up;
        loaded = grounded;
        float load = grounded ? Mathf.Clamp(hit.force / Mathf.Max(1f,wheel.sprungMass * 9.81f),0,2.5f) : 0;
        pressureLoss = Mathf.MoveTowards(pressureLoss, Flat ? 1f : 0f, dt * 1.6f);
        float compression = Mathf.Lerp(.038f, .185f, pressureLoss) * Mathf.Sqrt(load);
        float target = radius * Mathf.Clamp(compression,0,Flat ? .25f : .075f);
        deflection = Mathf.Lerp(deflection,target,1f-Mathf.Exp(-15f*dt));
        // The tyre mesh absorbs transient load. Changing the physics radius on every
        // bump feeds the suspension impulse back into the next contact.
        float effectiveRadius = radius * (1f - .14f * pressureLoss);
        if (Mathf.Abs(wheel.radius-effectiveRadius) > .0004f) wheel.radius = effectiveRadius;
    }

    public void Render()
    {
        if (Time.time < lastUpdate) return;
        lastUpdate = Time.time + .031f;
        foreach (var skin in skins)
        {
            if (!skin.renderer.isVisible) continue;
            if (!skin.mesh)
            {
                skin.mesh = UnityEngine.Object.Instantiate(skin.original);
                skin.mesh.MarkDynamic();
                skin.rest = skin.original.vertices;
                skin.points = new Vector3[skin.rest.Length];
                skin.filter.sharedMesh = skin.mesh;
            }
            Vector3 axis = skin.filter.transform.InverseTransformDirection(normal).normalized;
            Vector3 center = skin.original.bounds.center;
            float r = skin.radius;
            float radial = Flat ? .94f : 1f;
            float limit = -r * (radial - (loaded ? deflection/radius : 0f));
            for (int i=0;i<skin.rest.Length;i++)
            {
                Vector3 p=skin.rest[i]-center;
                p.y*=radial; p.z*=radial;
                float depth = Mathf.Max(0,limit-Vector3.Dot(p,axis));
                p += axis * depth;
                p.x += Mathf.Sign(p.x)*depth*.36f*Mathf.Clamp01(Mathf.Abs(p.x)/.07f);
                skin.points[i]=center+p;
            }
            skin.mesh.vertices=skin.points;
        }
    }
    public void Dispose()
    {
        foreach(var skin in skins) if(skin.mesh) UnityEngine.Object.Destroy(skin.mesh);
    }
}
