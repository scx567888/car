using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
public sealed class SprintOrbitCamera : MonoBehaviour
{
    private const float RecenterDelay = 2.6f;
    private const float ChasePitch = 21f;
    private const float ChaseDistance = 8.1f;

    [SerializeField] private Transform car;
    [SerializeField, Range(0f, 2f)] private float lookHeight;
    private readonly RaycastHit[] obstructions = new RaycastHit[24];
    private Camera view;
    private float yaw, pitch, lastMouse, visibleYaw, visiblePitch;
    private bool ownsCursor;
    private Vector3 focus, recoil;
    private float followHeading, followDistance;
    private SprintVehicle vehicle;
    private float horizonRoll;

    private void Awake()
    {
        view = GetComponent<Camera>();
        if (car) vehicle = car.GetComponent<SprintVehicle>();
    }

    public void CaptureCursor()
    {
        if (!Application.isFocused) return;
        ownsCursor = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void ReleaseCursor()
    {
        if (!ownsCursor) return;
        ownsCursor = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnDisable() => ReleaseCursor();

    public void ResetView()
    {
        yaw = visibleYaw = 0;
        pitch = visiblePitch = ChasePitch;
        horizonRoll = 0f;
        lastMouse = float.NegativeInfinity;
        UpdateView(0, true);
    }

    public void Follow(float speed)
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) ReleaseCursor();
        if (Mouse.current?.leftButton.wasPressedThisFrame == true) CaptureCursor();
        if (ownsCursor && Cursor.lockState != CursorLockMode.Locked) ReleaseCursor();
        if (ownsCursor && Mouse.current != null)
            Orbit(Mouse.current.delta.ReadValue(), Time.unscaledTime);
        UpdateView(Time.unscaledDeltaTime, false);
        view.fieldOfView = Mathf.Lerp(view.fieldOfView, Mathf.Lerp(60f, 71f, Mathf.InverseLerp(24f, 81f, speed)), 1f - Mathf.Exp(-7f * Time.deltaTime));
    }

    private void Orbit(Vector2 motion, float time)
    {
        if (motion.sqrMagnitude < .01f) return;
        yaw = Mathf.DeltaAngle(0f, yaw + motion.x * .23f);
        pitch = Mathf.Clamp(pitch - motion.y * .17f, 6f, 65f);
        lastMouse = time;
    }

    private void UpdateView(float dt, bool snap)
    {
        if (Time.unscaledTime - lastMouse > RecenterDelay)
        {
            float returning = Damp(4.6f, dt);
            yaw = Mathf.LerpAngle(yaw, 0f, returning);
            pitch = Mathf.Lerp(pitch, ChasePitch, returning);
        }

        float orbit = snap ? 1f : Damp(17f, dt);
        visibleYaw = Mathf.LerpAngle(visibleYaw, yaw, orbit);
        visiblePitch = Mathf.Lerp(visiblePitch, pitch, orbit);
        Vector3 forward = car.forward;
        float heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        followHeading = snap ? heading : Mathf.LerpAngle(followHeading, heading, Damp(9.5f, dt));
        Vector3 anchor = car.position + Vector3.up * 1.02f;
        float horizontal = snap ? 1f : Damp(13f, dt);
        float vertical = snap ? 1f : Damp(7.1f, dt);
        focus.x = Mathf.Lerp(focus.x, anchor.x, horizontal);
        focus.z = Mathf.Lerp(focus.z, anchor.z, horizontal);
        focus.y = Mathf.Lerp(focus.y, anchor.y, vertical);

        Vector3 direction = Quaternion.Euler(visiblePitch, followHeading + visibleYaw, 0f) * Vector3.back;
        bool inChase = Time.unscaledTime - lastMouse > RecenterDelay;
        var load = vehicle && inChase && !snap ? vehicle.LocalAcceleration : Vector3.zero;
        var kick = vehicle && inChase && !snap ? vehicle.ImpactKick : Vector3.zero;
        float desiredDistance = ChaseDistance + Mathf.Clamp(load.z * .018f, -.21f, .27f);
        float clearance = desiredDistance;
        int hits = Physics.SphereCastNonAlloc(focus, .24f, direction, obstructions, desiredDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            var hit = obstructions[i];
            if (hit.collider.attachedRigidbody || hit.collider.transform.IsChildOf(car)) continue;
            clearance = Mathf.Min(clearance, Mathf.Max(.8f, hit.distance - .25f));
        }

        if (snap) followDistance = clearance;
        else if (clearance < desiredDistance && clearance < followDistance) followDistance = clearance;
        else followDistance = Mathf.Lerp(followDistance, clearance, Damp(5f, dt));
        var desiredRecoil = clearance >= desiredDistance - .03f ? kick : Vector3.zero;
        recoil = snap ? Vector3.zero : Vector3.Lerp(recoil, desiredRecoil, Damp(18f, dt));
        transform.position = focus + direction * followDistance + recoil;
        float lookAhead = Mathf.Lerp(2.7f, 0f, Mathf.Clamp01(Mathf.Abs(visibleYaw) / 40f));
        Vector3 target = focus + Quaternion.Euler(0, followHeading, 0) * Vector3.forward * lookAhead;
        target.y += lookHeight;
        horizonRoll = Mathf.Lerp(horizonRoll, Mathf.Clamp(load.x * .116f, -1.55f, 1.55f), Damp(5.5f, dt));
        transform.rotation = Quaternion.LookRotation(target - transform.position) * Quaternion.Euler(0f, 0f, -horizonRoll);
    }

    private static float Damp(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);
}

