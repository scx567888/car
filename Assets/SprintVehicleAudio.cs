using UnityEngine;

[RequireComponent(typeof(SprintVehicle))]
[DisallowMultipleComponent]
public sealed class SprintVehicleAudio : MonoBehaviour
{
    [SerializeField] private AudioSource exhaust;
    [SerializeField] private AudioSource intake;
    [SerializeField] private AudioSource tires;
    [SerializeField] private AudioSource impacts;
    [SerializeField] private AudioClip wallHit;
    [SerializeField, Range(0, 1)] private float engineGain = .65f;

    private SprintVehicle vehicle;
    private float nextImpact, nextScrape;
    private AudioClip metalImpact, metalScrape;

    private void Awake()
    {
        vehicle = GetComponent<SprintVehicle>();
        metalImpact = Resources.Load<AudioClip>("SprintBodyImpact");
        metalScrape = Resources.Load<AudioClip>("SprintBodyScrape");
    }

    private void OnEnable()
    {
        StartLoop(exhaust, .32f);
        StartLoop(intake, .32f);
        StartLoop(tires, 1f);
    }

    private void OnDisable()
    {
        if (exhaust) exhaust.Stop();
        if (intake) intake.Stop();
        if (tires) tires.Stop();
    }

    private static void StartLoop(AudioSource source, float pitch)
    {
        if (!source || !source.clip) return;
        source.volume = 0f;
        source.pitch = pitch;
        source.Play();
    }

    private void LateUpdate()
    {
        float response = 1f - Mathf.Exp(-11f * Time.deltaTime);
        float load = vehicle.EngineLoad;
        float pitch = Mathf.Clamp(vehicle.EngineRpm / 3000f, .3f, 2.56f);
        float gain = vehicle.Tuning && vehicle.Tuning.electricDrive ? 0f : engineGain;
        UpdateLoop(exhaust, pitch, gain * (.40f - load * .15f), response);
        UpdateLoop(intake, pitch, gain * (.055f + load * .46f), response);
        if (tires)
        {
            float speed = vehicle.Speed;
            float scrub = vehicle.Grounded ? Mathf.InverseLerp(.115f, .55f, vehicle.TireSlip) : 0f;
            float strength = scrub * Mathf.InverseLerp(4.5f, 13f, speed);
            UpdateLoop(tires, Mathf.Lerp(.86f, 1.25f, strength), strength * .57f, response);
        }
    }

    private static void UpdateLoop(AudioSource source, float pitch, float gain, float dt)
    {
        if (!source) return;
        source.pitch = Mathf.Lerp(source.pitch, pitch, dt);
        source.volume = Mathf.Lerp(source.volume, gain, dt);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!impacts || !wallHit || Time.time < nextImpact) return;
        bool vehicleHit = collision.rigidbody && collision.rigidbody.TryGetComponent<SprintVehicle>(out _);
        if (collision.rigidbody && !vehicleHit) return;
        float impact = 0f;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (Mathf.Abs(normal.y) > .67f) continue;
            impact = Mathf.Max(impact, Mathf.Abs(Vector3.Dot(normal, collision.relativeVelocity)));
        }
        float impulse = collision.impulse.magnitude / Mathf.Max(vehicle.Body.mass, 1f);
        if (impact < 2.25f || impulse < .48f) return;

        nextImpact = Time.time + .16f;
        float severity = Mathf.InverseLerp(.48f, 13f, impulse);
        impacts.pitch = Mathf.Lerp(1.06f, .86f, severity);
        var clip = metalImpact && (vehicleHit || severity > .47f) ? metalImpact : wallHit;
        impacts.PlayOneShot(clip, Mathf.Lerp(.26f, .94f, severity));
    }

    private void OnCollisionStay(Collision collision)
    {
        if (!impacts || !metalScrape || Time.time < nextScrape ||
            collision.impulse.magnitude < vehicle.Body.mass * .08f) return;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (Mathf.Abs(Vector3.Dot(normal, transform.right)) < .65f) continue;
            float speed = Vector3.ProjectOnPlane(collision.relativeVelocity, normal).magnitude;
            if (speed < 7.5f) continue;
            nextScrape = Time.time + .24f;
            impacts.pitch = Mathf.Lerp(.92f, 1.13f, Mathf.InverseLerp(7.5f, 30f, speed));
            impacts.PlayOneShot(metalScrape, Mathf.Lerp(.19f, .55f, Mathf.InverseLerp(7.5f, 25f, speed)));
            break;
        }
    }
}


