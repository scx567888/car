using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintVehiclePresentation : MonoBehaviour
{
    [SerializeField] private Transform driverEye;
    [SerializeField] private Transform steeringWheel;
    [SerializeField] private Transform hatchHinge;
    [SerializeField] private Transform accelerator;
    [SerializeField] private Transform brake;

    [SerializeField] private Transform speedNeedle, tachNeedle;
    [SerializeField] private float steeringWheelTravel = 185f;
    [SerializeField] private Vector3 steeringWheelAxis = Vector3.forward;
    private Quaternion steeringRest, brakeRest, acceleratorRest;

    private void Awake()
    {
        if (steeringWheel) steeringRest = steeringWheel.localRotation;
        if (brake) brakeRest = brake.localRotation;
        if (accelerator) acceleratorRest = accelerator.localRotation;
    }
    public void SetGauges(float kph,float rpm)
    {
        if (speedNeedle) speedNeedle.localRotation = Quaternion.Euler(0,0,-260f*Mathf.Clamp01(kph/280f));
        if (tachNeedle) tachNeedle.localRotation = Quaternion.Euler(0,0,-260f*Mathf.Clamp01(rpm/8000f));
    }

    public Transform DriverEye => driverEye;
    public Transform HatchHinge => hatchHinge;

    public void SetDriverControls(float steering, float braking, float throttle, float? columnDegrees = null)
    {
        if (steeringWheel) steeringWheel.localRotation = steeringRest *
            Quaternion.AngleAxis(-(columnDegrees ?? steering * steeringWheelTravel), steeringWheelAxis);
        if (brake) brake.localRotation = brakeRest * Quaternion.Euler(braking * 13f,0,0);
        if (accelerator) accelerator.localRotation = acceleratorRest * Quaternion.Euler(throttle * 12f,0,0);
    }
}
