using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintAssemblyPart : MonoBehaviour
{
    public enum System { Bodywork, RunningGear, Powertrain, Cabin, Glass }
    [global::System.Flags]
    public enum Station { None = 0, FrontAxle = 1, RearAxle = 2, Brakes = 4, Drivetrain = 8 }
    [SerializeField] private System system;
    [SerializeField] private string displayName;
    [SerializeField] private Vector3 separation;
    [SerializeField] private Station serviceStation;
    [SerializeField, Range(0f,.8f)] private float releaseAt;

    public System Category => system;
    public string DisplayName => displayName;
    public Vector3 Separation => separation;
    public Station ServiceStation => serviceStation;
    public float ReleaseAt => releaseAt;
}
