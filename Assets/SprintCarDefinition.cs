using UnityEngine;

public sealed class SprintCarDefinition : ScriptableObject
{
    public string displayName;
    public string character;
    public GameObject model;
    [Header("Chassis and aerodynamics")]
    public float mass = 1550f;
    public float topSpeedKph = 300f;
    public float aerodynamicDrag = .47f;
    [Min(.24f)] public float centerOfMassHeight = .41f;
    [Range(.45f,1.2f)] public float suspensionDampingRatio = .80f;
    [Range(0f,1f)] public float frontDownforceBalance = .44f;
    [Header("Powertrain")]
    public bool electricDrive;
    public float peakTorqueNm = 450f;
    public float ratedPowerKw = 250f;
    public float ratedPowerRpm = 5900f;
    public float torqueStartRpm = 1500f, torqueEndRpm = 4500f, redlineRpm = 7000f;
    public float finalDrive = 3.154f, reverseRatio = 3.727f;
    public float[] gearRatios = { 4.110f, 2.315f, 1.542f, 1.179f, 1f, .846f };
    [Range(.5f, 1f)] public float transmissionEfficiency = .90f;

    // Approximate the unpublished portions between the factory torque and power ratings.
    public float EngineTorque(float rpm)
    {
        if (electricDrive) return Mathf.Min(peakTorqueNm, ratedPowerKw * 9549f / Mathf.Max(1f, rpm));
        if (rpm < torqueStartRpm)
            return peakTorqueNm * Mathf.Lerp(.55f, 1f, Mathf.InverseLerp(700f, torqueStartRpm, rpm));
        float ratedTorque = ratedPowerKw * 9549f / ratedPowerRpm;
        if (rpm <= ratedPowerRpm)
            return Mathf.Min(ratedPowerKw * 9549f / rpm, Mathf.Lerp(peakTorqueNm, ratedTorque, Mathf.InverseLerp(torqueEndRpm, ratedPowerRpm, rpm)));
        return ratedPowerKw * 9549f / rpm * Mathf.Lerp(1f, .84f, Mathf.InverseLerp(ratedPowerRpm, redlineRpm, rpm));
    }
    public float frontDrive = .44f;
    public float grip = 1f;
    public float steeringResponse = 1f;
    public float downforce = 2.5f;
    [Header("Braking and suspension")]
    public float brakeStrength = 1f;
    public float frontBrakeTorqueNm = 2530f;
    public float rearBrakeTorqueNm = 1860f;
    public float BrakeTorque(bool front) => (front ? frontBrakeTorqueNm : rearBrakeTorqueNm) * brakeStrength;
    [Min(.5f)] public float suspensionFrequency = 1f;
    [Min(.5f)] public float frontSpringHz = 1.48f;
    [Min(.5f)] public float rearSpringHz = 1.61f;
    [Min(.05f)] public float frontSuspensionTravel = .32f;
    [Min(.05f)] public float rearSuspensionTravel = .34f;
    [Range(.35f, .65f)] public float frontMassBalance = .48f;
    public float frontWheelRadius = .34f;
    public float rearWheelRadius = .36f;
    public float collisionLength = 4.33f;
    public float collisionWidth = 1.74f;
    public float SpringFrequency(bool front) => (front ? frontSpringHz : rearSpringHz) * suspensionFrequency;

    public static int SelectedIndex(int count) => Mathf.Clamp(PlayerPrefs.GetInt("Sprint.SelectedVehicle", 0), 0, count - 1);

    public static void Select(int index)
    {
        PlayerPrefs.SetInt("Sprint.SelectedVehicle", index);
        PlayerPrefs.Save();
    }
}

