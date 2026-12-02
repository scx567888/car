using System.Collections.Generic;
using UnityEngine;

// The pane stays parented to its door. Clip it at the belt seal as it enters the regulator channel.
internal sealed class SprintGarageWindow
{
    private readonly MeshFilter filter;
    private readonly Mesh original, visible;
    private readonly Vector3[] positions, normals;
    private readonly Vector2[] uv;
    private readonly int[] faces;
    private readonly List<Vector3> points = new(), shading = new();
    private readonly List<Vector2> texture = new();
    private readonly List<int> indices = new();
    private readonly Vector3 travel;
    private readonly float sill;
    private float position;
    public bool Lowered { get; private set; }

    public SprintGarageWindow(MeshFilter glass)
    {
        filter = glass;
        original = glass.sharedMesh;
        positions = original.vertices;
        normals = original.normals;
        uv = original.uv;
        faces = original.triangles;
        var bounds = original.bounds;
        sill = bounds.min.y;
        travel = new Vector3(Mathf.Sign(bounds.center.x) * bounds.size.x, -bounds.size.y - .006f, .013f);
        visible = new Mesh { name = "Garage retracting glass" };
        visible.MarkDynamic();
    }

    public void Toggle() => Lowered = !Lowered;
    public void Dispose() => Object.Destroy(visible);

    public void Animate(float dt)
    {
        float next = Mathf.MoveTowards(position, Lowered ? 1 : 0, dt * .66f);
        if (next == position) return;
        position = next;
        if (position == 0) { filter.sharedMesh = original; return; }
        points.Clear(); shading.Clear(); texture.Clear(); indices.Clear();
        Vector3 offset = travel * position;
        for (int t = 0; t < faces.Length; t += 3)
        {
            int start = points.Count;
            for (int e = 0; e < 3; e++)
            {
                int a = faces[t + e], b = faces[t + (e + 1) % 3];
                float ya = positions[a].y + offset.y - sill, yb = positions[b].y + offset.y - sill;
                if (ya >= 0) Vertex(a, a, 0, offset);
                if ((ya >= 0) != (yb >= 0)) Vertex(a, b, ya / (ya - yb), offset);
            }
            for (int i = start + 2; i < points.Count; i++)
            { indices.Add(start); indices.Add(i - 1); indices.Add(i); }
        }
        visible.Clear();
        visible.SetVertices(points); visible.SetNormals(shading); visible.SetUVs(0, texture);
        visible.SetTriangles(indices, 0);
        filter.sharedMesh = visible;
    }

    private void Vertex(int a, int b, float t, Vector3 offset)
    {
        points.Add(Vector3.Lerp(positions[a], positions[b], t) + offset);
        shading.Add(Vector3.Lerp(normals[a], normals[b], t).normalized);
        texture.Add(uv.Length == positions.Length ? Vector2.Lerp(uv[a], uv[b], t) : Vector2.zero);
    }
}
