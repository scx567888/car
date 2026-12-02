using UnityEngine;
using UnityEngine.InputSystem;

public sealed class SprintRacer : MonoBehaviour
{
    [SerializeField] private SprintCircuit circuit;
    [SerializeField] private string courseTitle = "海岸竞速";
    [SerializeField] private string eventTitle = "海岸大奖赛";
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
    private float turn, recovery;
    [SerializeField] private TrailRenderer[] skidTrails = System.Array.Empty<TrailRenderer>();

    private float speed, elapsed, progress, best;
    private bool running, finished;
    private GUIStyle title, value, note, titleSmall;

    private void Awake()
    {
        SprintFacilityGui.SetSignFont();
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
                Cruise = 73f + i * 6f,
                PreferredLane = i % 2 == 0 ? -2.65f : 2.65f
            };
        }
        obstacleStarts = new Pose[movableObstacles.Length];
        for (int i = 0; i < movableObstacles.Length; i++)
            obstacleStarts[i] = new Pose(movableObstacles[i].position, movableObstacles[i].rotation);
    }

    private void Start() => ResetRace();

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
        if (rival.Vehicle.Damage && rival.Vehicle.Damage.FailedMountCount > 0)
            rival.Vehicle.RepairDamage();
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
            rival.SteeringLane = Mathf.MoveTowards(rival.SteeringLane, lane, 3.8f * dt);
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
            circuit.Sample(rival.Station + lookDistance, rival.SteeringLane, out var look, out _);
            Vector3 target = Vector3.ProjectOnPlane(look - body.position, Vector3.up);
            Vector3 heading = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up);
            float error = Vector3.SignedAngle(heading, target, Vector3.up) * Mathf.Deg2Rad;
            float wheelAngle = Mathf.Atan2(2f * rival.Vehicle.Wheelbase * Mathf.Sin(error), Mathf.Max(3f, target.magnitude)) * Mathf.Rad2Deg;
            float steering = Mathf.Clamp(wheelAngle / rival.Vehicle.SteeringCommandRange, -1f, 1f);
            float targetSpeed = PlannedSpeed(rival,speed);
            if (Mathf.Abs(error) > .70f) targetSpeed = Mathf.Min(9f, targetSpeed);
            if (rival.Distance >= RaceDistance) targetSpeed = 9f;
            rival.Vehicle.Drive(dt, speed < targetSpeed, speed > targetSpeed + 2.3f,
                steering, false);
        }
    }

    private float ClearLane(Opponent rival)
    {
        float target = rival.SteeringLane;
        float best = LaneScore(rival,target);
        for (int i=-1;i<=1;i++)
        {
            float lane = i*Mathf.Min(3.1f,circuit.HalfWidth-1.45f);
            float score = LaneScore(rival,lane);
            if (score <= best+2f) continue;
            best = score;
            target = lane;
        }
        return target;
    }

    private float LaneScore(Opponent rival,float lane) =>
        AvailableRoom(rival,lane,out _) - Mathf.Abs(lane-rival.Lane)*1.7f -
        Mathf.Abs(lane-rival.PreferredLane)*.24f;

    private float PlannedSpeed(Opponent rival,float speed)
    {
        float target = rival.Cruise;
        float horizon = Mathf.Clamp(speed*speed/15f,82f,400f);
        float step = Mathf.Clamp(horizon/15f,8f,22f);
        for (float distance=0f;distance<=horizon;distance+=step)
        {
            circuit.Sample(rival.Station+distance,0f,out _,out var a);
            circuit.Sample(rival.Station+distance+21f,0f,out _,out var b);
            float angle = Vector3.Angle(Vector3.ProjectOnPlane(a,Vector3.up),
                Vector3.ProjectOnPlane(b,Vector3.up))*Mathf.Deg2Rad;
            float cornerSpeedSquared = 21f*10.8f/Mathf.Max(.015f,angle);
            target = Mathf.Min(target,Mathf.Sqrt(cornerSpeedSquared+15f*Mathf.Max(0,distance-8)));
        }
        float room = AvailableRoom(rival,rival.SteeringLane,out float leaderSpeed);
        if (room < 100f)
            target = Mathf.Min(target,Mathf.Sqrt(leaderSpeed*leaderSpeed+13f*Mathf.Max(0,room-9f)));
        return target;
    }

    private float AvailableRoom(Opponent rival, float lane,out float leaderSpeed)
    {
        float room = 120f;
        leaderSpeed = rival.Cruise;
        float playerAhead = progress - rival.Distance;
        if (playerAhead > -12f && playerAhead < room)
        {
            circuit.Sample(rival.Station, 0, out var center, out var forward);
            float playerLane = Vector3.Dot(car.position - center, Vector3.Cross(Vector3.up, forward).normalized);
            if (Mathf.Abs(playerLane - lane) < 2.25f &&
                (playerAhead >= -3.6f || vehicle.Speed > rival.Vehicle.Speed+1.5f))
            {
                room = playerAhead;
                leaderSpeed = vehicle.Speed;
            }
        }
        foreach (var other in rivals)
        {
            if (other == rival || Mathf.Abs(other.Lane - lane) >= 2.1f) continue;
            float gap = other.Distance - rival.Distance;
            if (gap < room && (gap > -3.6f || gap > -12f && other.Vehicle.Speed > rival.Vehicle.Speed+1.5f))
            {
                room = gap;
                leaderSpeed = other.Vehicle.Speed;
            }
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
        if (vehicle.Lights) vehicle.Lights.ReadDrivingControls(keyboard);
        if (vehicle.Sound) vehicle.Sound.ReadHorn(keyboard);
        if (keyboard == null)
        {
            throttle = brake = false;
            turn = recovery = 0;
            return;
        }

        if (keyboard.f1Key.wasPressedThisFrame &&
            Application.CanStreamedLevelBeLoaded(SprintTrackMenu.MenuScene))
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(SprintTrackMenu.MenuScene);
            return;
        }
        if (keyboard.rKey.wasPressedThisFrame)
        {
            if (keyboard.shiftKey.isPressed) ResetRace();
            else vehicle.RepairDamage();
        }
        if (keyboard.backspaceKey.wasPressedThisFrame) RecoverCar();
        throttle = keyboard.wKey.isPressed;
        brake = keyboard.sKey.isPressed;
        bool left = keyboard.aKey.isPressed;
        bool right = keyboard.dKey.isPressed;
        turn = (right ? 1f : 0f) - (left ? 1f : 0f);
        recovery = (keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.leftArrowKey.isPressed ? 1f : 0f);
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
        vehicle.RollAssist(recovery);
        speed = vehicle.Speed;
        if (!running || finished)
        {
            vehicle.Drive(dt, false, true, finished ? 0 : turn, !finished && brake);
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
                Mathf.Max(Mathf.Abs(hit.SidewaysSlip), Mathf.Abs(hit.ForwardSlip) * .58f) > .14f)
            {
                trail.transform.position = hit.Point + hit.Normal * .028f;
                trail.emitting = true;
            }
            else
            {
                trail.emitting = false;
            }
        }
        chaseCamera.Follow();
    }

    private SprintDrivingHud drivingHud;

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
        if (drivingHud == null)
        {
            drivingHud = new SprintDrivingHud();
            var route = new Vector3[193];
            for (int i = 0; i < route.Length; i++)
                circuit.Sample(i * circuit.Length / (route.Length - 1),0f,out route[i],out _);
            drivingHud.SetRoute(route);
        }
        Panel(new Rect(24,24,266,244));
        GUI.Label(new Rect(39,31,234,30),courseTitle,title);
        int lap = Mathf.Clamp(Mathf.FloorToInt(progress / circuit.Length) + 1,1,LapTarget);
        GUI.Label(new Rect(39,61,234,30),$"名次 {Position()}/{rivals.Length+1}  ·  圈数 {lap}/{LapTarget}",titleSmall);
        GUI.Label(new Rect(39,84,234,22),$"{elapsed:0.0} 秒    ·    {circuit.Length/1000f:0.00} 公里 / 圈",note);
        Rect map = new(35,109,244,130);
        drivingHud.Map(map,true);
        for (int i=0;i<rivals.Length;i++)
            drivingHud.Marker(map,rivals[i].Vehicle.Body.position,SprintDrivingHud.Opponent,(i+1).ToString());
        drivingHud.Marker(map,vehicle.Body.position,SprintDrivingHud.Player);
        float completion = Mathf.Clamp01(progress/RaceDistance);
        SprintFacilityGui.Fill(new Rect(35,248,244,5),new Color(.24f,.36f,.46f));
        SprintFacilityGui.Fill(new Rect(35,248,244*completion,5),SprintDrivingHud.Player);
        drivingHud.DrawTelemetry(width-298,24,vehicle);

        Panel(new Rect(24, height - 88, 925, 64));
        if (vehicle.Lights)
        {
            var lights = vehicle.Lights;
            string mode = lights.Headlamps == SprintVehicleLighting.BeamMode.High ? "远光" :
                lights.Headlamps == SprintVehicleLighting.BeamMode.Low ? "近光" : "关闭";
            string left = lights.LeftFlashing ? "◀" : "·";
            string right = lights.RightFlashing ? "▶" : "·";
            GUI.Label(new Rect(39,height - 84,886,26),
                $"{left}   {right}     {mode}　/　B 喇叭　Z / X 转向灯　H 双闪　L 近光　K 远光",titleSmall);
        }
        GUI.Label(new Rect(39, height - 54, 886, 26),
            "W 油门　S 刹车 / 低轴速长按倒挡　W+S 前轮锁止烧胎　A/D 转向　←/→ 翻正　V 镜头　退格复位　R 修车　Shift+R 重赛　F1 菜单", note);

        if (!running || finished)
        {
            var card = new Rect((width - 380) / 2f, height * .31f, 380, 99);
            Panel(card);
            string headingText = !running ? eventTitle : finishPosition == 1 ? "比赛冠军" : $"完赛名次　{finishPosition}";
            GUI.Label(new Rect(card.x + 18, card.y + 12, 346, 36), headingText, value);
            string hint = !running ? $"{LapTarget} 圈　对手 {rivals.Length} 辆　/　按 W 发车" : $"用时　{elapsed:0.00} 秒　·　按 Shift+R 重赛";
            GUI.Label(new Rect(card.x + 18, card.y + 58, 346, 24), hint, note);
        }
        GUI.matrix = matrix;
    }

    private static GUIStyle Style(int size, FontStyle weight, Color tint)
    {
        var style = new GUIStyle(GUI.skin.label) { font = SprintFacilityGui.Chinese, fontSize = size, fontStyle = weight };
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
