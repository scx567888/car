using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(SprintVehicle))]
[DisallowMultipleComponent]
[DefaultExecutionOrder(150)]
public sealed class SprintVehicleAudio : MonoBehaviour
{
    // Preserve scene wiring as a fallback for older builds without the new sound bank.
    [SerializeField] private AudioSource exhaust, intake, tires, impacts;
    [SerializeField] private AudioClip wallHit;
    [SerializeField, Range(0, 1)] private float engineGain = .65f;

    private struct Loop
    {
        internal AudioSource Source;
        internal AudioLowPassFilter Filter;

        internal void Mix(float gain, float pitch, float cutoff, float response)
        {
            if (!Source || !Source.clip) return;
            Source.volume = Mathf.Lerp(Source.volume, Mathf.Clamp01(gain), response);
            Source.pitch = Mathf.Lerp(Source.pitch, pitch, response);
            if (Filter) Filter.cutoffFrequency = cutoff;
        }
    }

    private SprintVehicle vehicle;
    private SprintVehicleSoundBank bank;
    private bool player, electric, cockpit, hornHeld, previousHorn, lastSignal, startedEngine;
    private int lastGear, variant, nextVoice;
    private float cabin, nextImpact, nextGlass, scrapeUntil, scrapeLevel, load, impactEnvelope;
    private readonly Loop[] engine = new Loop[8];
    private readonly AudioSource[] voices = new AudioSource[5];
    private readonly AudioLowPassFilter[] impactFilters = new AudioLowPassFilter[5];
    private readonly Vector3[] voicePositions = new Vector3[5];
    private Loop road, dirt, skid, brake, wind, turbo, motor, horn, scrape;
    private AudioSource dash;
    private Vector3 scrapePosition;

