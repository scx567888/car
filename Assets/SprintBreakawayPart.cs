using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintBreakawayPart : MonoBehaviour
{
    public enum Kind { Hood, Door, Mirror, Wheel }
    [SerializeField] private Kind kind;

    public Kind Type => kind;
}
