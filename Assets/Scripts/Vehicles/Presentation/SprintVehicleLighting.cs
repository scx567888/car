using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class SprintVehicleLighting : MonoBehaviour
{
    public enum BeamMode { Off, Low, High }
    private enum TurnMode { Off, Left, Right, Hazard }

    private struct BeamProfile
    {
        public Quaternion Aim;
        public float Range, Angle, InnerAngle, Intensity;
    }

    private static readonly int LampOutput = Shader.PropertyToID("_LampOutput");
    [SerializeField] private Renderer[] brakeOptics;
    [SerializeField] private Renderer[] reverseOptics;
    [SerializeField] private Renderer[] headOptics;
    [SerializeField] private Renderer[] leftOptics, rightOptics;
    [SerializeField] private Light[] headBeams, brakeSpill, leftSpill, rightSpill;
    [SerializeField] private Renderer[] projectors, tailGuides;
    [SerializeField] private Texture2D dippedPattern, mainPattern;
    private MaterialPropertyBlock properties;
    private float lastBrake = -1f;
    private bool lastReverse;
    private bool leftState, rightState;
    private BeamProfile[] beamProfiles;
    private bool[] brokenBeams;
    private TurnMode turnMode;
    private float turnSince;
    private bool illuminateSurroundings;
    private SprintVehicleAssetRig assetRig;
    private bool assetBrakeOn;
    private bool assetRearFogOn;
    public BeamMode Headlamps { get; private set; }
    public bool LeftFlashing => leftState;
    public bool RightFlashing => rightState;

    private void Awake()
    {
        assetRig = GetComponent<SprintVehicleAssetRig>();
        properties = new MaterialPropertyBlock();
        beamProfiles = new BeamProfile[headBeams?.Length ?? 0];
        brokenBeams = new bool[beamProfiles.Length];
        for (int i = 0; i < beamProfiles.Length; i++)
        {
            var lamp = headBeams[i];
            if (!lamp) continue;
            if (projectors != null && i < projectors.Length && projectors[i])
                lamp.transform.position = projectors[i].bounds.center;
            beamProfiles[i] = new BeamProfile { Aim = lamp.transform.localRotation, Range = lamp.range,
                Angle = lamp.spotAngle, InnerAngle = lamp.innerSpotAngle, Intensity = lamp.intensity };
        }
        SetOutput(headOptics,.14f);
        SetOutput(leftOptics,0);
        SetOutput(rightOptics,0);
    }

    public void ConfigureIllumination(bool player, bool headlamps)
    {
        illuminateSurroundings = player;
        lastBrake = -1f;
        SetBeamMode(headlamps ? BeamMode.Low : BeamMode.Off);
    }

    public void SetHeadlights(bool enabled) => SetBeamMode(enabled ? BeamMode.Low : BeamMode.Off);

    public void SetBeamMode(BeamMode mode)
    {
        if (mode == Headlamps) return;
        Headlamps = mode;
        if (mode == BeamMode.Off) assetRearFogOn = false;
        lastBrake = -1f;
        RefreshBeams();
    }

    private void RefreshBeams()
    {
        bool high = Headlamps == BeamMode.High;
        bool on = Headlamps != BeamMode.Off;
        float output = projectors != null && projectors.Length > 0 ? (on ? 1.65f : .06f) : high ? 5.5f : on ? 4.4f : .14f;
        if (projectors != null)
            for (int i=0;i<projectors.Length;i++)
                SetOutput(projectors[i],on && (i>=brokenBeams.Length || !brokenBeams[i]) ? (high ? 7f : 4.8f) : 0f);
        SetOutput(tailGuides,on ? 1.15f : 0f);
        if (headOptics != null)
            for (int i = 0; i < headOptics.Length; i++)
                SetOutput(headOptics[i],i < brokenBeams.Length && brokenBeams[i] ? 0f : output);

        for (int i = 0; i < beamProfiles.Length; i++)
        {
            var lamp = headBeams[i];
            if (!lamp) continue;
            var profile = beamProfiles[i];
            lamp.transform.localRotation = high ? profile.Aim * Quaternion.Euler(-3.8f,0,0) : profile.Aim;
            if (dippedPattern && mainPattern) lamp.cookie = high ? mainPattern : dippedPattern;
            lamp.range = profile.Range * (high ? 2.25f : 1f);
            lamp.spotAngle = profile.Angle * (high ? .62f : 1f);
            lamp.innerSpotAngle = profile.InnerAngle * (high ? .67f : 1f);
            lamp.intensity = profile.Intensity * (high ? 1.8f : 1f);
            lamp.enabled = on && illuminateSurroundings && !brokenBeams[i];
        }
        RefreshAssetLamps();
    }

    public void ReadDrivingControls(Keyboard keys)
    {
        if (keys == null) return;
        if (keys.zKey.wasPressedThisFrame) ToggleTurn(TurnMode.Left);
        if (keys.xKey.wasPressedThisFrame) ToggleTurn(TurnMode.Right);
        if (keys.hKey.wasPressedThisFrame) ToggleTurn(TurnMode.Hazard);
        if (keys.lKey.wasPressedThisFrame) SetBeamMode(Headlamps == BeamMode.Low ? BeamMode.Off : BeamMode.Low);
        if (keys.kKey.wasPressedThisFrame) SetBeamMode(Headlamps == BeamMode.High ? BeamMode.Low : BeamMode.High);
        if (keys.jKey.wasPressedThisFrame) SetRearFog(!assetRearFogOn);
    }

    public void SetRearFog(bool enabled)
    {
        assetRearFogOn = enabled && Headlamps != BeamMode.Off;
        RefreshAssetLamps();
    }

    public void UpdateDrivingIndicators()
    {
        bool pulse = Mathf.Repeat(Time.time - turnSince,.82f) < .44f;
        SetIndicators(pulse && (turnMode == TurnMode.Left || turnMode == TurnMode.Hazard),
            pulse && (turnMode == TurnMode.Right || turnMode == TurnMode.Hazard));
    }

    private void ToggleTurn(TurnMode next)
    {
        turnMode = turnMode == next ? TurnMode.Off : next;
        turnSince = Time.time;
    }

    public void DamageHeadlamps(float localX, bool both)
    {
        for (int i = 0; i < beamProfiles.Length; i++)
        {
            var lamp = headBeams[i];
            if (lamp && (both || Mathf.Abs(transform.InverseTransformPoint(lamp.transform.position).x - localX) < .77f))
                brokenBeams[i] = true;
        }
        RefreshBeams();
    }

    public void RepairHeadlamps()
    {
        System.Array.Clear(brokenBeams,0,brokenBeams.Length);
        RefreshBeams();
        lastBrake = -1f;
        bool left = leftState, right = rightState;
        leftState = !left; rightState = !right;
        SetIndicators(left,right);
        SetOutput(reverseOptics,lastReverse ? 2.8f : .07f);
    }

    public void SetIndicators(bool left, bool right)
    {
        if (left != leftState)
        {
            leftState = left;
            SetOutput(leftOptics,left ? 3.3f : 0);
            SetLightState(leftSpill,left && illuminateSurroundings);
        }
        if (right != rightState)
        {
            rightState = right;
            SetOutput(rightOptics,right ? 3.3f : 0);
            SetLightState(rightSpill,right && illuminateSurroundings);
        }
        RefreshAssetLamps();
    }

    public void UpdateLamps(float brakeLoad, bool reversing)
    {
        assetBrakeOn = brakeLoad > .035f;
        if (Mathf.Abs(lastBrake - brakeLoad) > .035f)
        {
            lastBrake = brakeLoad;
            float running = tailGuides != null && tailGuides.Length > 0 || Headlamps == BeamMode.Off ? 0f : .48f;
            SetOutput(brakeOptics, Mathf.Lerp(running,4.2f,brakeLoad));
            if (brakeSpill != null)
                foreach (var lamp in brakeSpill)
                {
                    if (!lamp) continue;
                    lamp.intensity = Mathf.Lerp(Headlamps == BeamMode.Off ? 0f : .14f, 4.6f,brakeLoad);
                    lamp.enabled = illuminateSurroundings && lamp.intensity > 0f;
                }
        }
        if (lastReverse != reversing)
        {
            lastReverse = reversing;
            SetOutput(reverseOptics, reversing ? 2.8f : .07f);
        }
        RefreshAssetLamps();
    }

    private void RefreshAssetLamps()
    {
        if (assetRig) assetRig.SetLamps(Headlamps, assetBrakeOn, lastReverse, leftState, rightState,
            daytime: Headlamps == BeamMode.Off, rearFog: assetRearFogOn);
    }

    private static void SetLightState(Light[] lights, bool enabled)
    {
        if (lights == null) return;
        foreach (var lamp in lights)
            if (lamp) lamp.enabled = enabled;
    }

    private void SetOutput(Renderer[] renderers, float value)
    {
        if (renderers == null) return;
        foreach (var part in renderers) SetOutput(part,value);
    }

    private void SetOutput(Renderer part, float value)
    {
        if (!part) return;
        part.GetPropertyBlock(properties);
        properties.SetFloat(LampOutput,value);
        part.SetPropertyBlock(properties);
    }
}
