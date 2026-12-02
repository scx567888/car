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
    private readonly float radius;
    private float deflection, lastUpdate, pressureLoss;
    private Vector3 normal;
    private bool loaded;
    public bool Flat { get; private set; }
    internal float PressureLoss => pressureLoss;

    public SprintTire(float radius, Transform visual)
    {
        this.radius = radius;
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

    public void Step(bool grounded, Vector3 surfaceNormal, float loadRatio, float dt)
    {
        normal = surfaceNormal;
        loaded = grounded;
        float load = grounded ? Mathf.Clamp(loadRatio, 0f, 2.5f) : 0f;
        pressureLoss = Mathf.MoveTowards(pressureLoss, Flat ? 1f : 0f, dt * 1.6f);
        float compression = Mathf.Lerp(.038f, .185f, pressureLoss) * Mathf.Sqrt(load);
        float target = radius * Mathf.Clamp(compression,0,Flat ? .25f : .075f);
        deflection = Mathf.Lerp(deflection,target,1f-Mathf.Exp(-15f*dt));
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
        foreach (var skin in skins)
        {
            if (!skin.mesh) continue;
            if (skin.filter) skin.filter.sharedMesh = skin.original;
            UnityEngine.Object.Destroy(skin.mesh);
        }
    }
}
