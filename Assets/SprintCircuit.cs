using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintCircuit : MonoBehaviour
{
    [SerializeField] private Vector3[] centerline;
    [SerializeField] private MeshCollider roadSurface;
    [SerializeField, Min(2f)] private float halfWidth = 6.8f;

    [System.NonSerialized] private float[] distances;
    public float Length
    {
        get
        {
            if (distances == null || distances.Length != centerline.Length + 1) CacheDistances();
            return distances[centerline.Length];
        }
    }

    [SerializeField, Min(0f)] private float recoveryDrop;
    public float HalfWidth => halfWidth;

    public bool HasFallen(Vector3 position, float station)
    {
        if (recoveryDrop <= 0) return position.y < -6f;
        Sample(station, 0, out var center, out _);
        return position.y < center.y - recoveryDrop;
    }

    private void OnValidate() => distances = null;

    private void CacheDistances()
    {
        distances = new float[centerline.Length + 1];
        for (int i = 0; i < centerline.Length; i++)
            distances[i + 1] = distances[i] + Vector3.Distance(centerline[i], centerline[(i + 1) % centerline.Length]);
    }

    public void Sample(float distance, float offset, out Vector3 position, out Vector3 forward)
    {
        distance = Mathf.Repeat(distance, Length);
        if (distance >= Length) distance = 0;
        int segment = System.Array.BinarySearch(distances, distance);
        if (segment < 0) segment = ~segment - 1;
        int next = (segment + 1) % centerline.Length;
        float t = Mathf.InverseLerp(distances[segment], distances[segment + 1], distance);
        position = Vector3.Lerp(centerline[segment], centerline[next], t);
        var previous = centerline[(segment + centerline.Length - 1) % centerline.Length];
        var following = centerline[(next + 1) % centerline.Length];
        forward = Vector3.Lerp((centerline[next] - previous).normalized,
            (following - centerline[segment]).normalized, t).normalized;
        position += Vector3.Cross(Vector3.up, forward).normalized * offset;
    }

    public void SampleRoad(float distance, float offset, out Vector3 position, out Vector3 forward, out Vector3 normal)
    {
        Sample(distance, offset, out position, out forward);
        normal = Vector3.up;
        if (roadSurface && roadSurface.Raycast(new Ray(position + Vector3.up * 3f, Vector3.down), out var hit, 6f))
        {
            position = hit.point;
            normal = hit.normal;
            forward = Vector3.ProjectOnPlane(forward, normal).normalized;
        }
    }

    public float Project(Vector3 position, ref int segment, out Vector3 nearest)
    {
        _ = Length;
        float best = float.PositiveInfinity;
        float station = 0;
        nearest = Vector3.zero;
        int bestSegment = segment;
        int start = segment < 0 ? 0 : segment - 32;
        int count = segment < 0 ? centerline.Length : Mathf.Min(65, centerline.Length);
        for (int step = 0; step < count; step++)
        {
            int index = (start + step + centerline.Length) % centerline.Length;
            var from = centerline[index];
            var direction = centerline[(index + 1) % centerline.Length] - from;
            var flatDirection = direction;
            flatDirection.y = 0;
            var difference = position - from;
            difference.y = 0;
            float t = flatDirection.sqrMagnitude > .00001f
                ? Mathf.Clamp01(Vector3.Dot(difference, flatDirection) / flatDirection.sqrMagnitude) : 0f;
            var candidate = from + direction * t;
            var offCenter = position - candidate;
            offCenter.y = 0;
            float error = offCenter.sqrMagnitude;
            if (error >= best) continue;
            best = error;
            nearest = candidate;
            station = Mathf.Lerp(distances[index], distances[index + 1], t);
            bestSegment = index;
        }
        segment = bestSegment;
        return station;
    }

    public float SignedDistance(float from, float to) =>
        Mathf.Repeat(to - from + Length * .5f, Length) - Length * .5f;
}

