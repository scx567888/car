using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintBreakawayPart : MonoBehaviour
{
    public enum Kind
    {
        Hood, Door, Mirror, Wheel, Hatch, Lamp, Bumper, Fender, Sill, UnderbodyTrim, Exhaust,
        Reinforcement, Cooling, Suspension, DriveUnit, Underfloor
    }
    [SerializeField] private Kind kind;
    [SerializeField, Min(0f)] private float massOverride;
    [SerializeField, Min(.1f)] private float materialStrength = 1f;
    [SerializeField, Min(.1f)] private float mountingStrength = 1f;
    [SerializeField] private Mount[] mounts;
    [SerializeField] private MeshFilter[] collisionSources;

    [System.Serializable]
    public struct Mount
    {
        public Vector3 localPosition;
        public Vector3 pullAxis;
        [Min(.1f)] public float strength;
    }

    public Kind Type => kind;
    public float MassOverride => massOverride;
    public float MaterialStrength => Mathf.Max(.1f,materialStrength);
    public float MountingStrength => Mathf.Max(.1f,mountingStrength);
    public Mount[] Mounts => mounts;
    public bool ProvidesContactShape => kind is Kind.Hood or Kind.Door or Kind.Hatch;
    public MeshFilter[] CollisionSources => collisionSources;
}
