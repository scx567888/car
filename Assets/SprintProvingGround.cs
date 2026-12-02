using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class SprintProvingGround : MonoBehaviour
{
    [System.Serializable]
    private struct Station
    {
        public string label;
        public string note;
        public Transform start;
    }

    [SerializeField] private SprintVehicle car;
    [SerializeField] private SprintOrbitCamera chase;
    [SerializeField] private Station[] stations;
    [SerializeField] private SprintBreakable[] breakables;
    [SerializeField] private TrailRenderer[] skidTrails;

    private SprintVehicleDamage damage;
    private int station;
    private bool throttle, brake, loading, timing;
    private float steering, recovery, peakSpeed, zeroToHundred, elapsed, lateralPeak, brakingDistance, brakeStartSpeed;
    private bool brakingRun;
    private Vector3 previousPosition;
    private GUIStyle title, badge, copy, button;
    private SprintDrivingHud drivingHud;
    private Vector2 stationScroll;

    private void Start()
    {
        SprintFacilityGui.SetSignFont();
        damage = car.GetComponent<SprintVehicleDamage>();
        MoveToStation(0);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        if (loading) return;
        if (Mouse.current?.rightButton.wasPressedThisFrame == true) chase.CaptureCursor();
        var keys = Keyboard.current;
        if (car.Lights) car.Lights.ReadDrivingControls(keys);
        throttle = keys?.wKey.isPressed == true;
        brake = keys?.sKey.isPressed == true;
        bool left = keys?.aKey.isPressed == true;
        bool right = keys?.dKey.isPressed == true;
        steering = (right ? 1 : 0) - (left ? 1 : 0);
        recovery = (keys?.rightArrowKey.isPressed == true ? 1 : 0) - (keys?.leftArrowKey.isPressed == true ? 1 : 0);
        if (keys == null) return;
        if (keys.f1Key.wasPressedThisFrame) Open(SprintTrackMenu.MenuScene);
        if (keys.gKey.wasPressedThisFrame) Open(SprintTrackMenu.GarageScene);
        if (keys.rKey.wasPressedThisFrame)
        {
            if (keys.shiftKey.isPressed)
                foreach (var prop in breakables) prop.Restore();
            else
                Repair();
        }
        if (keys.backspaceKey.wasPressedThisFrame) MoveToStation(station);
        if (keys.mKey.wasPressedThisFrame) SwitchChassis();
        if (keys.tabKey.wasPressedThisFrame) MoveToStation((station + 1) % stations.Length);
        for (int i = 0; i < Mathf.Min(9,stations.Length); i++)
            if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) MoveToStation(i);
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        float speed = car.Speed*3.6f;
        car.RollAssist(recovery);
        car.Drive(dt,throttle,brake,steering);
        Vector3 current = car.Body.position;
        peakSpeed = Mathf.Max(peakSpeed,speed);
        lateralPeak = Mathf.Max(lateralPeak, Mathf.Abs(car.LocalAcceleration.x) / 9.81f);
        if (throttle && speed < 3.5f && !timing && zeroToHundred <= 0)
        {
            timing = true;
            elapsed = 0;
        }
        if (timing)
        {
            elapsed += dt;
            if (speed >= 100f) { zeroToHundred = elapsed; timing = false; }
            else if (speed < 3.5f && !throttle) timing = false;
        }

        if (brake && !brakingRun && speed >= 25f && !car.ReverseEngaged)
        {
            brakingRun = true;
            brakeStartSpeed = speed;
            brakingDistance = 0f;
            previousPosition = current;
        }
        if (brakingRun)
        {
            brakingDistance += Vector3.ProjectOnPlane(current - previousPosition,Vector3.up).magnitude;
            if (!brake || speed < 1.5f) brakingRun = false;
        }
        previousPosition = current;

        if (skidTrails != null)
        {
            for (int i = 0; i < skidTrails.Length; i++)
            {
                var trail = skidTrails[i];
                if (!trail) continue;
                bool grounded = car.TryGetRearGround(i,out var hit);
                trail.emitting = grounded && speed > 16f && car.TireSlip > .29f;
                if (grounded) trail.transform.position = hit.point+hit.normal*.026f;
            }
        }

        if (current.y < -25f || current.x < -485f || current.x > 1450f || Mathf.Abs(current.z) > 710f)
            MoveToStation(station);
    }

    private void LateUpdate() => chase.Follow(false);

    private void SwitchChassis()
    {
        if(car.ToggleMechanicalChassis()) MoveToStation(station);
    }

    private void MoveToStation(int index)
    {
        station = index;
        Transform start = stations[index].start;
        car.ResetPose(start.position, start.rotation);
        previousPosition = start.position;
        peakSpeed = lateralPeak = zeroToHundred = brakingDistance = brakeStartSpeed = 0f;
        timing = brakingRun = false;
        if (skidTrails != null)
            foreach (var trail in skidTrails)
                if (trail) { trail.emitting = false; trail.Clear(); }
        chase.ResetView();
    }

    private void Repair()
    {
        car.RepairDamage();
    }

    private void Open(string scene)
    {
        if (loading) return;
        loading = true;
        SceneManager.LoadSceneAsync(scene);
    }

    private void OnGUI()
    {
        if (title == null)
        {
            title = SprintFacilityGui.Label(25,Color.white,FontStyle.Bold);
            badge = SprintFacilityGui.Label(13,SprintFacilityGui.Accent,FontStyle.Bold);
            copy = SprintFacilityGui.Label(14,SprintFacilityGui.Muted);
            button = SprintFacilityGui.Label(14,Color.white);
        }

        float scale = Mathf.Min(Screen.width/1040f, Screen.height/670f);
        var previous = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1f));
        float width = Screen.width/scale;
        float height = Screen.height/scale;
        if (drivingHud == null)
        {
            drivingHud = new SprintDrivingHud();
            var points = new Vector3[stations.Length];
            for (int i=0;i<stations.Length;i++) points[i]=stations[i].start.position;
            drivingHud.SetRoute(points);
        }
        SprintFacilityGui.Fill(new Rect(22,22,286,550),SprintFacilityGui.Panel);
        GUI.Label(new Rect(34,28,252,36),"车辆试验场",title);
        GUI.Label(new Rect(38,66,250,24),stations[station].label,badge);
        Rect map = new(34,91,261,125);
        drivingHud.Map(map,false);
        for (int i=0;i<stations.Length;i++)
            drivingHud.Marker(map,stations[i].start.position,i==station?SprintDrivingHud.Player:SprintDrivingHud.Opponent,(i+1).ToString());
        drivingHud.Marker(map,car.Body.position,Color.white);
        string run = zeroToHundred > 0 ? $"{zeroToHundred:0.00} s" : timing ? $"{elapsed:0.00} s…" : "—";
        GUI.Label(new Rect(38,222,251,22),$"0–100 km/h  {run}   ·   横向 {lateralPeak:0.0} g",copy);
        GUI.Label(new Rect(38,244,251,22),$"最高 {peakSpeed:0} km/h  ·  制动 {brakingDistance:0.0} m",copy);
        GUI.Label(new Rect(38,266,251,22),
            $"冲击 Δv {damage.LastImpactDeltaSpeed*3.6f:0} km/h  ·  座舱侵入 {damage.CabinIntrusion*1000f:0} mm",copy);
        GUI.Label(new Rect(38,287,251,22),"测试站  /  Tab 切换",badge);
        stationScroll = GUI.BeginScrollView(new Rect(34,313,260,210),stationScroll,new Rect(0,0,239,stations.Length*27));
        for (int i=0;i<stations.Length;i++)
            if (SprintFacilityGui.Button(new Rect(0,i*27,235,24),$"{i+1:D2}   {stations[i].label}",button,i==station))
                MoveToStation(i);
        GUI.EndScrollView();
        if (SprintFacilityGui.Button(new Rect(34,531,261,26),"原地修车 [R]",button)) Repair();
        drivingHud.DrawTelemetry(width-296,22,car);
        if (car.CanUseMechanicalChassis && SprintFacilityGui.Button(new Rect(width-296,276,274,28),
                car.UsesMechanicalChassis?"机械底盘实验中 · 切回 [M]":"启用机械底盘实验 [M]",button,car.UsesMechanicalChassis))
            SwitchChassis();
        if (car.UsesMechanicalChassis)
        {
            SprintFacilityGui.Fill(new Rect(width-296,309,274,43),SprintFacilityGui.Panel);
            var torque = car.MechanicalRearTorque;
            GUI.Label(new Rect(width-288,314,259,37), torque.HasValue ?
                $"后轮扭矩  左 {torque.Value.x:0} / 右 {torque.Value.y:0} N·m" : "实体轮组与可断裂关节",copy);
        }

        float footWidth = Mathf.Min(width-42,900);
        SprintFacilityGui.Fill(new Rect(22,height-91,footWidth,70),SprintFacilityGui.Panel);
        GUI.Label(new Rect(33,height-88,footWidth-20,22),stations[station].note,badge);
        GUI.Label(new Rect(33,height-66,footWidth-20,22),
            "W 油门　S 刹车 / 停稳长按倒挡　A/D 转向　←/→ 翻正　V 镜头　滚轮缩放　退格复位　R 修车　G 车库　F1 菜单",copy);
        GUI.Label(new Rect(33,height-45,footWidth-20,22),
            "Z / X 转向灯　H 双闪　L 近光 / 关闭　K 远近光　Shift+R 重摆障碍",copy);
        GUI.matrix = previous;
    }
}
