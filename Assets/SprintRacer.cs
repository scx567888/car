using UnityEngine;
using UnityEngine.InputSystem;

public sealed class SprintRacer : MonoBehaviour
{
    [SerializeField] private SprintCircuit circuit;
    [SerializeField] private string courseTitle = "COASTLINE SPRINT";
    [SerializeField] private string eventTitle = "COASTAL GRAND PRIX";
    [SerializeField] private Transform[] opponents = System.Array.Empty<Transform>();
    private const int LapTarget = 2;
    private const float GridDistance = -13f;
    private const float GridLane = 2.65f;

    private sealed class Opponent
    {
        public SprintVehicle Vehicle;
        public float Distance, Station, Lane, PreferredLane, SteeringLane, Cruise, Stalled;
        public float Backoff, BackoffCooldown;
        public int Segment;
    }

    private Opponent[] rivals;
    private float playerStation;
    private int playerSegment;
    private int finishPosition;
    private float RaceDistance => circuit.Length * LapTarget;

    [SerializeField] private Transform car;
    [SerializeField] private SprintOrbitCamera chaseCamera;
    [SerializeField] private SprintVehicle vehicle;
    [SerializeField] private Rigidbody[] movableObstacles = System.Array.Empty<Rigidbody>();
    [SerializeField] private SprintBreakable[] breakables = System.Array.Empty<SprintBreakable>();
    private Pose[] obstacleStarts;
    private bool throttle, brake;
    private float turn;
    [SerializeField] private TrailRenderer[] skidTrails = System.Array.Empty<TrailRenderer>();

    private float speed, elapsed, progress, best;
    private bool running, finished;
    private GUIStyle title, value, note, titleSmall;

    private void Awake()
    {
        if (!circuit || !car || !chaseCamera || !vehicle)
        {
            enabled = false;
            return;
        }

        rivals = new Opponent[opponents.Length];
        for (int i = 0; i < rivals.Length; i++)
        {
            rivals[i] = new Opponent
            {
                Vehicle = opponents[i].GetComponent<SprintVehicle>(),
                Cruise = 28f + i * 2.2f,
                PreferredLane = i % 2 == 0 ? -2.65f : 2.65f
            };
        }
        obstacleStarts = new Pose[movableObstacles.Length];
        for (int i = 0; i < movableObstacles.Length; i++)
            obstacleStarts[i] = new Pose(movableObstacles[i].position, movableObstacles[i].rotation);
        ResetRace();
    }

    private int Position()
    {
        if (finished) return finishPosition;
        int place = 1;
        foreach (var rival in rivals)
            if (rival.Distance > progress) place++;
        return place;
    }

    private void ResetRivals()
    {
        for (int i = 0; i < rivals.Length; i++)
        {
            var rival = rivals[i];
            rival.Distance = -6f * (i / 2 + 1);
            rival.SteeringLane = rival.PreferredLane;
            ResetRivalPose(rival, rival.Distance, rival.PreferredLane);
        }
    }

    private void ResetRivalPose(Opponent rival, float station, float lane)
    {
        circuit.SampleRoad(station, lane, out var position, out var forward, out var normal);
        rival.Vehicle.ResetPose(position + normal * .07f, Quaternion.LookRotation(forward, normal));
        rival.Segment = -1;
        rival.Station = circuit.Project(position, ref rival.Segment, out _);
        rival.Lane = lane;
        rival.Stalled = 0f;
        rival.Backoff = rival.BackoffCooldown = 0f;
    }

