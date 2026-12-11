using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class SprintGarage : MonoBehaviour
{
    [SerializeField] private SprintCarDefinition[] garage;
    [SerializeField] private Camera view;
    [SerializeField] private Transform display;
    [SerializeField] private SprintGarageLift inspectionLift;

    private bool workshop;
    private bool tireWorkshop;
    private bool chassisWorkshop;
    private float suspensionTest;
    private bool inspectStrut;
    private Vector3[] restWheels;
    private Transform wheelGroup;
    private GameObject visual;
    private SprintGarageCar assembly;
    private SprintGarageExplodedView explodedView;
    private bool inspectionOpen;
    private float liftTarget, spreadTarget;
    private int inspectionGroup;
    private SprintAssemblyPart.Station serviceStation;
    private bool isolateService;
    private static readonly string[] InspectionGroups = {"全部总成","车身外板","轮组与悬挂","动力与底盘","座舱与内饰","玻璃"};
    private static readonly string[] ServiceLabels = {"前桥","后桥","制动","传动"};
    private int carIndex, signal;
    private float indicatorSince, steering;
    private bool brakeHeld, loading, cockpit;
    private SprintVehicleLighting.BeamMode lamps;
    private float yaw = 139f, pitch = 18f, distance = 5.65f;
    private float cabinYaw, cabinPitch = 12f;
    private Vector3 cameraFocus;
    private GUIStyle title, section, carName, description, button, detail;

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        int selected = SprintCarDefinition.SelectedIndex(garage);
        if (selected < 0)
        {
            enabled = false;
            return;
        }
        SelectCar(selected);
        SetExterior(139f,18f,5.65f);
    }

    private void SelectCar(int index)
    {
        carIndex = index;
        SprintCarDefinition.Select(carIndex);
        if (visual)
        {
            assembly.Dispose();
            visual.SetActive(false);
            Destroy(visual);
        }
        visual = Instantiate(garage[carIndex].model,display,false);
        SprintCarPaint.Apply(visual, garage[carIndex]);
        assembly = new SprintGarageCar(visual);
        explodedView = new SprintGarageExplodedView(visual.transform);
        serviceStation= SprintAssemblyPart.Station.None;
        isolateService=false;
        inspectStrut = false;
        suspensionTest = 0;
        wheelGroup = visual.transform.Find("WheelVisuals") ?? visual.transform.Find("Wheel visuals");
        restWheels = new Vector3[wheelGroup.childCount];
        for (int i = 0; i < restWheels.Length; i++) restWheels[i] = wheelGroup.GetChild(i).localPosition;
        steering = 0;
        signal = 0;
        brakeHeld = false;
        lamps = SprintVehicleLighting.BeamMode.Off;
        cameraFocus = new Vector3(0, assembly.BodyBounds.center.y, 0);
    }

    private void Update()
    {
        if (loading) return;
        var keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.f1Key.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame) Open(SprintTrackMenu.MenuScene);
            if (keys.tKey.wasPressedThisFrame) Open(SprintTrackMenu.ProvingGroundScene);
            int step = (keys.eKey.wasPressedThisFrame ? 1 : 0) - (keys.qKey.wasPressedThisFrame ? 1 : 0);
            if (step != 0)
            {
                int next = SprintCarDefinition.AvailableIndex(garage, carIndex + step, step);
                if (next >= 0 && next != carIndex) SelectCar(next);
            }
            if (keys.vKey.wasPressedThisFrame) assembly.ToggleWindow(0);
            if (keys.bKey.wasPressedThisFrame) assembly.ToggleWindow(1);
            if (keys.cKey.wasPressedThisFrame && spreadTarget <= .01f) SetCabin(!cockpit);
            if (keys.zKey.wasPressedThisFrame) Signal(-1);
            if (keys.xKey.wasPressedThisFrame) Signal(1);
            if (keys.hKey.wasPressedThisFrame) Signal(2);
            if (keys.lKey.wasPressedThisFrame) ToggleLowBeam();
            if (keys.kKey.wasPressedThisFrame) lamps = lamps == SprintVehicleLighting.BeamMode.High ?
                SprintVehicleLighting.BeamMode.Low : SprintVehicleLighting.BeamMode.High;
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 point = mouse.position.ReadValue();
            bool overControls = point.x > Screen.width - 334f * UiScale ||
                inspectionOpen && point.x < 270f * UiScale;
            if (mouse.rightButton.isPressed)
                Orbit(mouse.delta.ReadValue());
            if (!cockpit && !overControls)
                distance = Mathf.Clamp(distance - mouse.scroll.ReadValue().y * .0052f, inspectStrut ? .85f : 2.85f, 14f);
            if (!mouse.leftButton.isPressed) brakeHeld = false;
        }
        else brakeHeld = false;

        bool left = keys?.aKey.isPressed == true || keys?.leftArrowKey.isPressed == true;
        bool right = keys?.dKey.isPressed == true || keys?.rightArrowKey.isPressed == true;
        steering = Mathf.MoveTowards(steering, (right ? 1f : 0f) - (left ? 1f : 0f), Time.unscaledDeltaTime*5);
        bool brake = brakeHeld || keys?.sKey.isPressed == true || keys?.spaceKey.isPressed == true;
        bool flash = (Time.unscaledTime - indicatorSince) % .83f < .46f;
        assembly.Animate(Time.unscaledDeltaTime,brake,signal,flash,lamps,steering,keys?.wKey.isPressed == true);
        float dt = Time.unscaledDeltaTime;
        explodedView.Apply(Mathf.MoveTowards(explodedView.Lift,liftTarget,dt*1.6f),
            Mathf.MoveTowards(explodedView.Separation,spreadTarget,dt*1.9f),inspectionGroup,serviceStation);
        explodedView.Isolate(inspectionOpen&&isolateService&&spreadTarget>.01f?serviceStation:SprintAssemblyPart.Station.None);
        if (inspectionLift) inspectionLift.SetHeight(explodedView.Lift);
    }

    private void Orbit(Vector2 delta)
    {
        if (cockpit)
        {
            cabinYaw = Mathf.Clamp(cabinYaw+delta.x*.24f,-165,165);
            cabinPitch = Mathf.Clamp(cabinPitch-delta.y*.21f,-40,63);
        }
        else
        {
            yaw += delta.x*.29f;
            pitch = Mathf.Clamp(pitch+delta.y*.22f,liftTarget>.12f?-32f:-3f,76);
        }
    }

    private void LateUpdate()
    {
        if (cockpit)
        {
            view.fieldOfView = 77f;
            view.transform.SetPositionAndRotation(visual.transform.TransformPoint(assembly.CabinEye),
                display.rotation * Quaternion.Euler(cabinPitch,cabinYaw,0));
            return;
        }
        view.fieldOfView = 43f;
        Vector3 direction = Quaternion.Euler(pitch,yaw,0) * Vector3.back;
        Vector3 target = display.TransformPoint(cameraFocus + Vector3.up*explodedView.Lift);
        Vector3 position = target+display.TransformDirection(direction)*distance;
        position.y = Mathf.Max(position.y,display.position.y+.16f);
        view.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
        view.transform.position += view.transform.right * distance * .21f;
    }

    private void Signal(int side)
    {
        signal = signal == side ? 0 : side;
        indicatorSince = Time.unscaledTime;
    }

    private void ToggleLowBeam()
    {
        lamps = lamps == SprintVehicleLighting.BeamMode.Low ?
            SprintVehicleLighting.BeamMode.Off : SprintVehicleLighting.BeamMode.Low;
    }

    private void SetCabin(bool inside)
    {
        cockpit = inside;
        cabinYaw = 0f;
        cabinPitch = 12f;
    }

    private void SetExterior(float heading, float elevation, float zoom)
    {
        SetCabin(false);
        cameraFocus = new Vector3(0,assembly.BodyBounds.center.y,0);
        yaw = heading;
        pitch = elevation;
        distance = zoom;
    }

    private void TogglePanel(SprintGarageCar.Panel panel)
    {
        assembly.Toggle(panel);
        if (cockpit) return;
        if (!assembly.IsOpen(panel)) { SetExterior(yaw,pitch,5.65f); return; }
        if (panel == SprintGarageCar.Panel.Hood) { SetExterior(153,33,3.45f); cameraFocus = new Vector3(0,.76f,1.07f); }
        if (panel == SprintGarageCar.Panel.Hatch) { SetExterior(-21,22,3.25f); cameraFocus = new Vector3(0,.78f,-1.38f); }
        if (panel == SprintGarageCar.Panel.LeftDoor || panel == SprintGarageCar.Panel.LeftRear)
            SetExterior(66,23,5.9f);
        if (panel == SprintGarageCar.Panel.RightDoor || panel == SprintGarageCar.Panel.RightRear)
            SetExterior(-66,23,5.9f);
    }

    private float UiScale => Mathf.Min(Screen.width/1030f,Screen.height/690f);

    private void OnGUI()
    {
        if (assembly == null) return;
        if (title == null)
        {
            title = SprintFacilityGui.Label(34,Color.white,FontStyle.Bold);
            section = SprintFacilityGui.Label(12,SprintFacilityGui.Accent,FontStyle.Bold);
            carName = SprintFacilityGui.Label(23,Color.white,FontStyle.Bold);
            description = SprintFacilityGui.Label(13,SprintFacilityGui.Muted);
            description.wordWrap = true;
            button = SprintFacilityGui.Label(15,Color.white,FontStyle.Bold);
            detail = SprintFacilityGui.Label(15,SprintFacilityGui.Muted);
        }
        float scale = UiScale;
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1f));
        float x = width-326;
        float y = Mathf.Max(20f,(height-650)*.5f);
        SprintFacilityGui.Fill(new Rect(x-12,y,312,650),SprintFacilityGui.Panel);
        GUI.Label(new Rect(26,20,405,52),"我的车库",title);
        DrawInspection();
        if (inspectionOpen) explodedView.DrawLabels(view,inspectionGroup,serviceStation,scale,description);
        GUI.Label(new Rect(x,y+12,286,25),$"车辆　{carIndex+1:00} / {garage.Length:00}",section);
        var car = garage[carIndex];
        GUI.Label(new Rect(x,y+37,286,33),car.displayName,carName);
        GUI.Label(new Rect(x,y+74,286,41),car.character,description);
        GUI.Label(new Rect(x,y+114,286,24),$"{car.mass:0} kg   /   {car.topSpeedKph:0} km/h 目标极速",detail);
        if (Control(x,y+145,138,"‹ 上一辆 [Q]")) SelectCar(carIndex-1);
        if (Control(x+146,y+145,138,"下一辆 [E] ›")) SelectCar(carIndex+1);

        if (Control(x,y+503,284,workshop ? "返回车身与灯光" : "性能参数、车漆与悬挂"))
        {
            workshop = !workshop;
            if (!workshop) tireWorkshop = chassisWorkshop = false;
            if (!workshop && inspectStrut) ToggleStrutInspection();
        }
        if (workshop)
        {
            if (chassisWorkshop) DrawChassisWorkshop(x,y,car);
            else if (tireWorkshop) DrawTireWorkshop(x,y,car);
            else DrawWorkshop(x,y,car);
            if (Control(x,y+618,138,tireWorkshop ? "性能与车漆" : "更换轮胎",tireWorkshop))
            {
                chassisWorkshop = false;
                tireWorkshop = !tireWorkshop;
            }
            if (Control(x+146,y+618,138,chassisWorkshop ? "性能与车漆" : "底盘调校",chassisWorkshop))
            {
                tireWorkshop = false;
                chassisWorkshop = !chassisWorkshop;
            }
        }
        else {
        GUI.Label(new Rect(x,y+190,286,23),"车身与座舱",section);
        PanelButton(x,y+215,"左车门",SprintGarageCar.Panel.LeftDoor);
        PanelButton(x+146,y+215,"右车门",SprintGarageCar.Panel.RightDoor);
        PanelButton(x,y+250,car.electricDrive ? "前备箱盖" : "发动机盖",SprintGarageCar.Panel.Hood);
        PanelButton(x+146,y+250,"后备箱盖",SprintGarageCar.Panel.Hatch);
        bool rearDoors = assembly.Has(SprintGarageCar.Panel.LeftRear);
        if (rearDoors)
        {
            PanelButton(x,y+285,"左后门",SprintGarageCar.Panel.LeftRear);
            PanelButton(x+146,y+285,"右后门",SprintGarageCar.Panel.RightRear);
        }
        else
        {
            if (Control(x,y+285,138,"车头视角")) SetExterior(139,18,5.65f);
            if (Control(x+146,y+285,138,"车尾视角")) SetExterior(-28,13,5.65f);
        }
        if (assembly.HasWindow(0) && Control(x,y+618,138,"左车窗 [V]", assembly.WindowLowered(0))) assembly.ToggleWindow(0);
        if (assembly.HasWindow(1) && Control(x+146,y+618,138,"右车窗 [B]", assembly.WindowLowered(1))) assembly.ToggleWindow(1);
        if (spreadTarget <= .01f && Control(x,y+323,284,cockpit ? "返回车外 [C]" : "进入座舱 [C]",cockpit)) SetCabin(!cockpit);

        GUI.Label(new Rect(x,y+371,286,23),"灯光与转向",section);
        var brakeRect = new Rect(x,y+395,138,29);
        bool pedal = brakeHeld || Keyboard.current?.sKey.isPressed == true || Keyboard.current?.spaceKey.isPressed == true;
        SprintFacilityGui.Fill(brakeRect,pedal ? SprintFacilityGui.Active : SprintFacilityGui.Row);
        GUI.Label(new Rect(x+10,y+396,128,27),"踩住刹车 [S]",button);
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
            brakeRect.Contains(Event.current.mousePosition))
        {
            brakeHeld = true;
            SetExterior(-25,13,5.75f);
            Event.current.Use();
        }
        string lampLabel = lamps == SprintVehicleLighting.BeamMode.High ? "远光灯 [K]" : "近光灯 [L]";
        if (Control(x+146,y+395,138,lampLabel,lamps != SprintVehicleLighting.BeamMode.Off)) ToggleLowBeam();
        if (Control(x,y+430,138,"左转向灯 [Z]",signal==-1)) Signal(-1);
        if (Control(x+146,y+430,138,"右转向灯 [X]",signal==1)) Signal(1);
        if (Control(x,y+465,138,"双闪 [H]",signal==2)) Signal(2);
        GUI.Label(new Rect(x+149,y+468,135,28),"转向 A / D",detail);

        }
        if (Control(x,y+545,284,"进入试验场 [T]")) Open(SprintTrackMenu.ProvingGroundScene);
        if (Control(x,y+583,284,"返回主菜单 [F1]")) Open(SprintTrackMenu.MenuScene);
        var hint = new Rect(24,height-52,Mathf.Min(x-35,455),31);
        SprintFacilityGui.Fill(hint,SprintFacilityGui.Panel);
        GUI.Label(new Rect(hint.x+10,hint.y+4,hint.width-15,25),
            cockpit ? "按住右键环视　·　W / S 踏板" : "按住右键环绕　·　滚轮缩放",detail);
        GUI.matrix = previous;
    }

    private void OnDestroy() => assembly?.Dispose();

    private void DrawInspection()
    {
        if (Control(26,76,242,"举升与爆炸视图",inspectionOpen))
            inspectionOpen = !inspectionOpen;
        if (!inspectionOpen) return;

        SprintFacilityGui.Fill(new Rect(26,113,242,explodedView.HasServiceStations?434f:356f),SprintFacilityGui.Panel);
        if (Control(38,125,218,liftTarget > .01f ? "降下举升台" : "举升车辆",liftTarget > .01f))
        {
            liftTarget = liftTarget > .01f ? 0f : 1.64f;
            SetExterior(139f,liftTarget>.01f?-12f:18f,spreadTarget>.01f?8.4f:5.9f);
        }
        GUI.Label(new Rect(40,158,212,23),$"举升高度  {explodedView.Lift:0.00} m",description);
        if (Control(38,186,218,spreadTarget > .01f ? "恢复装配" : "打开爆炸视图",spreadTarget > .01f))
        {
            spreadTarget = spreadTarget > .01f ? 0f : 1f;
            SetExterior(139f,spreadTarget>.01f?28f:18f,spreadTarget>.01f?8.4f:5.9f);
        }
        GUI.Label(new Rect(40,220,212,21),"分解距离",section);
        float spread = GUI.HorizontalSlider(new Rect(40,245,212,20),spreadTarget,0f,1f);
        if (spread != spreadTarget)
        {
            if (spreadTarget <= .01f && spread > .01f) SetExterior(139f,28f,8.4f);
            spreadTarget = spread;
        }
        for (int i=0;i<InspectionGroups.Length;i++)
        {
            if (Control(38+i%2*111,275+i/2*35,107,InspectionGroups[i],inspectionGroup==i))
            {
                inspectionGroup = i;
                serviceStation=SprintAssemblyPart.Station.None;
                if (spreadTarget <= .01f)
                {
                    spreadTarget = 1f;
                    SetExterior(139f,28f,8.4f);
                }
            }
        }
        if(explodedView.HasServiceStations)
        {
            GUI.Label(new Rect(40,384,209,21),"宝马 1M 维修分解",section);
            for(int i=0;i<ServiceLabels.Length;i++)
            {
                var station=(SprintAssemblyPart.Station)(1<<i);
                if(!Control(38+i*55,409,51,ServiceLabels[i],serviceStation==station)) continue;
                serviceStation=station;
                spreadTarget=1f;
                liftTarget=Mathf.Max(liftTarget,1.40f);
                SetExterior(i==1?-42f:i==2?102f:138f,i<2?-8f:12f,i<2?5.9f:7.6f);
                if(i<2)cameraFocus=new Vector3(0f,.45f,i==0?1.21f:-1.13f);
            }
            if(serviceStation!=SprintAssemblyPart.Station.None &&
                Control(38,445,218,isolateService?"显示车身":"仅看选中总成",isolateService))
                isolateService=!isolateService;
        }
        GUI.Label(new Rect(40,explodedView.HasServiceStations?488f:386f,210,50),
            "拖动滑条查看拆装阶段。右键环视，滚轮缩放。",description);
    }

    private void DrawWorkshop(float x, float y, SprintCarDefinition car)
    {
        string output = car.electricDrive
            ? $"{car.ratedPowerKw:0} kW / {car.ratedPowerKw / .7457f:0} hp 合计峰值\n固定减速比 {car.finalDrive:0.00} · 扭矩为仿真标定\n"
            : $"{car.peakTorqueNm:0} Nm @ {car.torqueStartRpm:0}–{car.torqueEndRpm:0} rpm\n{car.ratedPowerKw:0} kW / {car.ratedPowerKw * 1.35962f:0} PS @ {car.ratedPowerRpm:0} rpm\n";
        string specs = $"{car.gearRatios.Length} 个前进挡    •    {car.mass:0} kg\n" +
            output +
            $"当前轮胎    {SprintTireCompound.For(car).Name}\n" +
            $"悬挂频率（前 / 后）    {car.SpringFrequency(true):0.00} / {car.SpringFrequency(false):0.00} Hz\n" +
            $"动力分配（前 / 后）    {car.frontDrive:P0} / {1-car.frontDrive:P0}";
        GUI.Label(new Rect(x,y+182,288,110),specs,description);
        int selection = SprintCarPaint.Selection(car);
        int count = SprintCarPaint.Colours.Length;
        int finish = selection < 0 ? 0 : selection / count;
        int colour = selection < 0 ? 0 : selection % count;
        for (int i = 0; i < SprintCarPaint.Finishes.Length; i++)
        {
            if (SprintFacilityGui.Button(new Rect(x + i * 72, y + 297, 69, 25),
                    SprintCarPaint.Finishes[i], description, i == finish))
                SprintCarPaint.Choose(visual, car, i * count + colour);
        }
        for (int i = 0; i < count; i++)
        {
            var rect = new Rect(x + i % 5 * 57, y + 328 + i / 5 * 21, 52, 17);
            bool active = selection >= 0 && colour == i;
            SprintFacilityGui.Fill(rect, active || rect.Contains(Event.current.mousePosition) ? Color.white : SprintFacilityGui.Row);
            SprintFacilityGui.Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), SprintCarPaint.Palette[i]);
            if (GUI.Button(rect, new GUIContent("", SprintCarPaint.Colours[i]), GUIStyle.none))
                SprintCarPaint.Choose(visual, car, finish * count + i);
        }
        if (SprintFacilityGui.Button(new Rect(x, y + 392, 284, 22),
                selection < 0 ? "原厂车漆" : SprintCarPaint.Colours[colour] + "　·　恢复原厂车漆",
                description, selection < 0))
            SprintCarPaint.Choose(visual, car, -1);
        GUI.Label(new Rect(x,y+418,285,24),"悬挂行程预览",section);
        float travel = GUI.HorizontalSlider(new Rect(x+4,y+442,276,22),suspensionTest,-1f,1f);
        if (Control(x,y+465,138,"恢复标准车高")) travel = 0;
        if (visual.GetComponentInChildren<SprintStrut>() && Control(x+146,y+465,138,"查看减振支柱",inspectStrut))
        {
            ToggleStrutInspection();
        }
        if (travel != suspensionTest)
        {
            suspensionTest = travel;
            for (int i = 0; i < restWheels.Length; i++)
                wheelGroup.GetChild(i).localPosition = restWheels[i]+Vector3.up*travel*(i<2 ? .16f : .17f);
        }
    }

    private void DrawTireWorkshop(float x,float y,SprintCarDefinition car)
    {
        GUI.Label(new Rect(x,y+187,284,24),"为此车型更换四条轮胎",section);
        int selected = SprintTireCompound.Selection(car);
        for (int i=0;i<SprintTireCompound.Options.Length;i++)
        {
            var tire = SprintTireCompound.Options[i];
            float row = y+220+i*64;
            if (Control(x,row,284,tire.Name,selected==i))
                SprintTireCompound.Select(car,i);
            GUI.Label(new Rect(x+7,row+32,277,29),
                $"抓地倍率  沥青 {tire.DryFriction:0.00}  碎石 {tire.GravelFriction:0.00}  泥地 {tire.SoilFriction:0.00}",description);
        }
        GUI.Label(new Rect(x,y+418,284,24),"制动与轮胎规格",section);
        GUI.Label(new Rect(x,y+443,284,50),$"单轮制动扭矩（前 / 后） {car.BrakeTorque(true):0} / {car.BrakeTorque(false):0} N·m\n"+
            $"原装轮胎半径 {car.frontWheelRadius*1000f:0} / {car.rearWheelRadius*1000f:0} mm",description);
    }

    private void DrawChassisWorkshop(float x, float y, SprintCarDefinition car)
    {
        GUI.Label(new Rect(x,y+182,284,24),"底盘调校",section);
        var current = SprintChassisSetup.Load(car);
        float front = SetupSlider(x,y+208,"前弹簧刚度",current.FrontSpring,.80f,1.20f);
        float rear = SetupSlider(x,y+260,"后弹簧刚度",current.RearSpring,.80f,1.20f);
        float brake = SetupSlider(x,y+312,"制动油压",current.BrakePressure,.75f,1.10f);
        float steering = SetupSlider(x,y+364,"方向盘输入速度",current.SteeringRate,.70f,1.20f);
        if (front != current.FrontSpring || rear != current.RearSpring || brake != current.BrakePressure || steering != current.SteeringRate)
            new SprintChassisSetup(front,rear,brake,steering).Save(car);
        if (Control(x,y+424,284,"恢复默认调校")) SprintChassisSetup.Standard.Save(car);
        GUI.Label(new Rect(x,y+459,284,39),"按车型保存，进入赛道或试验场生效。",description);
    }

    private float SetupSlider(float x, float y, string label, float value, float min, float max)
    {
        GUI.Label(new Rect(x,y,284,21),$"{label}　{value * 100f:0}%",detail);
        float next = GUI.HorizontalSlider(new Rect(x+4,y+25,276,17),value,min,max);
        return Mathf.Round(next * 100f) / 100f;
    }

    private void ToggleStrutInspection()
    {
        inspectStrut = !inspectStrut;
        foreach (var r in wheelGroup.GetChild(0).GetComponentsInChildren<Renderer>()) r.forceRenderingOff = inspectStrut;
        SetExterior(inspectStrut ? 91 : 139,inspectStrut ? 4 : 18,inspectStrut ? 1.55f : 5.65f);
        if (inspectStrut) cameraFocus = restWheels[0] + Vector3.up * .12f;
    }

    private bool Control(float x, float y, float width, string label, bool on = false) =>
        SprintFacilityGui.Button(new Rect(x,y,width,29),label,button,on);

    private void PanelButton(float x, float y, string name, SprintGarageCar.Panel panel)
    {
        if (assembly.Has(panel) && Control(x,y,138,name,assembly.IsOpen(panel))) TogglePanel(panel);
    }

    private void Open(string scene)
    {
        if (loading) return;
        loading = true;
        SceneManager.LoadSceneAsync(scene);
    }

}
