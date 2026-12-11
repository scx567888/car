using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
[DisallowMultipleComponent]
public sealed class SprintBreakable : MonoBehaviour
{
    [SerializeField] private GameObject intact;
    [SerializeField] private GameObject debris;
    [SerializeField] private Rigidbody[] fragments;
    [SerializeField] private AudioSource impactAudio;
    [SerializeField] private AudioClip impactClip;
    [SerializeField, Min(1f)] private float impactSpeed = 4.8f;
    [SerializeField] private bool lightweight;

    private static readonly RaycastHit[] GroundHits = new RaycastHit[8];
    private Rigidbody body;
    private Collider shell;
    private Pose start;
    private Pose[] fragmentPoses;
    private float hideAt;
    private AudioClip[] breakSamples;
    private int soundVariant = -1;
    public bool IsBroken { get; private set; }
    public bool IsLightweight => lightweight;

    private void Initialize()
    {
        if (body) return;
        body = GetComponent<Rigidbody>();
        shell = GetComponent<Collider>();
        start = new Pose(transform.position, transform.rotation);
        fragmentPoses = new Pose[fragments.Length];
        for (int i = 0; i < fragments.Length; i++)
        {
            Transform part = fragments[i].transform;
            fragmentPoses[i] = new Pose(part.localPosition, part.localRotation);
        }
        if (impactAudio)
        {
            var bank = SprintVehicleSoundBank.Shared;
            string material = (name + " " + (impactClip ? impactClip.name : "")).ToLowerInvariant();
            breakSamples = material.Contains("wood") || material.Contains("crate") || material.Contains("pallet") ?
                bank.Wood : bank.Plastic;
            impactAudio.spatialBlend = 1f;
            impactAudio.rolloffMode = AudioRolloffMode.Linear;
            impactAudio.minDistance = 2.4f;
            impactAudio.maxDistance = 65f;
            impactAudio.dopplerLevel = .08f;
        }
    }

    private void Awake() => Initialize();

    public void Restore()
    {
        Initialize();
        if (debris.activeSelf) debris.SetActive(false);
        if (impactAudio) impactAudio.Stop();

        IsBroken = false;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = lightweight;
        if (!lightweight) body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        body.position = start.position;
        body.rotation = start.rotation;
        transform.SetPositionAndRotation(start.position, start.rotation);
        if (!lightweight)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.Sleep();
        }
        intact.SetActive(true);
        shell.enabled = true;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (lightweight || IsBroken || collision.relativeVelocity.sqrMagnitude < impactSpeed * impactSpeed) return;
        var other = collision.rigidbody;
        if (!other || !other.TryGetComponent<SprintVehicle>(out _)) return;
        var momentum = Vector3.ClampMagnitude(other.linearVelocity * .57f + body.linearVelocity * .24f, 17f);
        Break(collision.GetContact(0).point, momentum, collision.relativeVelocity.magnitude);
    }

    private void OnTriggerEnter(Collider hit)
    {
        var vehicle = hit.attachedRigidbody;
        if (!lightweight || IsBroken || hit is WheelCollider || !vehicle ||
            !vehicle.TryGetComponent<SprintVehicle>(out _)) return;

        var strike = hit.ClosestPoint(shell.bounds.center);
        var velocity = Vector3.ProjectOnPlane(vehicle.GetPointVelocity(strike), Vector3.up);
        float speed = velocity.magnitude;
        if (speed < impactSpeed) return;

        var approach = Vector3.ProjectOnPlane(shell.bounds.center - vehicle.worldCenterOfMass, Vector3.up).normalized;
        float closingSpeed = Mathf.Max(0f, Vector3.Dot(velocity, approach));
        // A hollow prop takes momentum from the car according to its own mass.
        float effectiveMass = body.mass * vehicle.mass / (body.mass + vehicle.mass);
        strike.y = vehicle.worldCenterOfMass.y;
        vehicle.AddForceAtPosition(-approach * (closingSpeed * effectiveMass), strike, ForceMode.Impulse);
        Break(shell.bounds.center, Vector3.ClampMagnitude(velocity * .32f, 13f), speed);
    }

    private void OnTriggerStay(Collider hit) => OnTriggerEnter(hit);

    private void Break(Vector3 strike, Vector3 momentum, float speed)
    {
        IsBroken = true;
        if (impactAudio)
        {
            if (soundVariant < 0) soundVariant = (int)((EntityId.ToULong(GetEntityId()) & int.MaxValue) % (ulong)breakSamples.Length);
            var clip = breakSamples[soundVariant];
            soundVariant = (soundVariant + 1) % breakSamples.Length;
            float strength = Mathf.InverseLerp(impactSpeed, 19f, speed);
            impactAudio.pitch = Mathf.Lerp(1.09f, .90f, strength) + Random.Range(-.07f, .07f);
            if (clip || impactClip)
                impactAudio.PlayOneShot(clip ? clip : impactClip, Mathf.Lerp(.43f, .91f, strength));
        }
        hideAt = Time.time + (lightweight ? 5f : 8f);
        shell.enabled = false;
        intact.SetActive(false);
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;

        for (int i = 0; i < fragments.Length; i++)
            fragments[i].transform.SetLocalPositionAndRotation(fragmentPoses[i].position, fragmentPoses[i].rotation);

        debris.SetActive(true);
        for (int i = 0; i < fragments.Length; i++)
        {
            Rigidbody part = fragments[i];
            Vector3 outward = Vector3.ProjectOnPlane(part.position - strike, Vector3.up).normalized;
            part.linearVelocity = momentum + outward * (2.15f + i % 3) + Vector3.up * (1.75f + (i % 4) * .85f);
            part.angularVelocity = new Vector3(2.3f + i, i % 2 == 0 ? 5.1f : -5.1f, 1.9f + i % 4);
        }
    }

    private void Update()
    {
        if (IsBroken && debris.activeSelf && Time.time >= hideAt) debris.SetActive(false);
    }

    private void FixedUpdate()
    {
        if (!lightweight || !IsBroken || !debris.activeSelf) return;
        foreach (var part in fragments)
        {
            if (part.IsSleeping() || part.linearVelocity.y > 0f) continue;
            int count = Physics.RaycastNonAlloc(part.position + Vector3.up * .55f, Vector3.down,
                GroundHits, .70f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float height = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (hit.normal.y > .55f && hit.collider.TryGetComponent<SprintRoadSurface>(out _))
                    height = Mathf.Max(height, hit.point.y);
            }
            if (height < part.position.y - .105f) continue;
            var position = part.position;
            position.y = height + .105f;
            part.position = position;
            var velocity = part.linearVelocity;
            part.linearVelocity = new Vector3(velocity.x * .69f, -velocity.y * .24f, velocity.z * .69f);
            part.angularVelocity *= .58f;
            if (part.linearVelocity.sqrMagnitude < .07f && part.angularVelocity.sqrMagnitude < .3f)
                part.Sleep();
        }
    }
}
