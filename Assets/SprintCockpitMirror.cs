using UnityEngine;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
public sealed class SprintCockpitMirror : MonoBehaviour
{
    [SerializeField] private Transform driverEye;
    [SerializeField] private Renderer mirrorFace;
    [SerializeField] private Camera rearView;
    private RenderTexture reflection;
    private float refreshAt;

    private void LateUpdate()
    {
        var view = Camera.main;
        rearView.enabled = false;
        if (!view || (view.transform.position - driverEye.position).sqrMagnitude > .63f ||
            Vector3.Dot(view.transform.forward, transform.forward) < .30f || Time.unscaledTime < refreshAt)
            return;

        if (!reflection)
        {
            reflection = new RenderTexture(320,96,16) { name = "Cabin rear view" };
            rearView.targetTexture = reflection;
            var settings = rearView.GetUniversalAdditionalCameraData();
            settings.renderPostProcessing = false;
            settings.renderShadows = false;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_BaseMap",reflection);
            mirrorFace.SetPropertyBlock(properties);
        }
        refreshAt = Time.unscaledTime + .07f;
        rearView.enabled = true;
    }

    private void OnDisable()
    {
        if (rearView) rearView.enabled = false;
    }

    private void OnDestroy()
    {
        if (rearView) rearView.targetTexture = null;
        if (reflection) Destroy(reflection);
    }
}
