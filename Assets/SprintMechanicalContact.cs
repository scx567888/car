using UnityEngine;

// Carries only the contact sample solved by PhysX. The tyre force is computed separately.
internal sealed class SprintMechanicalContact : MonoBehaviour
{
    internal Collider Surface { get; private set; }
    internal Vector3 Point { get; private set; }
    internal Vector3 Normal { get; private set; }
    internal float Load { get; private set; }
    internal float SampleTime { get; private set; } = float.NegativeInfinity;

    private void OnCollisionEnter(Collision collision) => Record(collision);
    private void OnCollisionStay(Collision collision) => Record(collision);

    internal void Clear()
    {
        Surface = null;
        SampleTime = float.NegativeInfinity;
    }

    private void Record(Collision collision)
    {
        Vector3 up = -Physics.gravity.normalized;
        for (int i=0;i<collision.contactCount;i++)
        {
            var contact=collision.GetContact(i);
            // Walls still collide with the wheel shape, but do not count as road support.
            if (Vector3.Dot(up,contact.normal)<.38f) continue;
            float force=Mathf.Abs(Vector3.Dot(collision.impulse,contact.normal))/Time.fixedDeltaTime;
            if (SampleTime==Time.fixedTime && force<Load) continue;
            SampleTime=Time.fixedTime;
            Surface=contact.otherCollider;
            Point=contact.point;
            Normal=contact.normal;
            Load=force;
        }
    }
}
