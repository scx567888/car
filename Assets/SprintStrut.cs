using UnityEngine;

// Endpoints are the strut tower and the inboard pickup at the hub, in model coordinates.
[DefaultExecutionOrder(100)]
public sealed class SprintStrut : MonoBehaviour
{
    public Transform wheel;
    public Vector3 hubOffset;
    public float restLength;
    public Transform coil;
    public Transform damperBody;
    public float upperSeat = .036f;
    public float lowerSeat = .075f;
    private Vector3 mountedPosition;
    private Quaternion mountedRotation;
    private bool physical;

    private void LateUpdate()
    {
        if (!wheel) return;
        var parent = transform.parent;
        Vector3 bottom = parent.InverseTransformPoint(wheel.position) + hubOffset;
        Vector3 axis = bottom - transform.localPosition;
        if (axis.sqrMagnitude < .0001f) return;
        transform.localRotation = Quaternion.FromToRotation(Vector3.down, axis.normalized);
        float length = wheel.gameObject.activeInHierarchy ? axis.magnitude : restLength + .15f;
        Fit(length);
    }

    internal void SetWorldEnds(Vector3 top, Vector3 bottom)
    {
        if (!physical)
        {
            mountedPosition = transform.localPosition;
            mountedRotation = transform.localRotation;
            physical = true;
        }
        Vector3 axis = bottom - top;
        if (axis.sqrMagnitude < .0001f) return;
        transform.SetPositionAndRotation(top, Quaternion.FromToRotation(Vector3.down, axis));
        Fit(axis.magnitude);
    }

    internal void RestoreWorldEnds()
    {
        if (!physical) return;
        physical = false;
        transform.SetLocalPositionAndRotation(mountedPosition, mountedRotation);
        Fit(restLength);
    }

    private void Fit(float length)
    {
        damperBody.localPosition = Vector3.down * (length - restLength);
        float ratio = Mathf.Max(.05f, length - upperSeat - lowerSeat) / (restLength - upperSeat - lowerSeat);
        coil.localScale = new Vector3(1,ratio,1);
        coil.localPosition = Vector3.up * (upperSeat * (ratio - 1f));
    }
}

