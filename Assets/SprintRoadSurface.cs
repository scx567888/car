using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintRoadSurface : MonoBehaviour
{
    public enum Kind { Asphalt, Gravel, Soil }
    [SerializeField] private Kind surface;
    public Kind Surface => surface;
}
