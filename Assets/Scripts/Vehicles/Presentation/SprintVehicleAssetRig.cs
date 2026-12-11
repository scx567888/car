using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintVehicleAssetRig : MonoBehaviour
{
    [Serializable]
    public struct Hinge
    {
        public string partId, operation;
        public Transform target;
        public Vector3 axis, pivot;
        public float min, max, openSeconds, closeSeconds;
        public bool linear, reverseClose;
        public AnimationClip openClip, closeClip;
    }

    [Serializable]
    public struct Wheel
    {
        public Transform spinning, carrier, rotor;
        public Vector3 axle;
    }

    [Serializable]
    public struct Emitter
    {
        public string channel;
        public Renderer renderer;
        public int slot, priority;
        public Color output;
    }

    [Serializable]
    public struct Projector
    {
        public string channel;
        public Light light;
    }

    [SerializeField] private Hinge[] hinges = Array.Empty<Hinge>();
    [SerializeField] private Wheel[] wheels = Array.Empty<Wheel>();
    [SerializeField] private Emitter[] emitters = Array.Empty<Emitter>();
    [SerializeField] private Projector[] projectors = Array.Empty<Projector>();
    private HingeState[] hingeStates;
    private WheelState[] wheelStates;
    private LampSurface[] surfaces;
    private (SprintVehicleLighting.BeamMode Beam, bool Brake, bool Reverse, bool Left, bool Right, bool Daytime, bool RearFog)? lastLamps;

    private struct HingeState
    {
        public Vector3 position;
        public Quaternion rotation;
        public float fraction, requested;
        public bool useCloseClip;
    }

    private struct WheelState
    {
        public Vector3 center, carrierOffset;
        public Quaternion spinRest, carrierRest, rotorRest;
    }

    private sealed class LampSurface
    {
        public Renderer Renderer;
        public int Slot, Property;
        public Vector4 Baseline;
        public MaterialPropertyBlock Block = new();
    }

    public void Bind(Hinge[] importedHinges, Wheel[] importedWheels, Emitter[] importedEmitters,
        Projector[] importedProjectors = null)
    {
        hinges = importedHinges;
        wheels = importedWheels;
        emitters = importedEmitters;
        projectors = importedProjectors ?? Array.Empty<Projector>();
    }

    private void Awake()
    {
        hingeStates = new HingeState[hinges.Length];
        for (int i = 0; i < hinges.Length; i++)
        {
            var target = hinges[i].target;
            hingeStates[i] = new HingeState { position = target.localPosition, rotation = target.localRotation };
        }

        wheelStates = new WheelState[wheels.Length];
        for (int i = 0; i < wheels.Length; i++)
        {
            var wheel = wheels[i];
            if (!wheel.spinning) continue;
            wheelStates[i] = new WheelState
            {
                center = transform.InverseTransformPoint(wheel.spinning.position),
                spinRest = Quaternion.Inverse(transform.rotation) * wheel.spinning.rotation,
                carrierOffset = wheel.carrier
                    ? transform.InverseTransformPoint(wheel.carrier.position) - transform.InverseTransformPoint(wheel.spinning.position)
                    : Vector3.zero,
                carrierRest = wheel.carrier ? Quaternion.Inverse(transform.rotation) * wheel.carrier.rotation : Quaternion.identity,
                rotorRest = wheel.rotor ? wheel.rotor.localRotation : Quaternion.identity
            };
        }

        var unique = new System.Collections.Generic.Dictionary<(Renderer, int), LampSurface>();
        foreach (var emitter in emitters)
        {
            var key = (emitter.renderer, emitter.slot);
            if (unique.ContainsKey(key)) continue;
            var material = emitter.renderer.sharedMaterials[emitter.slot];
            // Shader property IDs are process-local. Resolve them on each run, including for older prefabs.
            if (TryGetEmissionProperty(material, out int property)) unique.Add(key, new LampSurface
            {
                Renderer = emitter.renderer, Slot = emitter.slot, Property = property,
                Baseline = material.GetVector(property)
            });
        }
        surfaces = new LampSurface[unique.Count];
        unique.Values.CopyTo(surfaces, 0);
    }

    public static bool TryGetEmissionProperty(Material material, out int property)
    {
        property = Shader.PropertyToID("emissiveFactor");
        if (material.HasProperty(property)) return true;
        property = Shader.PropertyToID("_EmissionColor");
        return material.HasProperty(property);
    }

    private int FindHinge(string partId, string operation) =>
        Array.FindIndex(hinges, hinge => hinge.partId == partId && hinge.operation == operation);
    public bool HasHinge(string partId) => HasMotion(partId,"Open");
    public bool HasMotion(string partId, string operation) => FindHinge(partId,operation) >= 0;
    public bool HasWheel(int corner) => corner >= 0 && corner < wheels.Length && wheels[corner].spinning;
    public bool HasLamp(string channel) => Array.Exists(emitters, lamp => lamp.channel == channel) ||
        Array.Exists(projectors, lamp => lamp.channel == channel);

    public bool IsOpen(string partId)
    {
        return MotionIsActive(partId,"Open");
    }

    public void Toggle(string partId)
    {
        ToggleMotion(partId,"Open");
    }

    public bool MotionIsActive(string partId, string operation)
    {
        int index = FindHinge(partId,operation);
        return index >= 0 && hingeStates[index].requested != 0f;
    }

    public void ToggleMotion(string partId, string operation)
    {
        int index = FindHinge(partId,operation);
        if (index < 0) return;
        ref var state = ref hingeStates[index];
        state.requested = state.requested == 0f ? (hinges[index].max > 0 ? 1f : -1f) : 0f;
    }

    public void SetMotion(string partId, string operation, float position)
    {
        int index = FindHinge(partId,operation);
        if (index < 0) return;
        var motion = hinges[index];
        hingeStates[index].requested = Mathf.Clamp(position,motion.min < 0 ? -1f : 0f,motion.max > 0 ? 1f : 0f);
    }

    public void Actuate(string partId,string operation,float amount)
    {
        int index=FindHinge(partId,operation);
        if(index<0) return;
        hingeStates[index].requested=Mathf.Clamp01(amount)*(hinges[index].max>0?1f:-1f);
    }

    public bool TryGetAngle(string partId, string operation, out float angle, out float min, out float max)
    {
        angle = min = max = 0f;
        int index = FindHinge(partId, operation);
        if (index < 0) return false;
        var hinge = hinges[index];
        if (hinge.linear || hinge.openClip) return false;
        min = hinge.min;
        max = hinge.max;
        float requested = hingeStates[index].requested;
        angle = Mathf.SmoothStep(0f, 1f, Mathf.Abs(requested)) * (requested < 0f ? min : max);
        return true;
    }

    public void SetAngle(string partId, string operation, float angle)
    {
        if (!TryGetAngle(partId, operation, out _, out float min, out float max)) return;
        angle = Mathf.Clamp(angle, min, max);
        float travel = angle < 0f ? min : max;
        float t = angle == 0f ? 0f : angle / travel;
        // Invert the smoothstep used by StepHinges so the slider reads the actual angle.
        float fraction = .5f - Mathf.Sin(Mathf.Asin(1f - 2f * t) / 3f);
        SetMotion(partId, operation, angle < 0f ? -fraction : fraction);
    }

    public void ResetMotions()
    {
        for(int i=0;i<hingeStates.Length;i++)hingeStates[i].requested=0f;
        StepHinges(float.MaxValue);
    }

    public void StepHinges(float deltaSeconds)
    {
        for (int i = 0; i < hinges.Length; i++)
        {
            ref var state = ref hingeStates[i];
            var hinge = hinges[i];
            if (!hinge.target.IsChildOf(transform)) continue;
            if (state.fraction == state.requested) continue;
            bool opening = Mathf.Abs(state.requested) > Mathf.Abs(state.fraction);
            float seconds = opening ? hinge.openSeconds : hinge.closeSeconds;
            if (state.fraction == 0f && opening) state.useCloseClip = false;
            if (state.fraction == 1f && !opening) state.useCloseClip = !hinge.reverseClose;
            state.fraction = Mathf.MoveTowards(state.fraction, state.requested, deltaSeconds / seconds);
            if (hinge.openClip)
            {
                var clip = state.useCloseClip ? hinge.closeClip : hinge.openClip;
                float time = state.useCloseClip ? 1f - state.fraction : state.fraction;
                clip.SampleAnimation(gameObject,time * clip.length);
                continue;
            }
            float amount = Mathf.SmoothStep(0f,1f,Mathf.Abs(state.fraction)) * (state.fraction < 0f ? hinge.min : hinge.max);
            if (hinge.linear)
            {
                hinge.target.localPosition = state.position + state.rotation * hinge.axis * amount;
                continue;
            }
            var angle = Quaternion.AngleAxis(amount, hinge.axis);
            hinge.target.SetLocalPositionAndRotation(state.position + state.rotation * (hinge.pivot - angle * hinge.pivot),
                state.rotation * angle);
        }
    }

    public void PoseWheel(int index, float steer, float roll, float jounce)
    {
        if (index < 0 || index >= wheels.Length || !wheels[index].spinning) return;
        var wheel = wheels[index];
        var rest = wheelStates[index];
        var steerRotation = Quaternion.AngleAxis(steer, Vector3.up);
        var axle = Quaternion.AngleAxis(roll, wheel.axle);
        var center = rest.center + Vector3.up * jounce;
        wheel.spinning.SetPositionAndRotation(transform.TransformPoint(center),
            transform.rotation * steerRotation * axle * rest.spinRest);
        ApplyCarrier(index, center, steerRotation, roll);
    }

    public void FollowWheelCollider(int index, Vector3 worldCenter, Quaternion nonRollingRotation, float roll)
    {
        if (index < 0 || index >= wheels.Length || !wheels[index].spinning) return;
        ApplyCarrier(index, transform.InverseTransformPoint(worldCenter),
            Quaternion.Inverse(transform.rotation) * nonRollingRotation, roll);
    }

    private void ApplyCarrier(int index, Vector3 center, Quaternion steer, float roll)
    {
        var wheel = wheels[index];
        if (!wheel.carrier) return;
        var rest = wheelStates[index];
        wheel.carrier.SetPositionAndRotation(transform.TransformPoint(center + steer * rest.carrierOffset),
            transform.rotation * steer * rest.carrierRest);
        if (wheel.rotor)
            wheel.rotor.localRotation = Quaternion.AngleAxis(roll, Quaternion.Inverse(rest.carrierRest) * wheel.axle) * rest.rotorRest;
    }

    public void SetLamps(SprintVehicleLighting.BeamMode beam, bool brake, bool reverse, bool left, bool right, bool daytime = false, bool rearFog = false)
    {
        var state = (beam,brake,reverse,left,right,daytime,rearFog);
        if (lastLamps == state) return;
        lastLamps = state;
        foreach (var projector in projectors)
        {
            if (!projector.light) continue;
            projector.light.enabled = projector.channel is "LowBeam_L" or "LowBeam_R"
                ? beam == SprintVehicleLighting.BeamMode.Low
                : Active(projector.channel, beam, brake, reverse, left, right, daytime, rearFog);
        }
        foreach (var surface in surfaces)
        {
            if (!surface.Renderer) continue;
            int priority = int.MinValue;
            var color = surface.Baseline;
            foreach (var emitter in emitters)
            {
                if (emitter.renderer != surface.Renderer || emitter.slot != surface.Slot ||
                    emitter.priority < priority || !Active(emitter.channel, beam, brake, reverse, left, right, daytime, rearFog)) continue;
                color = emitter.output;
                priority = emitter.priority;
            }
            surface.Renderer.GetPropertyBlock(surface.Block, surface.Slot);
            // The vehicle data already supplies scene-linear emission.
            surface.Block.SetVector(surface.Property, color);
            surface.Renderer.SetPropertyBlock(surface.Block, surface.Slot);
        }
    }

    private static bool Active(string channel, SprintVehicleLighting.BeamMode beam, bool brake, bool reverse, bool left, bool right, bool daytime, bool rearFog)
    {
        return channel switch
        {
            "LowBeam_L" or "LowBeam_R" or "FrontPosition_L" or "FrontPosition_R" or
            "RearPosition_L" or "RearPosition_R" or "TailCenterPosition" or
            "PlateIllumination_L" or "PlateIllumination_R" or "PlateCenter" => beam != SprintVehicleLighting.BeamMode.Off,
            "HighBeam_L" or "HighBeam_R" => beam == SprintVehicleLighting.BeamMode.High,
            "DaytimeRunning_L" or "DaytimeRunning_R" => daytime,
            "HighMountStop" or "Stop_L" or "Stop_R" or "TailCenterStop" => brake,
            "Reverse_L" or "Reverse_R" or "ReverseCenter" => reverse,
            "RearFog_L" or "RearFog_R" or "RearFogCenter" => rearFog,
            "FrontIndicator_L" or "SideIndicator_L" or "RearIndicator_L" => left,
            "FrontIndicator_R" or "SideIndicator_R" or "RearIndicator_R" => right,
            _ => false
        };
    }
}