    private void Awake()
    {
        vehicle = GetComponent<SprintVehicle>();
        player = vehicle.HasPlayerDriver;
        electric = vehicle.Tuning && vehicle.Tuning.electricDrive;
        bank = SprintVehicleSoundBank.Shared;
        if (exhaust) exhaust.Stop();
        if (intake) intake.Stop();
        if (tires) tires.Stop();
        if (impacts) impacts.Stop();
        if (!electric)
        {
            for (int i = 0; i < 4; i++)
            {
                engine[i] = NewLoop("Exhaust load " + i, bank.Power[i], new Vector3(0, .44f, -1.84f), 100f, player);
                engine[i + 4] = NewLoop("Engine coast " + i, bank.Coast[i], new Vector3(0, .68f, .85f), 90f, player);
            }
            turbo = NewLoop("Turbo", bank.Turbo, new Vector3(0, .65f, 1.02f), 37f, player);
        }
        else motor = NewLoop("Electric motor", bank.Electric, new Vector3(0, .44f, -.80f), 70f, player);
        road = NewLoop("Road tread", bank.Road, Vector3.up * .21f, 70f, player);
        dirt = NewLoop("Gravel tread", bank.Dirt, Vector3.up * .22f, 53f, player);
        skid = NewLoop("Tire slip", bank.Skid, Vector3.up * .22f, 65f, player);
        brake = NewLoop("Brake pad vibration", bank.Brakes, new Vector3(0, .3f, 1.13f), 32f, player);
        scrape = NewLoop("Contact scrape", bank.Scrape, Vector3.zero, 67f, player);
        if (player)
        {
            wind = NewLoop("Air around cabin", bank.Wind, Vector3.up, 28f, true);
            wind.Source.spatialBlend = 0f;
            horn = NewLoop("Horn", bank.HornLoop, new Vector3(0, .59f, 1.90f), 130f, true, true);
            dash = MakeSource("Dashboard", Vector3.up, 1f, false, 30);
        }
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = MakeSource("Vehicle one shot " + i, Vector3.zero, 100f, true, player ? 49 : 132);
            impactFilters[i] = voices[i].gameObject.AddComponent<AudioLowPassFilter>();
        }
    }

    private void OnEnable()
    {
        foreach (var layer in engine) StartLoop(layer);
        StartLoop(road); StartLoop(dirt); StartLoop(skid); StartLoop(brake);
        StartLoop(wind); StartLoop(turbo); StartLoop(motor); StartLoop(horn); StartLoop(scrape);
    }

    private void OnDisable()
    {
        foreach (var layer in engine) StopLoop(layer);
        StopLoop(road); StopLoop(dirt); StopLoop(skid); StopLoop(brake);
        StopLoop(wind); StopLoop(turbo); StopLoop(motor); StopLoop(horn); StopLoop(scrape);
        if (dash) dash.Stop();
        foreach (var voice in voices) if (voice) voice.Stop();
        hornHeld = previousHorn = lastSignal = false;
    }

    private static void StartLoop(Loop layer)
    {
        if (!layer.Source || !layer.Source.clip) return;
        layer.Source.volume = 0f;
        layer.Source.Play();
    }

    private static void StopLoop(Loop layer)
    {
        if (layer.Source) layer.Source.Stop();
    }

    private AudioSource MakeSource(string label, Vector3 offset, float range, bool spatial, int priority)
    {
        var emitter = new GameObject(label, typeof(AudioSource));
        emitter.transform.SetParent(transform, false);
        emitter.transform.localPosition = offset;
        var source = emitter.GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatial ? 1f : 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 3f;
        source.maxDistance = range;
        source.priority = priority;
        return source;
    }

    private Loop NewLoop(string label, AudioClip clip, Vector3 offset, float range, bool filter, bool prominent = false)
    {
        var source = MakeSource(label, offset, range, true, prominent ? 35 : player ? 80 : 165);
        source.clip = clip;
        source.loop = true;
        source.dopplerLevel = player ? .05f : .20f;
        return new Loop { Source = source, Filter = filter ? source.gameObject.AddComponent<AudioLowPassFilter>() : null };
    }

    internal void SetCockpit(bool inside) => cockpit = inside;
    internal void ReadHorn(Keyboard keys) => hornHeld = player && keys != null && keys.bKey.isPressed;

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float response = 1f - Mathf.Exp(-14f * dt);
        cabin = Mathf.Lerp(cabin, cockpit ? 1f : 0f, 1f - Mathf.Exp(-9f * dt));
        load = Mathf.Lerp(load, vehicle.EngineLoad, response);
        impactEnvelope = Mathf.MoveTowards(impactEnvelope, 0f, dt * 4.2f);
        float speed = vehicle.Speed;
        float rpm = Mathf.Max(700f, vehicle.EngineRpm);
        float bodyFilter = Mathf.Lerp(18000f, 2850f, cabin);
        if (!electric)
        {
            MixEngine(rpm, response, bodyFilter);
            float boost = load * Mathf.InverseLerp(2100f, 5900f, rpm);
            turbo.Mix(boost * Mathf.Lerp(.10f, .14f, cabin), Mathf.Lerp(.62f, 1.47f, boost), bodyFilter, response);
        }
        else
        {
            motor.Mix(Mathf.Lerp(.08f, .27f, load) * Mathf.InverseLerp(.1f, 15f, speed),
                Mathf.Lerp(.55f, 2.05f, Mathf.InverseLerp(0f, 70f, speed)), bodyFilter, response);
        }

        float ground = vehicle.Grounded ? 1f : 0f;
        float rough = vehicle.RoughRoadAudio;
        float rolling = ground * Mathf.InverseLerp(.7f, 42f, speed);
        float slip = ground * Mathf.InverseLerp(.15f, .62f, vehicle.TireSlip) * Mathf.InverseLerp(3f, 12f, speed);
        road.Mix(rolling * (1f - rough) * .24f, Mathf.Lerp(.63f, 1.53f, rolling), bodyFilter, response);
        dirt.Mix(rolling * rough * .38f, Mathf.Lerp(.72f, 1.36f, rolling), bodyFilter, response);
        skid.Mix(slip * (1f - rough * .74f) * .48f, Mathf.Lerp(.86f, 1.16f, slip), bodyFilter, response);
        float brakePressure = vehicle.BrakeLoad;
        float slowSqueal = Mathf.InverseLerp(.9f, 3.3f, speed) * (1f - Mathf.InverseLerp(7f, 21f, speed));
        float pads = ground * Mathf.InverseLerp(.10f, .65f, brakePressure) * (slowSqueal * .17f + slip * .16f);
        brake.Mix(pads * (1f - rough * .64f), Mathf.Lerp(.84f, 1.1f, brakePressure), bodyFilter, response);
        wind.Mix(Mathf.Pow(Mathf.InverseLerp(7f, 79f, speed), 1.4f) * Mathf.Lerp(.27f, .18f, cabin),
            Mathf.Lerp(.75f, 1.28f, Mathf.InverseLerp(7f, 80f, speed)), Mathf.Lerp(9400f, 2800f, cabin), response);
        if (Time.time < scrapeUntil) scrape.Source.transform.position = scrapePosition;
        scrape.Mix(Time.time < scrapeUntil ? scrapeLevel : 0f, 1f, bodyFilter, response);
        for (int i = 0; i < voices.Length; i++)
            if (voices[i].isPlaying) voices[i].transform.position = voicePositions[i];
        if (player) UpdateDriverDetails(response, bodyFilter);
    }

    private void MixEngine(float rpm, float response, float cutoff)
    {
        var anchors = SprintVehicleSoundBank.EngineRpm;
        int low = 0;
        while (low < anchors.Length - 2 && rpm > anchors[low + 1]) low++;
        float blend = Mathf.InverseLerp(anchors[low], anchors[low + 1], rpm);
        float throttle = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(load));
        float gain = engineGain * (1f - impactEnvelope * .29f);
        float power = Mathf.Sqrt(throttle) * Mathf.Lerp(.67f, .43f, cabin) * gain;
        float coast = Mathf.Sqrt(1f - throttle) * Mathf.Lerp(.39f, .45f, cabin) * gain;
        for (int i = 0; i < 4; i++)
        {
            float weight = i == low ? Mathf.Sqrt(1f - blend) : i == low + 1 ? Mathf.Sqrt(blend) : 0f;
            float ratio = Mathf.Clamp(rpm / anchors[i], .52f, 2.1f);
            engine[i].Mix(weight * power, ratio, cutoff, response);
            engine[i + 4].Mix(weight * coast, ratio, Mathf.Lerp(cutoff, 4900f, cabin), response);
        }
        if (!engine[0].Source.clip)
        {
            if (exhaust && exhaust.clip && !exhaust.isPlaying) { exhaust.volume = 0f; exhaust.Play(); }
            var previous = new Loop { Source = exhaust };
            previous.Mix(engineGain * .25f, Mathf.Clamp(rpm / 3000f, .3f, 2.5f), cutoff, response);
        }
    }

    private void UpdateDriverDetails(float response, float cutoff)
    {
        var lights = vehicle.Lights;
        bool signal = lights && (lights.LeftFlashing || lights.RightFlashing);
        if (signal != lastSignal)
            PlayDash(signal ? bank.TickOn : bank.TickOff, Mathf.Lerp(.31f, .52f, cabin));
        lastSignal = signal;

        int gear = vehicle.ReverseEngaged ? -1 : vehicle.Gear;
        if (lastGear != 0 && lastGear != gear) PlayDash(bank.Gear, Mathf.Lerp(.22f, .42f, cabin));
        lastGear = gear;
        if (!startedEngine)
        {
            startedEngine = true;
            if (!electric) PlayAt(bank.MotorStart, transform.position, .30f, 1f, cutoff);
        }

        if (hornHeld && !previousHorn)
            PlayAt(bank.HornStart, horn.Source.transform.position, Mathf.Lerp(.69f, .46f, cabin), 1f,
                Mathf.Lerp(17000f, 3500f, cabin));
        horn.Mix(hornHeld ? Mathf.Lerp(.67f, .40f, cabin) : 0f, 1f, Mathf.Lerp(17000f, 3500f, cabin),
            hornHeld ? response * .74f : Mathf.Min(1f, response * 1.8f));
        previousHorn = hornHeld;
    }

    private void PlayDash(AudioClip clip, float gain)
    {
        if (clip) dash.PlayOneShot(clip, gain);
    }

    private void PlayAt(AudioClip clip, Vector3 point, float gain, float pitch, float cutoff)
    {
        if (!clip || !isActiveAndEnabled) return;
        int index = nextVoice;
        nextVoice = (nextVoice + 1) % voices.Length;
        var voice = voices[index];
        voice.Stop();
        voice.clip = clip;
        voice.transform.position = voicePositions[index] = point;
        voice.volume = Mathf.Clamp01(gain);
        voice.pitch = pitch;
        impactFilters[index].cutoffFrequency = cutoff;
        voice.Play();
    }

    private AudioClip Pick(AudioClip[] variants)
    {
        var clip = variants[(variant++ & int.MaxValue) % variants.Length];
        return clip ? clip : wallHit;
    }

    private void OnCollisionEnter(Collision collision) => RecordImpact(collision);
    private void OnCollisionStay(Collision collision) => RecordScrape(collision);

    internal void RecordImpact(Collision collision)
    {
        if (Time.time < nextImpact || collision.contactCount == 0 || collision.collider.GetComponentInParent<SprintBreakable>()) return;
        float speed = 0f;
        ContactPoint contact = default;
        for (int i = 0; i < collision.contactCount; i++)
        {
            var candidate = collision.GetContact(i);
            float approach = Mathf.Abs(Vector3.Dot(candidate.normal, collision.relativeVelocity));
            if (approach <= speed) continue;
            speed = approach;
            contact = candidate;
        }
        float delta = collision.impulse.magnitude / Mathf.Max(1f, vehicle.Body.mass + vehicle.MechanicalSeparatedMass);
        bool vertical = Mathf.Abs(contact.normal.y) > .62f;
        if (speed < (vertical ? 3.65f : 1.7f) || delta < (vertical ? .63f : .22f)) return;
        var other = collision.rigidbody ? collision.rigidbody.GetComponent<SprintVehicleAudio>() : null;
        if (other && other != this && (other.player && !player || other.player == player && GetEntityId().CompareTo(other.GetEntityId()) > 0))
            return;
        float severity = Mathf.InverseLerp(.25f, 9f, delta) * .64f + Mathf.InverseLerp(2f, 32f, speed) * .36f;
        bool metal = collision.rigidbody || (collision.collider.sharedMaterial &&
            collision.collider.sharedMaterial.name.Contains("metal", System.StringComparison.OrdinalIgnoreCase));
        var samples = vertical ? bank.Landing : metal ? bank.Metal : bank.Concrete;
        nextImpact = Time.time + Mathf.Lerp(.074f, .18f, severity);
        impactEnvelope = Mathf.Max(impactEnvelope, severity);
        PlayAt(Pick(samples), contact.point, Mathf.Lerp(.24f, .95f, Mathf.Sqrt(severity)),
            Mathf.Lerp(1.09f, .89f, severity) + Random.Range(-.043f, .043f), Mathf.Lerp(17600f, 4900f, cabin));
    }

    internal void RecordScrape(Collision collision)
    {
        if (!isActiveAndEnabled || collision.contactCount == 0 || collision.impulse.magnitude < vehicle.Body.mass * .052f ||
            collision.collider.GetComponentInParent<SprintBreakable>()) return;
        var contact = collision.GetContact(0);
        if (Mathf.Abs(contact.normal.y) > .68f && Vector3.Dot(transform.up, Vector3.up) > .48f) return;
        float speed = Vector3.ProjectOnPlane(collision.relativeVelocity, contact.normal).magnitude;
        if (speed < 3.8f) return;
        scrapeUntil = Time.time + .11f;
        scrapePosition = contact.point;
        scrapeLevel = Mathf.Lerp(.12f, .63f, Mathf.InverseLerp(3.8f, 27f, speed));
    }

    internal void PlayGlass(Vector3 point, float speed)
    {
        if (Time.time < nextGlass) return;
        nextGlass = Time.time + .12f;
        PlayAt(bank.Glass, point, Mathf.Lerp(.28f, .66f, Mathf.InverseLerp(.4f, 5f, speed)), Random.Range(.93f, 1.08f),
            Mathf.Lerp(17900f, 6300f, cabin));
    }
}
