using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class SprintTestMachine : MonoBehaviour
{
    [SerializeField] private Vector3 travel;
    [SerializeField] private Vector3 degreesPerSecond;
    [SerializeField, Min(.1f)] private float cycle = 5f;
    [SerializeField] private float phase;
    [SerializeField] private bool canCrush;
    public bool CanCrush => canCrush;
    private Rigidbody body;
    private Vector3 origin;
    private Quaternion rotation;
    private float time;
    private Vector3 travelVelocity, turnVelocity;

    internal Vector3 VelocityAt(Vector3 point) =>
        travelVelocity + Vector3.Cross(turnVelocity,point-body.position);

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        origin = body.position;
        rotation = body.rotation;
    }

    private void FixedUpdate()
    {
        time += Time.fixedDeltaTime;
        float displacement = Mathf.Sin(time * 2f * Mathf.PI / cycle + phase);
        float angularFrequency = 2f*Mathf.PI/cycle;
        travelVelocity = travel*(Mathf.Cos(time*angularFrequency+phase)*angularFrequency);
        turnVelocity = rotation*(degreesPerSecond*Mathf.Deg2Rad);
        body.MovePosition(origin + travel * displacement);
        body.MoveRotation(rotation * Quaternion.Euler(degreesPerSecond * time));
    }
}
