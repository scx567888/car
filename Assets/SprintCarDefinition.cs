using UnityEngine;

public sealed class SprintCarDefinition : ScriptableObject
{
    public string displayName;
    public string character;
    public GameObject model;
    public float mass = 1550f;
    public float topSpeedKph = 300f;
    public float wheelTorque = 6900f;
    public float frontDrive = .44f;
    public float grip = 1f;
    public float steeringResponse = 1f;
    public float downforce = 2.5f;
    public float brakeStrength = 1f;
    [Min(.5f)] public float suspensionFrequency = 1f;
    [Range(.35f, .65f)] public float frontMassBalance = .48f;
    public float frontWheelRadius = .34f;
    public float rearWheelRadius = .36f;
    public float collisionLength = 4.33f;
    public float collisionWidth = 1.74f;

    public static int SelectedIndex(int count) => Mathf.Clamp(PlayerPrefs.GetInt("Sprint.SelectedVehicle", 0), 0, count - 1);

    public static void Select(int index)
    {
        PlayerPrefs.SetInt("Sprint.SelectedVehicle", index);
        PlayerPrefs.Save();
    }
}

