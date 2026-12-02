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
    private int mode;
    private float zoom = 1f, cockpitFov = 72f;
    private float OrbitPitch => mode == 2 ? 0f : ChasePitch;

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
        pitch = visiblePitch = OrbitPitch;
        horizonRoll = 0f;
        lastMouse = float.NegativeInfinity;
        UpdateView(0, true);
    }

    public void Follow(bool captureOnClick = true)
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) ReleaseCursor();
        if (captureOnClick && Mouse.current?.leftButton.wasPressedThisFrame == true) CaptureCursor();
        if (ownsCursor && Cursor.lockState != CursorLockMode.Locked) ReleaseCursor();
        if (ownsCursor && Mouse.current != null)
            Orbit(Mouse.current.delta.ReadValue(), Time.unscaledTime);
        if (Keyboard.current?.vKey.wasPressedThisFrame == true)
        {
            mode = (mode+1)%3;
            yaw = visibleYaw = 0f;
            pitch = visiblePitch = OrbitPitch;
        }
        float scroll = Mouse.current?.scroll.ReadValue().y ?? 0;
        if (mode == 2) cockpitFov = Mathf.Clamp(cockpitFov-scroll*.035f,48f,85f);
        else zoom = Mathf.Clamp(zoom - scroll*.0011f,.55f,1.8f);
        UpdateView(Time.unscaledDeltaTime, false);
        view.fieldOfView = mode == 2 ? cockpitFov : 65f;
    }

    private void Orbit(Vector2 motion, float time)
    {
        if (motion.sqrMagnitude < .01f) return;
        yaw = Mathf.DeltaAngle(0f, yaw + motion.x * .23f);
        pitch = Mathf.Clamp(pitch - motion.y * .17f, mode == 2 ? -50f : 6f, 65f);
        lastMouse = time;
    }

    private void UpdateView(float dt, bool snap)
    {
        if (Time.unscaledTime - lastMouse > RecenterDelay)
        {
            float returning = Damp(4.6f, dt);
            yaw = Mathf.LerpAngle(yaw, 0f, returning);
            pitch = Mathf.Lerp(pitch, OrbitPitch, returning);
        }

        float orbit = snap ? 1f : Damp(17f, dt);
        visibleYaw = Mathf.LerpAngle(visibleYaw, yaw, orbit);
        visiblePitch = Mathf.Lerp(visiblePitch, pitch, orbit);
        if (vehicle && vehicle.Sound) vehicle.Sound.SetCockpit(mode == 2);
        if (mode == 2)
        {
            var eye = vehicle ? vehicle.DriverEye : null;
            transform.SetPositionAndRotation(eye ? eye.position : car.TransformPoint(new Vector3(-.32f,1.14f,-.18f)),
                car.rotation * Quaternion.Euler(visiblePitch,visibleYaw,0));
            view.nearClipPlane = .035f;
            return;
        }
        view.nearClipPlane = .12f;
        Vector3 forward = car.forward;
        float heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        followHeading = snap ? heading : Mathf.LerpAngle(followHeading, heading, Damp(9.5f, dt));
        Vector3 anchor = car.position + Vector3.up * 1.02f;
        float vertical = snap ? 1f : Damp(7.1f, dt);
        focus.x = anchor.x;
        focus.z = anchor.z;
        focus.y = Mathf.Lerp(focus.y, anchor.y, vertical);

        Vector3 direction = Quaternion.Euler(visiblePitch, followHeading + visibleYaw, 0f) * Vector3.back;
        bool inChase = Time.unscaledTime - lastMouse > RecenterDelay;
        var load = vehicle && inChase && !snap ? vehicle.LocalAcceleration : Vector3.zero;
        var kick = vehicle && inChase && !snap ? vehicle.ImpactKick : Vector3.zero;
        float desiredDistance = (mode == 1 ? 12.6f : ChaseDistance) * zoom;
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
        var desiredRecoil = clearance >= desiredDistance - .03f ? Vector3.ProjectOnPlane(kick, direction) : Vector3.zero;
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
