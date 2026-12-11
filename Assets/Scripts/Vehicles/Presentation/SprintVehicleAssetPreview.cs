using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class SprintVehicleAssetPreview : MonoBehaviour
{
    [SerializeField] private SprintVehicleAssetRig vehicle;
    [SerializeField] private Camera view;
    [SerializeField] private GameObject defaultPrefab;

    private struct ModelChoice
    {
        public string Name, Path;
        public bool IsV3;
    }

    private readonly List<ModelChoice> models = new();
    private readonly Transform[] legacyWheels = new Transform[4];
    private readonly Transform[] handleAssemblies = new Transform[4];
    private readonly Quaternion[] legacyWheelRest = new Quaternion[4];
    private readonly Vector3[] legacyWheelPosition = new Vector3[4];
    private static readonly string[] Corners = { "FL", "FR", "RL", "RR" };
    private static readonly string[] CornerLabels = { "左前", "右前", "左后", "右后" };
    private static readonly string[] Pages = { "轮端", "开合", "灯光", "座舱", "车型" };
    private GameObject displayed, defaultModel;
    private SprintVehicleAssetRig rig;
    private int selected, selectedWheel = -1, tab = 1;
    private Vector2 scroll;
    private bool panelsVisible = true;
    private Vector3 focus;
    private float yaw = -40, pitch = 15, distance = 6, modelSize = 4;
    private float steering, roll, jounce, wiperClock;
    private float brake, accelerator, mirror, seatL, seatR, sideMirrorL, sideMirrorR;
    private bool spinning, wipe, rearWipe, headlights, highBeam, runLights, hazards, left, right, reverse, rearFog;
    private string status;
    private Font uiFont;
    private GUISkin previewSkin;
    private GUIStyle panelPadding, titleStyle, sectionStyle, hintStyle;
    private readonly List<Texture2D> uiSwatches = new();

    private void Start()
    {
        defaultModel = vehicle ? vehicle.gameObject : null;
        BuildList();
        BindModel(defaultModel);
        FocusBody();
        uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Arial" }, 14);
    }

    private void OnDestroy()
    {
        if (previewSkin) Destroy(previewSkin);
        if (uiFont) Destroy(uiFont);
        foreach (var swatch in uiSwatches) Destroy(swatch);
    }

    private void BuildList()
    {
        models.Add(new ModelChoice { Name = defaultModel ? defaultModel.name : "样板", IsV3 = vehicle });
#if UNITY_EDITOR
        var names = new HashSet<string>(StringComparer.Ordinal);
        string defaultPath = defaultPrefab ? UnityEditor.AssetDatabase.GetAssetPath(defaultPrefab)
            : UnityEditor.PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(defaultModel);
        if(!string.IsNullOrEmpty(defaultPath))
        {
            names.Add(defaultPath);
            models[0] = new ModelChoice
            {
                Name = PreviewName(defaultPath), Path = defaultPath, IsV3 = vehicle
            };
        }
        var canonicalNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game/Vehicles" }))
            canonicalNames.Add(Path.GetFileNameWithoutExtension(UnityEditor.AssetDatabase.GUIDToAssetPath(id)));
        foreach (string id in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Vehicles" }))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(id);
            if (!path.EndsWith("/Unity/Vehicle.prefab", StringComparison.Ordinal)) continue;
            string name = PreviewName(path);
            canonicalNames.Add(name);
            if (names.Add(path)) models.Add(new ModelChoice { Name = name, Path = path, IsV3 = true });
        }
        foreach (string id in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game/Vehicles", "Assets/Content/Vehicles" }))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(id);
            bool v3 = path.StartsWith("Assets/Game/Vehicles/", StringComparison.Ordinal);
            string name = Path.GetFileNameWithoutExtension(path);
            if ((!v3 && (!path.Contains("/预制体/") || canonicalNames.Contains(name))) || !names.Add(path) ||
                models.Exists(choice => choice.Name == name)) continue;
            models.Add(new ModelChoice
            {
                Name = name, Path = path, IsV3 = v3
            });
        }
        models.Sort(1, models.Count - 1, Comparer<ModelChoice>.Create((a,b)=>string.CompareOrdinal(a.Name,b.Name)));
#endif
    }

    private static string PreviewName(string path) =>
        path.EndsWith("/Unity/Vehicle.prefab", StringComparison.Ordinal)
            ? Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)))
            : Path.GetFileNameWithoutExtension(path);

    public void SelectModel(int index)
    {
        if (index < 0 || index >= models.Count || selected == index) return;
        GameObject next = index == 0 ? defaultModel : null;
#if UNITY_EDITOR
        if (index != 0)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(models[index].Path);
            if (prefab) next = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        }
