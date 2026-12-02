using UnityEngine;

[DefaultExecutionOrder(135)]
public sealed class SprintBmwLinkVisual : MonoBehaviour
{
    [SerializeField] private Transform wheel;
    [SerializeField] private Vector3 wheelPickup;
    [SerializeField] private float restLength;
    [SerializeField] private bool followsSteer = true;
    [SerializeField] private bool changesLength;
    private Vector3 restScale;

    internal Transform Wheel => wheel;
    internal Vector3 WheelPickup => wheelPickup;

    private void Awake() => restScale=transform.localScale;

    private void LateUpdate()
    {
        if(!wheel || restLength<.001f) return;
        var frame=wheel.parent;
        Vector3 right=wheel.rotation*Vector3.right;
        Vector3 front=Vector3.Cross(right,frame.up).normalized;
        Quaternion rotation=followsSteer && front.sqrMagnitude>.01f?Quaternion.LookRotation(front,frame.up):frame.rotation;
        Vector3 delta=wheel.position+rotation*wheelPickup-transform.position;
        if(delta.sqrMagnitude<.0001f) return;
        transform.rotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
        if(changesLength)
            transform.localScale=new Vector3(restScale.x,restScale.y*delta.magnitude/restLength,restScale.z);
    }
}
