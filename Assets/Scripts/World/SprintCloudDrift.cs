using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintCloudDrift : MonoBehaviour
{
    [SerializeField] private Vector3 windTravel = new(22f, 1.4f, 13f);
    [SerializeField, Min(8f)] private float cycleSeconds = 64f;
    [SerializeField] private float phase;

    private Vector3 origin;

    private void Awake() => origin = transform.localPosition;

    private void Update()
    {
        float angle = (float)(Time.timeAsDouble % cycleSeconds) * (2f * Mathf.PI / cycleSeconds) + phase;
        var crosswind = new Vector3(-windTravel.z, windTravel.y * .45f, windTravel.x) * .24f;
        transform.localPosition = origin + windTravel * Mathf.Sin(angle) + crosswind * Mathf.Sin(angle * 2f);
    }
}