#endif
        if (!next)
        {
            status = "无法加载该车型。";
            return;
        }
        if (displayed)
        {
            displayed.SetActive(false);
            if (displayed != defaultModel) Destroy(displayed);
        }
        next.SetActive(true);
        selected=index;
        BindModel(next);
        FocusBody();
    }

    private void BindModel(GameObject next)
    {
        displayed=next;
        rig=next ? next.GetComponentInChildren<SprintVehicleAssetRig>() : null;
        if (rig) rig.ResetMotions();
        var modelNodes = rig ? rig.GetComponentsInChildren<Transform>(true) : Array.Empty<Transform>();
        for (int i = 0; i < Corners.Length; i++)
        {
            string corner = Corners[i];
            handleAssemblies[i] = Array.Find(modelNodes, node =>
                node.name == "Door_" + corner + "_ExteriorHandle" || node.name == "DoorHandleOuterAssembly_" + corner);
            if (handleAssemblies[i]) handleAssemblies[i].gameObject.SetActive(true);
        }
        Array.Clear(legacyWheels,0,legacyWheels.Length);
        if (next && !rig)
        {
            var group=Array.Find(next.GetComponentsInChildren<Transform>(true),node=>node.name=="Wheel visuals");
            for (int i=0;group && i<Corners.Length;i++)
            {
                var wheel=group.Find("Wheel_"+Corners[i]);
                if (!wheel && i<group.childCount) wheel=group.GetChild(i);
                legacyWheels[i]=wheel;
                if (!wheel) continue;
                legacyWheelRest[i]=wheel.localRotation;
                legacyWheelPosition[i]=wheel.localPosition;
            }
        }
        steering=roll=jounce=wiperClock=brake=accelerator=mirror=seatL=seatR=sideMirrorL=sideMirrorR=0f;
        selectedWheel=-1;
        spinning=wipe=rearWipe=headlights=highBeam=runLights=hazards=left=right=reverse=rearFog=false;
        status = rig ? "车辆绑定已读取" : "仅可预览外观和轮组。";
    }

    private void Update()
    {
        if (!displayed) return;
        var keys=Keyboard.current;
        if (keys != null)
        {
            if (keys.pageDownKey.wasPressedThisFrame) SelectModel((selected+1)%models.Count);
            if (keys.pageUpKey.wasPressedThisFrame) SelectModel((selected+models.Count-1)%models.Count);
            if (keys.digit1Key.wasPressedThisFrame) Toggle("Door_FL","Open");
            if (keys.digit2Key.wasPressedThisFrame) Toggle("Door_FR","Open");
            if (keys.digit3Key.wasPressedThisFrame) Toggle("Door_RL","Open");
            if (keys.digit4Key.wasPressedThisFrame) Toggle("Door_RR","Open");
            if (keys.spaceKey.wasPressedThisFrame) spinning=!spinning;
            if (keys.lKey.wasPressedThisFrame && (HasLamp("LowBeam")||HasLamp("RearPosition"))) headlights=!headlights;
            if (keys.hKey.wasPressedThisFrame && HasIndicators()) hazards=!hazards;
            if (keys.cKey.wasPressedThisFrame) { yaw+=180; UpdateCamera(); }
        }

        float steer=steering;
        if (keys?.leftArrowKey.isPressed == true) steer=-1;
        if (keys?.rightArrowKey.isPressed == true) steer=1;
        float brakePedal=keys?.bKey.isPressed == true ? 1 : brake;
        if (spinning) roll=Mathf.Repeat(roll+90f*Time.deltaTime,360f);
        if (wipe||rearWipe) wiperClock=Mathf.Repeat(wiperClock+Time.deltaTime,.95f);
        if (rig)
        {
            float sweep=Mathf.Sin(wiperClock/.95f*Mathf.PI);
            rig.Actuate("FrontWiper_L","Wipe",wipe?sweep:0f);
            rig.Actuate("FrontWiper_R","Wipe",wipe?sweep:0f);
            rig.Actuate("RearWiper","Wipe",rearWipe?sweep:0f);
            // A right turn is clockwise from the driver seat around the forward-facing wheel axis.
            rig.SetMotion("SteeringWheel","Steer",-steer);
            rig.Actuate("BrakePedal","Press",brakePedal);
            rig.Actuate("AcceleratorPedal","Press",accelerator);
            rig.SetMotion("InteriorMirror","Adjust",mirror);
            rig.SetMotion("MirrorGlass_L","Adjust",sideMirrorL);
            rig.SetMotion("MirrorGlass_R","Adjust",sideMirrorR);
            rig.SetMotion("Seat_R1L","Slide",seatL);
            rig.SetMotion("Seat_R1R","Slide",seatR);
            rig.StepHinges(Time.deltaTime);
            bool pulse=Mathf.Repeat(Time.unscaledTime,.84f)<.44f;
            var beam=highBeam ? SprintVehicleLighting.BeamMode.High : headlights ? SprintVehicleLighting.BeamMode.Low : SprintVehicleLighting.BeamMode.Off;
            rig.SetLamps(beam,brakePedal>.02f,reverse,pulse&&(hazards||left),pulse&&(hazards||right),runLights,rearFog);
        }
        for (int i=0;i<Corners.Length;i++)
        {
            float spin=selectedWheel<0||selectedWheel==i?roll:0f;
            float travel=selectedWheel<0||selectedWheel==i?jounce:0f;
            float angle=i<2?steer*31f:0f;
            if (rig) rig.PoseWheel(i,angle,spin,travel);
            else if (legacyWheels[i])
            {
                legacyWheels[i].SetLocalPositionAndRotation(legacyWheelPosition[i]+Vector3.up*travel,
                    Quaternion.AngleAxis(angle,Vector3.up)*Quaternion.AngleAxis(spin,Vector3.right)*legacyWheelRest[i]);
            }
        }
        ReadMouse();
    }

    private const float Margin = 12f;
    private Rect NavigationPanel => new(Margin, Margin, Mathf.Min(190f, Screen.width * .25f), Screen.height - 2 * Margin);
    private Rect ControlsPanel
    {
        get
        {
            float width = Mathf.Min(376f, Screen.width * .44f);
            return new Rect(Screen.width - width - Margin, Margin, width, Screen.height - 2 * Margin);
        }
    }
    private Rect ShowPanelButton => new(Margin, Margin, 112f, 30f);

    private int dragMode;
    private void ReadMouse()
    {
        var mouse=Mouse.current;
        if (mouse==null || !view) return;
        var position=mouse.position.ReadValue();
        var pointer = new Vector2(position.x, Screen.height - position.y);
        bool overPanel = panelsVisible
            ? NavigationPanel.Contains(pointer) || ControlsPanel.Contains(pointer)
            : ShowPanelButton.Contains(pointer);
        if (mouse.leftButton.wasPressedThisFrame && !overPanel) dragMode=1;
        if ((mouse.rightButton.wasPressedThisFrame||mouse.middleButton.wasPressedThisFrame) && !overPanel) dragMode=2;
        if (dragMode==1 && !mouse.leftButton.isPressed || dragMode==2&&!mouse.rightButton.isPressed&&!mouse.middleButton.isPressed) dragMode=0;
        Vector2 delta=mouse.delta.ReadValue();
        if (dragMode==1)
        {
            yaw+=delta.x*.3f;
            pitch=Mathf.Clamp(pitch-delta.y*.28f,-72f,88f);
        }
        if (dragMode==2)
        {
            float scale=distance*.0017f;
            focus-=scale*(view.transform.right*delta.x+view.transform.up*delta.y);
        }
        float scrollWheel=overPanel?0:mouse.scroll.ReadValue().y;
        if (scrollWheel != 0f)
        {
            bool rawWindowsWheel = (Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer)
                && InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange;
            float notches = rawWindowsWheel ? scrollWheel / 120f : scrollWheel;
            float zoom = Mathf.Pow(.72f, Mathf.Clamp(notches, -4f, 4f));
            distance = Mathf.Clamp(distance * zoom, .10f, modelSize * 6f);
        }
        UpdateCamera();
    }

    private void FocusBody()
    {
        if (!displayed) return;
        var renderers=displayed.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        var bounds=renderers[0].bounds;
        foreach(var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        focus=bounds.center;
        modelSize=Mathf.Max(1,Mathf.Max(bounds.size.x,bounds.size.z));
        float available = panelsVisible ? (ControlsPanel.xMin - NavigationPanel.xMax) / Screen.width : 1f;
        float ratio = Screen.width / (float)Mathf.Max(1, Screen.height);
        distance = modelSize * 1.55f * Mathf.Max(1f, 1f / (available * ratio));
        pitch=16f;
        UpdateCamera();
    }

    private void FocusWheel(int index)
    {
        var wheel=rig ? Array.Find(rig.GetComponentsInChildren<Transform>(),t=>t.name=="Wheel_"+Corners[index]) : legacyWheels[index];
        if(!wheel) return;
        focus=wheel.position;
        yaw=index%2==0?-80f:80f;
        pitch=10f;
        distance=1.18f;
        UpdateCamera();
    }

    private void FocusCabin()
    {
        var wheel = displayed.transform.Find("Bodywork/Interior/SteeringColumn/SteeringWheel");
        if (!wheel) return;
        focus=wheel.position;
        yaw=180f;
        pitch=17f;
        distance=.40f;
        UpdateCamera();
    }

    private void FocusPedals()
    {
        var pedal=displayed.transform.Find("Bodywork/Interior/PedalSet/BrakePedal");
        if(!pedal) return;
        var renderer=pedal.GetComponentInChildren<Renderer>();
        if(!renderer) return;
        focus=renderer.bounds.center;
        yaw=177f;
        pitch=7f;
        distance=.46f;
        UpdateCamera();
    }

    private void FocusExterior(float angle)
    {
        yaw = angle;
        FocusBody();
    }

    private void FocusChargePort()
    {
        var port = Array.Find(rig.GetComponentsInChildren<Transform>(), node => node.name == "ChargePortDoor");
        if (!port) return;
        focus = port.position + rig.transform.right * .01f - rig.transform.forward * .12f;
        yaw = -90f;
        pitch = 10f;
        distance = .76f;
        UpdateCamera();
    }

    private void FocusHandle(int index)
    {
        var assembly = handleAssemblies[index];
        var handle = assembly ? assembly.Find("Lever") : null;
        if (!handle) handle = Array.Find(rig.GetComponentsInChildren<Transform>(true),
            node => node.name == "DoorHandleOuter_" + Corners[index]);
        if (!handle) return;
        var geometry = handle.GetComponentInChildren<Renderer>();
        focus = geometry ? geometry.bounds.center : handle.position;
        if (handleAssemblies[index] && !handleAssemblies[index].gameObject.activeSelf)
            focus = handleAssemblies[index].position;
        yaw = index % 2 == 0 ? -82f : 82f;
        pitch = 12f;
        distance = .59f;
        UpdateCamera();
    }

    private void UpdateCamera()
    {
        if(!view) return;
        Quaternion rotation=Quaternion.Euler(pitch,yaw+180f,0f);
        float centerOffset = panelsVisible
            ? (Screen.width - NavigationPanel.xMax - ControlsPanel.xMin) / Mathf.Max(1f, Screen.height)
            : 0f;
        float shift = centerOffset * distance * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
        view.transform.SetPositionAndRotation(focus + rotation * new Vector3(shift, 0f, -distance), rotation);
        view.nearClipPlane=.025f;
    }

    private bool HasLamp(string name) => rig&&(rig.HasLamp(name)||rig.HasLamp(name+"_L")||rig.HasLamp(name+"_R")||rig.HasLamp(name+"Center"));
    private bool HasIndicators() => HasLamp("FrontIndicator")||HasLamp("SideIndicator")||HasLamp("RearIndicator");
    private bool HasMotion(string id,string operation) => rig&&rig.HasMotion(id,operation);
    private string MotionId(string standard, string legacy, string operation) =>
        HasMotion(standard, operation) ? standard : legacy;
    private void Toggle(string id,string operation) { if (HasMotion(id,operation)) rig.ToggleMotion(id,operation); }
    private void Motion(string label,string id,string operation,string reason = "源资产暂无可驱动绑定")
    {
        bool capable=HasMotion(id,operation);
        bool previous=GUI.enabled;
        GUI.enabled=previous&&capable;
        bool active = capable && rig.MotionIsActive(id, operation);
        var previousColor = GUI.backgroundColor;
        if (active) GUI.backgroundColor = new Color(.48f,.85f,.74f);
        if(GUILayout.Button(new GUIContent(label,capable?"":reason),GUILayout.MinHeight(28))) Toggle(id,operation);
        GUI.backgroundColor = previousColor;
        GUI.enabled=previous;
    }

    private static bool Switch(string label,bool value,bool supported)
    {
        bool previous=GUI.enabled;
        GUI.enabled=previous&&supported;
        value=GUILayout.Toggle(value,supported?label:label+"（未绑定）");
        GUI.enabled=previous;
        return value;
    }

    private float Axis(string label,float value,bool supported,float min=-1,float max=1)
    {
        bool previous=GUI.enabled;
        GUI.enabled=previous&&supported;
        GUILayout.Label(supported?label+"  "+value.ToString("0.00"):label+"（未绑定）");
        value=GUILayout.HorizontalSlider(value,min,max);
        GUI.enabled=previous;
        return value;
    }

    private void Angle(string label, string id, string action)
    {
        if (!rig || !rig.TryGetAngle(id, action, out float angle, out float min, out float max))
        {
            GUILayout.Label(label + "（未绑定）", hintStyle);
            return;
        }
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Label(label + $"   {Mathf.Abs(angle):0}°", GUILayout.ExpandWidth(true));
            if (GUILayout.Button("收回", GUILayout.Width(50f))) rig.SetAngle(id, action, 0f);
        }
        bool negative = max == 0f;
        float next = GUILayout.HorizontalSlider(Mathf.Abs(angle), 0f, negative ? -min : max);
        if (!Mathf.Approximately(next, Mathf.Abs(angle))) rig.SetAngle(id, action, negative ? -next : next);
    }

    private void Section(string label)
    {
        GUILayout.Space(10f);
        GUILayout.Label(label, sectionStyle);
    }

    private void DrawNavigation()
    {
        GUILayout.Label(models[selected].Name, titleStyle);
        GUILayout.Label($"{selected + 1} / {models.Count}   ·   {status}", hintStyle);
        using (new GUILayout.HorizontalScope())
        {
            if (GUILayout.Button("上一台")) SelectModel((selected + models.Count - 1) % models.Count);
            if (GUILayout.Button("下一台")) SelectModel((selected + 1) % models.Count);
        }
        Section("控制");
        for (int i = 0; i < Pages.Length; i++)
        {
            if (!GUILayout.Toggle(tab == i, Pages[i], GUI.skin.button, GUILayout.Height(30f)) || tab == i) continue;
            tab = i;
            scroll = Vector2.zero;
        }
        Section("镜头");
        using (new GUILayout.HorizontalScope())
        {
            if (GUILayout.Button("车头")) FocusExterior(-25f);
            if (GUILayout.Button("车尾")) FocusExterior(160f);
        }
        using (new GUILayout.HorizontalScope())
        {
            if (GUILayout.Button("整车")) FocusBody();
            if (GUILayout.Button("驾驶位")) FocusCabin();
        }
        GUILayout.FlexibleSpace();
        GUILayout.Label("左键环绕 · 右键平移\n滚轮缩放", hintStyle);
        if (GUILayout.Button("隐藏面板")) panelsVisible = false;
    }

    private Texture2D Swatch(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0,0,color);
        texture.Apply(false,true);
        uiSwatches.Add(texture);
        return texture;
    }

    private void OnGUI()
    {
        if(models.Count==0)return;
        var previousSkin=GUI.skin;
        if(!previewSkin)
        {
            previewSkin=Instantiate(previousSkin);
            previewSkin.hideFlags=HideFlags.HideAndDontSave;
            if(uiFont) previewSkin.font=uiFont;
            var button = previewSkin.button;
            button.normal.background = Swatch(new Color(.13f,.18f,.22f));
            button.hover.background = Swatch(new Color(.20f,.28f,.32f));
            button.active.background = Swatch(new Color(.26f,.42f,.40f));
            button.onNormal.background = button.active.background;
            button.onHover.background = button.active.background;
            button.onActive.background = button.active.background;
            button.border = new RectOffset();
            button.padding = new RectOffset(6,6,5,5);
            panelPadding = new GUIStyle { padding = new RectOffset(12,12,12,12) };
            titleStyle = new GUIStyle(previewSkin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            sectionStyle = new GUIStyle(previewSkin.label) { fontStyle = FontStyle.Bold };
            sectionStyle.normal.textColor = new Color(.63f,.91f,.83f);
            hintStyle = new GUIStyle(previewSkin.label) { fontSize = 12, wordWrap = true };
            hintStyle.normal.textColor = new Color(.71f,.77f,.80f);
        }
        GUI.skin=previewSkin;
        if (!panelsVisible)
        {
            if (GUI.Button(ShowPanelButton, "显示面板")) panelsVisible = true;
            GUI.skin = previousSkin;
            return;
        }
        var previousColor = GUI.color;
        GUI.color = new Color(.057f,.074f,.088f,.96f);
        GUI.DrawTexture(NavigationPanel, Texture2D.whiteTexture);
        GUI.DrawTexture(ControlsPanel, Texture2D.whiteTexture);
        GUI.color = previousColor;
        using (new GUILayout.AreaScope(NavigationPanel, GUIContent.none, panelPadding)) DrawNavigation();
        GUILayout.BeginArea(ControlsPanel, panelPadding);
        GUILayout.Label(Pages[tab], titleStyle);
        scroll=GUILayout.BeginScrollView(scroll);
        switch(tab)
        {
            case 0:
                Section("轮端近景");
                using (new GUILayout.HorizontalScope())
                    for (int i = 0; i < Corners.Length; i++)
                        if (GUILayout.Button(CornerLabels[i])) FocusWheel(i);
                Section("动作");
                spinning=Switch("自动滚转（90°/秒）",spinning,rig||Array.Exists(legacyWheels,w=>w));
                selectedWheel=GUILayout.Toolbar(selectedWheel+1,new[]{"四角","左前","右前","左后","右后"})-1;
                roll=Axis("手动滚转角°",roll,true,0,360);
                steering=Axis("转向（← / →）",steering,rig||Array.Exists(legacyWheels,w=>w));
                jounce=Axis("悬架压缩 / 伸长 m",jounce,rig||Array.Exists(legacyWheels,w=>w),-.065f,.065f);
                if(GUILayout.Button("轮端复位")){steering=roll=jounce=0;spinning=false;}
                break;
            case 1:
                Section("充电口");
                if (HasMotion("ChargePortDoor","Open"))
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        Motion("充电口盖","ChargePortDoor","Open");
                        if (GUILayout.Button("充电口近景", GUILayout.MinHeight(28))) FocusChargePort();
                    }
                    Angle("盖板角度","ChargePortDoor","Open");
                }
                else GUILayout.Label("充电口盖（未绑定）", hintStyle);
                Section("车门");
                for(int i=0;i<4;i++)
                {
                    string c=Corners[i];
                    string door = "Door_" + c;
                    string glass = MotionId(door + "_Glass_001", "Glass_" + c, "Slide");
                    string exteriorHandle = MotionId("X_" + door + "_ExteriorHandleLever", "DoorHandleOuter_" + c, "Open");
                    string interiorHandle = MotionId(door + "_InteriorHandle", "DoorHandleInner_" + c, "Press");
                    GUILayout.BeginHorizontal();
                    bool enabled = GUI.enabled;
                    GUI.enabled = enabled && HasMotion(exteriorHandle,"Open");
                    if (GUILayout.Button(new GUIContent(CornerLabels[i], "查看外把手近景"),
                        GUILayout.Width(43f), GUILayout.MinHeight(28))) FocusHandle(i);
                    GUI.enabled = enabled;
                    Motion("门",door,"Open");
                    Motion("车窗",glass,"Slide");
                    GUI.enabled = enabled && (!handleAssemblies[i] || handleAssemblies[i].gameObject.activeSelf);
                    Motion("外把手",exteriorHandle,"Open");
                    GUI.enabled = enabled;
                    Motion("内拉手",interiorHandle,"Press");
                    GUILayout.EndHorizontal();
                }
                if (Array.Exists(handleAssemblies, assembly => assembly))
                {
                    Section("外把手总成");
                    using (new GUILayout.HorizontalScope())
                    {
                        for (int i = 0; i < Corners.Length; i++)
                        {
                            var assembly = handleAssemblies[i];
                            if (!assembly) continue;
                            bool installed = assembly.gameObject.activeSelf;
                            if (GUILayout.Button((installed ? "取下" : "装回") + CornerLabels[i]))
                                assembly.gameObject.SetActive(!installed);
                        }
                    }
                }
                Section("车身");
                using (new GUILayout.HorizontalScope())
                {
                    Motion("前机盖","Hood","Open");
                    Motion("尾门","Hatch","Open");
                    Motion("天窗","Glass_Sunroof","Slide");
                }
                using (new GUILayout.HorizontalScope())
                {
                    Motion("左镜折叠","MirrorHead_L","Fold");
                    Motion("右镜折叠","MirrorHead_R","Fold");
                }
                wipe=Switch("前雨刮循环",wipe,HasMotion("FrontWiper_L","Wipe")||HasMotion("FrontWiper_R","Wipe"));
                rearWipe=Switch("后雨刮循环",rearWipe,HasMotion("RearWiper","Wipe"));
                break;
            case 2:
                Section("前灯");
                runLights=Switch("日行灯",runLights,HasLamp("DaytimeRunning"));
                headlights=Switch((HasLamp("LowBeam"), HasLamp("RearPosition")) switch { (true, true) => "近光和尾部位置灯", (true, false) => "近光", _ => "尾部位置灯" },headlights,HasLamp("LowBeam")||HasLamp("RearPosition"));
                highBeam=Switch("远光",highBeam,HasLamp("HighBeam"));
                Section("信号灯");
                hazards=Switch("双闪（H）",hazards,HasIndicators());
                left=Switch("左转向",left,HasIndicators());
                right=Switch("右转向",right,HasIndicators());
                Section("后灯");
                brake=Axis("制动（B）",brake,HasLamp("Stop")||HasLamp("HighMountStop")||HasLamp("TailCenterStop")||HasMotion("BrakePedal","Press"),0,1);
                reverse=Switch(HasLamp("Reverse")?"倒车灯":"倒车灯（未绑定）",reverse,HasLamp("Reverse"));
                rearFog=Switch("后雾灯",rearFog,HasLamp("RearFog"));
                break;
            case 3:
                Section("遮阳板");
                Angle("左遮阳板","SunVisor_L","Fold");
                Angle("右遮阳板","SunVisor_R","Fold");
                Section("驾驶控制");
                if(HasMotion("BrakePedal","Press")&&GUILayout.Button("踏板视角"))FocusPedals();
                steering=Axis("方向盘",steering,HasMotion("SteeringWheel","Steer"));
                brake=Axis("刹车踏板",brake,HasMotion("BrakePedal","Press"),0,1);
                accelerator=Axis("加速踏板",accelerator,HasMotion("AcceleratorPedal","Press"),0,1);
                mirror=Axis("内后视镜左右调节",mirror,HasMotion("InteriorMirror","Adjust"));
                sideMirrorL=Axis("左镜片调节",sideMirrorL,HasMotion("MirrorGlass_L","Adjust"));
                sideMirrorR=Axis("右镜片调节",sideMirrorR,HasMotion("MirrorGlass_R","Adjust"));
                Section("座椅");
                seatL=Axis("左前座椅滑移",seatL,HasMotion("Seat_R1L","Slide"));
                seatR=Axis("右前座椅滑移",seatR,HasMotion("Seat_R1R","Slide"));
                Motion("左前座椅靠背","SeatBack_R1L","Adjust");
                Motion("右前座椅靠背","SeatBack_R1R","Adjust");
                Motion("后排整排靠背放倒","BenchBack_R2","Fold");
                Section("拨杆");
                Motion("转向拨杆","TurnSignalStalk","Press");
                Motion("雨刮拨杆","WiperStalk","Press");
                break;
            case 4:
                for(int i=0;i<models.Count;i++)
                {
                    bool before=GUI.enabled;
                    GUI.enabled=before&&i!=selected;
                    if(GUILayout.Button(models[i].Name+(models[i].IsV3?" · v3 目录":" · 旧版目录")))SelectModel(i);
                    GUI.enabled=before;
                }
                break;
        }
        GUILayout.EndScrollView();
        GUILayout.Label(GUI.tooltip, hintStyle, GUILayout.Height(26f));
        GUILayout.EndArea();
        GUI.skin=previousSkin;
    }
}
