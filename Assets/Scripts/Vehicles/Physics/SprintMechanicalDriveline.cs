using UnityEngine;

internal sealed class SprintMechanicalDriveline
{
    private const float IdleRpm = 915f;
    private const float ToRpm = 60f / (2f * Mathf.PI);
    private readonly SprintCarDefinition car;
    private bool reverseSelected;
    private float shiftTime;

    internal int Gear { get; private set; }
    internal float EngineRpm { get; private set; }
    internal float Torque { get; private set; }

    internal SprintMechanicalDriveline(SprintCarDefinition car)
    {
        this.car = car;
        Reset();
    }

    internal float Step(float dt, float throttle, bool reverse, bool disconnected, bool lineLock,
        float axleSpeed, float roadAxleSpeed, float integrity)
    {
        if (car.electricDrive)
        {
            EngineRpm = Mathf.Abs(axleSpeed) * car.finalDrive * ToRpm;
            float available = 1f - Mathf.InverseLerp(car.redlineRpm * .90f, car.redlineRpm, EngineRpm);
            Torque = disconnected ? 0f : car.EngineTorque(EngineRpm) * throttle * available * integrity;
            return Torque * car.finalDrive * car.transmissionEfficiency * (reverse ? -1f : 1f);
        }

        shiftTime = Mathf.Max(0f, shiftTime - dt);
        if (reverse != reverseSelected)
        {
            reverseSelected = reverse;
            Gear = 1;
            shiftTime = .15f;
        }

        float direction = reverse ? -1f : 1f;
        float ratio = car.finalDrive * (reverse ? car.reverseRatio : car.gearRatios[Gear - 1]);
        float axleRpm = Mathf.Max(0f, axleSpeed * direction) * ToRpm;
        float roadRpm = Mathf.Max(0f, roadAxleSpeed * direction) * ToRpm;
        float shaftRpm = axleRpm * ratio;
        if (!reverse && !lineLock && !disconnected && shiftTime == 0f)
        {
            float upshiftRpm = Mathf.Clamp(car.ratedPowerRpm * 1.10f, car.redlineRpm * .82f, car.redlineRpm * .93f);
            // Wheelspin alone cannot trigger an upshift.
            if (throttle > .32f && shaftRpm > upshiftRpm && roadRpm * ratio > upshiftRpm * .80f &&
                Gear < car.gearRatios.Length)
            {
                Gear++;
                shiftTime = .17f;
            }
            else if (Gear > 1 && shaftRpm < 2800f &&
                Mathf.Max(axleRpm, roadRpm) * car.finalDrive * car.gearRatios[Gear - 2] < upshiftRpm * .90f)
            {
                Gear--;
                shiftTime = .13f;
            }
            ratio = car.finalDrive * car.gearRatios[Gear - 1];
            shaftRpm = axleRpm * ratio;
        }

        // Approximate clutch slip at launch from pedal input and shaft speed.
        float launchRpm = Mathf.Lerp(IdleRpm, Mathf.Max(IdleRpm, car.torqueStartRpm), throttle);
        float targetRpm = disconnected ? Mathf.Lerp(IdleRpm, car.redlineRpm, throttle) : Mathf.Max(launchRpm, shaftRpm);
        EngineRpm = Mathf.Lerp(EngineRpm, Mathf.Min(targetRpm, car.redlineRpm), 1f - Mathf.Exp(-16f * dt));

        float limiter = 1f - Mathf.InverseLerp(car.redlineRpm * .963f, car.redlineRpm, Mathf.Max(EngineRpm, shaftRpm));
        Torque = car.EngineTorque(EngineRpm) * throttle * limiter * integrity;
        if (disconnected || shiftTime > 0f) return 0f;

        float overrun = Mathf.InverseLerp(IdleRpm, IdleRpm * 1.5f, shaftRpm);
        float engineBrake = car.EngineTorque(EngineRpm) * .10f * (1f - throttle) * overrun;
        return (Torque - engineBrake * integrity) * ratio * car.transmissionEfficiency * direction;
    }

    internal void Reset()
    {
        Gear = 1;
        EngineRpm = car.electricDrive ? 0f : IdleRpm;
        Torque = shiftTime = 0f;
        reverseSelected = false;
    }
}