    private void DriveRivals(float dt)
    {
        foreach (var rival in rivals)
        {
            var position = rival.Vehicle.Body.position;
            float station = circuit.Project(position, ref rival.Segment, out var center);
            float advance = circuit.SignedDistance(rival.Station, station);
            rival.Distance += advance;
            rival.Station = station;
            circuit.Sample(station, 0, out _, out var forward);
            rival.Lane = Vector3.Dot(position - center, Vector3.Cross(Vector3.up, forward).normalized);
            rival.Stalled = advance < dt ? rival.Stalled + dt : 0f;
            if (rival.Distance < RaceDistance && (circuit.HasFallen(position, rival.Station) || rival.Stalled > 4f))
                ResetRivalPose(rival, rival.Station, ClearLane(rival));
        }

        foreach (var rival in rivals)
        {
            if (rival.Distance >= RaceDistance + 32f)
            {
                rival.Vehicle.Drive(dt, false, true, 0f, false);
                continue;
            }

            float lane = ClearLane(rival);
            rival.SteeringLane = Mathf.MoveTowards(rival.SteeringLane, lane, 2f * dt);
            var body = rival.Vehicle.Body;
            float speed = rival.Vehicle.Speed;
            rival.BackoffCooldown = Mathf.Max(0f, rival.BackoffCooldown - dt);
            Vector3 fromPlayer = body.position - vehicle.Body.position;
            if (rival.BackoffCooldown <= 0f && rival.Stalled > .80f && speed < 1.4f && fromPlayer.sqrMagnitude < 23f)
            {
                rival.Backoff = 1.03f;
                rival.BackoffCooldown = 3.25f;
                rival.Stalled = 0f;
            }
            if (rival.Backoff > 0f)
            {
                rival.Backoff -= dt;
                float away = Mathf.Sign(Vector3.Dot(-fromPlayer, rival.Vehicle.transform.right));
                rival.Vehicle.Drive(dt, false, true, away * .40f);
                continue;
            }
            float lookDistance = 6f + speed * .53f;
            circuit.Sample(rival.Station + lookDistance, rival.SteeringLane, out var look, out var ahead);
            circuit.Sample(rival.Station + lookDistance + 17f, 0, out _, out var further);
            float bend = Vector3.Angle(Vector3.ProjectOnPlane(ahead, Vector3.up),
                Vector3.ProjectOnPlane(further, Vector3.up));
            Vector3 target = Vector3.ProjectOnPlane(look - body.position, Vector3.up);
            Vector3 heading = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up);
            float error = Vector3.SignedAngle(heading, target, Vector3.up) * Mathf.Deg2Rad;
            float wheelAngle = Mathf.Atan2(2f * rival.Vehicle.Wheelbase * Mathf.Sin(error), Mathf.Max(3f, target.magnitude)) * Mathf.Rad2Deg;
            float steering = Mathf.Clamp(wheelAngle / rival.Vehicle.SteeringLimitFor(speed), -1f, 1f);
            float targetSpeed = Mathf.Lerp(rival.Cruise, 13.2f, Mathf.InverseLerp(4f, 46f, bend));
            if (Mathf.Abs(error) > .70f) targetSpeed = Mathf.Min(9f, targetSpeed);
            if (rival.Distance >= RaceDistance) targetSpeed = 9f;
            rival.Vehicle.Drive(dt, speed < targetSpeed, speed > targetSpeed + 2.3f,
                steering, false);
        }
    }

    private float ClearLane(Opponent rival)
    {
        const float laneSpacing = 2.45f;
        float preferred = rival.PreferredLane;
        float otherLane = -preferred;
        float preferredRoom = AvailableRoom(rival, preferred);
        float otherRoom = AvailableRoom(rival, otherLane);
        if (preferredRoom < 17f && otherRoom > preferredRoom + 3f)
            return otherLane;
        if (Mathf.Abs(rival.Lane - otherLane) < laneSpacing && preferredRoom < 13f)
            return otherLane;
        return preferred;
    }

    private float AvailableRoom(Opponent rival, float lane)
    {
        float room = 30f;
        float playerAhead = progress - rival.Distance;
        if (playerAhead > -3.6f && playerAhead < room)
        {
            circuit.Sample(rival.Station, 0, out var center, out var forward);
            float playerLane = Vector3.Dot(car.position - center, Vector3.Cross(Vector3.up, forward).normalized);
            if (Mathf.Abs(playerLane - lane) < 2.1f) room = playerAhead;
        }
        foreach (var other in rivals)
        {
            if (other == rival || Mathf.Abs(other.Lane - lane) >= 2.1f) continue;
            float gap = other.Distance - rival.Distance;
            if (gap > -3.6f && gap < room) room = gap;
        }
        return room;
    }

    private void ResetRace()
    {
        speed = elapsed = 0;
        progress = GridDistance;
        running = finished = false;
        finishPosition = 0;
        vehicle.RepairDamage();
        foreach (var rival in rivals) rival.Vehicle.RepairDamage();
        ResetRivals();
        ResetObstacles();
        SetTrails(skidTrails, false, true);
        PlacePlayer(GridDistance, GridLane);
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
        {
            throttle = brake = false;
            turn = 0;
            return;
        }

        if (keyboard.f1Key.wasPressedThisFrame &&
            Application.CanStreamedLevelBeLoaded(SprintTrackMenu.MenuScene))
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(SprintTrackMenu.MenuScene);
            return;
        }
        if (keyboard.rKey.wasPressedThisFrame) ResetRace();
        if (keyboard.backspaceKey.wasPressedThisFrame) RecoverCar();
        throttle = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
        brake = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;
        bool left = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed;
        bool right = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed;
        turn = (right ? 1f : 0f) - (left ? 1f : 0f);
        if (throttle && !running && !finished)
        {
            running = true;
            chaseCamera.CaptureCursor();
        }
    }

    private void ResetObstacles()
    {
        foreach (var prop in breakables)
            if (prop) prop.Restore();
        for (int i = 0; i < movableObstacles.Length; i++)
        {
            var obstacle = movableObstacles[i];
            obstacle.position = obstacleStarts[i].position;
            obstacle.rotation = obstacleStarts[i].rotation;
            obstacle.linearVelocity = Vector3.zero;
            obstacle.angularVelocity = Vector3.zero;
            obstacle.Sleep();
        }
    }

    private void RecoverCar()
    {
        float lane = GridLane;
        if (running && !finished)
        {
            lane = 0;
            foreach (var rival in rivals)
                if (Mathf.Abs(rival.Distance - progress) < 7f && Mathf.Abs(rival.Lane) < 2.1f)
                    lane = rival.Lane < 0 ? 3.15f : -3.15f;
        }
        PlacePlayer(running ? playerStation : GridDistance, lane);
    }

    private void PlacePlayer(float station, float lane)
    {
        circuit.SampleRoad(station, lane, out var position, out var forward, out var normal);
        var rotation = Quaternion.LookRotation(forward, normal);
        vehicle.ResetPose(position + normal * .07f, rotation);
        playerSegment = -1;
        playerStation = circuit.Project(position, ref playerSegment, out _);
        foreach (var trail in skidTrails) trail.Clear();
        chaseCamera.ResetView();
    }

    private void FixedUpdate()
    {
        if (!finished && circuit.HasFallen(vehicle.Body.position, playerStation)) RecoverCar();
        float dt = Time.fixedDeltaTime;
        speed = vehicle.Speed;
        if (!running || finished)
        {
            vehicle.Drive(dt, false, true, finished ? 0 : turn, !finished && brake);
            if (finished)
                foreach (var rival in rivals)
                    rival.Vehicle.Drive(dt, false, true, 0, false);
            return;
        }

        elapsed += dt;
        var position = vehicle.Body.position;
        float station = circuit.Project(position, ref playerSegment, out _);
        vehicle.Drive(dt, throttle, brake, turn);

        progress += circuit.SignedDistance(playerStation, station);
        playerStation = station;
        DriveRivals(dt);
        if (progress >= RaceDistance)
        {
            finishPosition = Position();
            finished = true;
            if (best <= 0 || elapsed < best) best = elapsed;
        }
    }

    private static void SetTrails(TrailRenderer[] trails, bool emitting, bool clear = false)
    {
        foreach (var trail in trails)
        {
            if (!trail) continue;
            trail.emitting = emitting;
            if (clear) trail.Clear();
        }
    }

    private void LateUpdate()
    {
        for (int i = 0; i < skidTrails.Length; i++)
        {
            var trail = skidTrails[i];
            if (running && !finished && speed > 6f && vehicle.TryGetRearGround(i, out var hit) &&
                Mathf.Max(Mathf.Abs(hit.sidewaysSlip), Mathf.Abs(hit.forwardSlip) * .58f) > .14f)
            {
                trail.transform.position = hit.point + hit.normal * .028f;
                trail.emitting = true;
            }
            else
            {
                trail.emitting = false;
            }
        }
        chaseCamera.Follow(speed);
    }

    private void OnGUI()
    {
        if (title == null)
        {
            title = Style(21, FontStyle.Bold, new Color(.43f, .93f, .83f));
            titleSmall = Style(15, FontStyle.Bold, new Color(.42f, .86f, 1f));
            value = Style(27, FontStyle.Bold, Color.white);
            note = Style(15, FontStyle.Normal, new Color(.85f, .91f, .94f));
        }

        var matrix = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 650f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        Panel(new Rect(24, 24, 372, 147));
        GUI.Label(new Rect(43, 34, 330, 30), courseTitle, title);
        int lap = Mathf.Clamp(Mathf.FloorToInt(progress / circuit.Length) + 1, 1, LapTarget);
        GUI.Label(new Rect(43, 65, 231, 40),
            $"P{Position()}/{rivals.Length + 1}    LAP {lap}/{LapTarget}", value);
        GUI.Label(new Rect(278, 71, 100, 32), $"{(vehicle.ReverseEngaged ? "R" : $"D{vehicle.Gear}")}  {speed * 3.6f:0} km/h", note);
        GUI.Label(new Rect(43, 106, 330, 25), best > 0 ? $"TIME {elapsed:0.0}s  /  BEST {best:0.0}s" : $"TIME {elapsed:0.0}s  /  {circuit.Length / 1000f:0.00} km PER LAP", note);

        Panel(new Rect(43, 150, 326, 5));
        var barTint = GUI.color;
        GUI.color = vehicle.EngineRpm > 6700f ? new Color(1f,.37f,.23f) : new Color(.20f, .63f, .95f);
        GUI.DrawTexture(new Rect(43, 150, 326 * Mathf.Clamp01(vehicle.EngineRpm / 7600f), 5), Texture2D.whiteTexture);
        GUI.color = barTint;
        GUI.Label(new Rect(43, 125, 231, 24), vehicle.Tuning.displayName, titleSmall);
        GUI.Label(new Rect(278, 124, 100, 24), $"{vehicle.EngineRpm:0} rpm", note);

        Panel(new Rect(24, height - 58, 925, 34));
        GUI.Label(new Rect(39, height - 54, 886, 26),
            "W  Gas     A/D  Steer     S  Brake / Hold for Reverse     Mouse  Look     Backspace  Recover     R  Restart    F1  Tracks", note);

        if (!running || finished)
        {
            var card = new Rect((width - 380) / 2f, height * .31f, 380, 99);
            Panel(card);
            string headingText = !running ? eventTitle : finishPosition == 1 ? "RACE WINNER" : $"FINISHED  P{finishPosition}";
            GUI.Label(new Rect(card.x + 18, card.y + 12, 346, 36), headingText, value);
            string hint = !running ? $"{LapTarget} laps against {rivals.Length} rivals    /    W to start" : $"Time  {elapsed:0.00}s    ·    R to race again";
            GUI.Label(new Rect(card.x + 18, card.y + 58, 346, 24), hint, note);
        }
        GUI.matrix = matrix;
    }

    private static GUIStyle Style(int size, FontStyle weight, Color tint)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight };
        style.normal.textColor = tint;
        return style;
    }

    private static void Panel(Rect bounds)
    {
        var tint = GUI.color;
        GUI.color = new Color(.035f, .085f, .12f, .94f);
        GUI.DrawTexture(bounds, Texture2D.whiteTexture);
        GUI.color = tint;
    }

}



