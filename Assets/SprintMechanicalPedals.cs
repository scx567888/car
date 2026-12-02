using UnityEngine;

internal sealed class SprintMechanicalPedals
{
    private struct Pedal
    {
        internal float Travel, Speed;

        internal void Step(float requestedTravel, float dt, float stiffness, float damping)
        {
            float force = stiffness * (requestedTravel - Travel) - damping * Speed;
            Speed += force * dt / (1f + dt * (damping + dt * stiffness));
            float next = Travel + Speed * dt;
            Travel = Mathf.Clamp01(next);
            if (Travel != next) Speed = 0f;
        }
    }

    private Pedal accelerator, brake;
    internal float AcceleratorTravel => accelerator.Travel;
    internal float BrakeTravel => brake.Travel;
    internal float Throttle { get; private set; }
    internal float Pressure { get; private set; }
    internal const float MaximumPressure = 9_000_000f;

    internal void Step(float acceleratorCommand, bool pressBrake, float dt)
    {
        accelerator.Step(acceleratorCommand, dt, 680f, 48f);
        brake.Step(pressBrake ? 1f : 0f, dt, 1800f, 61f);
        float opening = Mathf.InverseLerp(.025f, .94f, accelerator.Travel);
        Throttle = Mathf.Lerp(Throttle, opening, 1f - Mathf.Exp(-38f * dt));
        float pressure = Mathf.InverseLerp(.065f, .94f, brake.Travel);
        Pressure = Mathf.Lerp(Pressure, pressure, 1f - Mathf.Exp(-44f * dt));
    }

    internal void Reset()
    {
        accelerator = brake = default;
        Throttle = Pressure = 0f;
    }
}
