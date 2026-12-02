using UnityEngine;

// Carries only the contact sample solved by PhysX. The tyre force is computed separately.
internal sealed class SprintMechanicalContact : MonoBehaviour
{
    internal Collider Surface { get; private set; }
    internal Vector3 Point { get; private set; }
    internal Vector3 Normal { get; private set; }
    internal float Load { get; private set; }
    internal double SampleTime { get; private set; } = double.NegativeInfinity;
    internal SprintVehicleAudio Sound { get; set; }
    internal Rigidbody Upright { get; set; }
    internal SprintTire Tire { get; set; }
    internal float ImpactTolerance { get; set; } = 1f;

    private void OnCollisionEnter(Collision collision)
    {
        Record(collision);
        if (Tire != null && Upright && !Tire.Flat)
        {
            Vector3 axle = Upright.rotation * Vector3.right;
            Vector3 up = Upright.rotation * Vector3.up;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                float normalSpeed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
                float normalImpulse = Mathf.Abs(Vector3.Dot(collision.impulse, contact.normal));
                bool sidewall = Mathf.Abs(Vector3.Dot(contact.normal, axle)) > .55f;
                bool treadSupport = Vector3.Dot(contact.normal, up) > .60f &&
                    Vector3.Dot(contact.point - Upright.position, up) < 0f;
                float minimumSpeed = sidewall ? 11f : treadSupport ? 23f : 16f;
                float minimumWork = sidewall ? 7500f : treadSupport ? 25000f : 14500f;
                if (normalSpeed < minimumSpeed * ImpactTolerance || .5f * normalImpulse * normalSpeed < minimumWork * ImpactTolerance)
                    continue;
                Tire.Puncture();
                break;
            }
        }
        if (Sound) Sound.RecordImpact(collision);
    }

    private void OnCollisionStay(Collision collision)
    {
        Record(collision);
        if (Sound) Sound.RecordScrape(collision);
    }

    internal void Clear()
    {
        Surface = null;
        SampleTime = double.NegativeInfinity;
    }

    private void Record(Collision collision)
    {
        Vector3 up = Upright ? Upright.rotation * Vector3.up : Vector3.up;
        for (int i=0;i<collision.contactCount;i++)
        {
            var contact=collision.GetContact(i);
            // Walls still collide with the wheel shape, but do not count as road support.
            if (Vector3.Dot(up,contact.normal)<.38f) continue;
            float force=Mathf.Abs(Vector3.Dot(collision.impulse,contact.normal))/Time.fixedDeltaTime;
            if (SampleTime == Time.fixedTimeAsDouble && force < Load) continue;
            SampleTime = Time.fixedTimeAsDouble;
            Surface=contact.otherCollider;
            Point=contact.point;
            Normal=contact.normal;
            Load=force;
        }
    }
}
