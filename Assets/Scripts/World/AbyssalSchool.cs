using UnityEngine;

[DisallowMultipleComponent]
public sealed class AbyssalSchool : MonoBehaviour
{
    [SerializeField] private Vector2 orbit = new Vector2(25f, 8f);
    [SerializeField] private float depthVariation = 1.7f;
    [SerializeField] private float angularSpeed = .12f;
    [SerializeField] private float phase;
    [SerializeField] private Transform formation;

    private void Start() => PlaceFormation(0);
    private void Update() => PlaceFormation(Time.timeSinceLevelLoad);

    private void PlaceFormation(float time)
    {
        float angle = phase + time * angularSpeed;
        float sine = Mathf.Sin(angle);
        float cosine = Mathf.Cos(angle);
        formation.localPosition = new Vector3(orbit.x * sine, depthVariation * Mathf.Sin(angle * 2f), orbit.y * cosine);
        var tangent = new Vector3(orbit.x * cosine, depthVariation * 2f * Mathf.Cos(angle * 2f), -orbit.y * sine);
        formation.localRotation = Quaternion.LookRotation(tangent * Mathf.Sign(angularSpeed));
    }
}
