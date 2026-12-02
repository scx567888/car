using UnityEngine;

[DefaultExecutionOrder(125)]
public sealed class SprintBmwHubVisual : MonoBehaviour
{
    [SerializeField] private Transform wheel;
    [SerializeField] private Transform rotatingDisc;
    private Transform physicalDisc, physicalCaliper, physicalUpright, caliper, pads;
    private Vector3 discOffset, caliperRest, padsRest;
    private Quaternion discRest, caliperRotation, padsRotation;
    private bool physical;

    internal Transform Wheel => wheel;
    internal Transform Disc => rotatingDisc;
    internal Transform Caliper { get; private set; }

    private void Awake()
    {
        foreach (var part in GetComponentsInChildren<SprintAssemblyPart>())
        {
            if (part.DisplayName.EndsWith("浮动卡钳")) Caliper = part.transform;
            if (part.DisplayName.EndsWith("内外摩擦片")) pads = part.transform;
        }
    }

    internal void BindBrake(Transform discBody, Transform caliperBody, Transform upright)
    {
        physicalDisc = discBody;
        physicalCaliper = caliperBody;
        physicalUpright = upright;
        caliper = Caliper;
        discRest = rotatingDisc.localRotation;
        discOffset = rotatingDisc.localPosition;
        caliperRest = caliper.localPosition;
        caliperRotation = caliper.localRotation;
        if (pads)
        {
            padsRest = caliper.InverseTransformPoint(pads.position);
            padsRotation = Quaternion.Inverse(caliper.rotation) * pads.rotation;
        }
        physical = true;
    }

    internal void ReleaseBrake()
    {
        if (!physical) return;
        rotatingDisc.SetLocalPositionAndRotation(discOffset, discRest);
        caliper.SetLocalPositionAndRotation(caliperRest, caliperRotation);
        if (pads) pads.SetPositionAndRotation(caliper.TransformPoint(padsRest), caliper.rotation * padsRotation);
        physical = false;
        physicalDisc = physicalCaliper = physicalUpright = null;
    }

    private void LateUpdate()
    {
        if(!wheel) return;
        Vector3 right=wheel.rotation*Vector3.right;
        Vector3 up=wheel.parent.up;
        Vector3 forward=Vector3.Cross(right,up).normalized;
        if(forward.sqrMagnitude<.01f) return;
        if (physicalUpright)
            transform.SetPositionAndRotation(physicalUpright.position, physicalUpright.rotation);
        else
            transform.SetPositionAndRotation(wheel.position,Quaternion.LookRotation(forward,up));
        if (physical && physicalDisc && physicalCaliper)
        {
            rotatingDisc.SetPositionAndRotation(physicalDisc.position, physicalDisc.rotation);
            caliper.SetPositionAndRotation(physicalCaliper.position, physicalCaliper.rotation);
            if (pads) pads.SetPositionAndRotation(caliper.TransformPoint(padsRest), caliper.rotation * padsRotation);
        }
        else if(rotatingDisc) rotatingDisc.rotation=wheel.rotation;
    }
}
