using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintVehicleLighting : MonoBehaviour
{
    private static readonly int LampOutput = Shader.PropertyToID("_LampOutput");
    [SerializeField] private Renderer[] brakeOptics;
    [SerializeField] private Renderer[] reverseOptics;
    private MaterialPropertyBlock properties;
    private float lastBrake = -1f;
    private bool lastReverse;

    private void Awake() => properties = new MaterialPropertyBlock();

    public void UpdateLamps(float brakeLoad, bool reversing)
    {
        if (Mathf.Abs(lastBrake - brakeLoad) > .035f)
        {
            lastBrake = brakeLoad;
            SetOutput(brakeOptics, Mathf.Lerp(.32f, 4.2f, brakeLoad));
        }
        if (lastReverse != reversing)
        {
            lastReverse = reversing;
            SetOutput(reverseOptics, reversing ? 2.8f : .07f);
        }
    }

    private void SetOutput(Renderer[] renderers, float value)
    {
        if (renderers == null) return;
        foreach (var part in renderers)
        {
            if (!part) continue;
            part.GetPropertyBlock(properties);
            properties.SetFloat(LampOutput, value);
            part.SetPropertyBlock(properties);
        }
    }
}
