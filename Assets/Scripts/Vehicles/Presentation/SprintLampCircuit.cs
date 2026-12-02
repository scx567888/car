using UnityEngine;

[DefaultExecutionOrder(250)]
public sealed class SprintLampCircuit : MonoBehaviour
{
    private Renderer[] optics;
    private Light[] lights;
    private MaterialPropertyBlock dark;
    public bool Broken { get; private set; }

    public void Break()
    {
        if (Broken) return;
        Broken = true;
        optics ??= GetComponentsInChildren<Renderer>();
        lights ??= GetComponentsInChildren<Light>();
        dark ??= new MaterialPropertyBlock();
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (!Broken) return;
        foreach (var r in optics)
        {
            r.GetPropertyBlock(dark);
            dark.SetFloat("_LampOutput",0f);
            r.SetPropertyBlock(dark);
        }
        foreach (var lamp in lights) lamp.enabled=false;
    }

    public void Restore() => Broken=false;
}
