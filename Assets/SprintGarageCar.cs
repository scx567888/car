using System.Collections.Generic;
using UnityEngine;

internal sealed class SprintGarageCar
{
    internal enum Panel { LeftDoor, RightDoor, LeftRear, RightRear, Hood, Hatch }

    private sealed class Hinge
    {
        public Transform Pivot;
        public Vector3 Rotation;
        public bool Open;
        public float Position;
    }

    private readonly Dictionary<Panel, Hinge> hinges = new();
    public readonly SprintGarageWindow[] Windows = new SprintGarageWindow[2];
    public void Dispose() { foreach (var glass in Windows) glass?.Dispose(); }
    private readonly Transform[] frontWheels = new Transform[2];
    private readonly Quaternion[] wheelRest = new Quaternion[2];
    private readonly SprintVehicleLighting lighting;
    private readonly SprintVehiclePresentation presentation;
    private readonly Transform root;
    public Bounds BodyBounds { get; }
    public Vector3 CabinEye { get; }

    public SprintGarageCar(GameObject model)
    {
        root = model.transform;
        var body = root.Find("Bodywork");
        BodyBounds = BoundsOf(body);
        presentation = model.GetComponent<SprintVehiclePresentation>();
        CabinEye = presentation && presentation.DriverEye ? root.InverseTransformPoint(presentation.DriverEye.position) :
            new Vector3(-.32f,BodyBounds.center.y + BodyBounds.size.y * .30f,-.24f);

        foreach (var marker in body.GetComponentsInChildren<SprintBreakawayPart>())
        {
            Transform part = marker.transform;
            Bounds bounds = BoundsOf(part);
            var axle = part.Find("Hinge axis");
            if (marker.Type == SprintBreakawayPart.Kind.Door)
            {
                bool left = bounds.center.x < 0;
                bool rear = part.name.Contains("rear");
                Panel id = left
                    ? (rear ? Panel.LeftRear : Panel.LeftDoor)
                    : (rear ? Panel.RightRear : Panel.RightDoor);
                Vector3 pivot = axle ? root.InverseTransformPoint(axle.position) :
                    new Vector3(bounds.center.x,bounds.center.y,bounds.max.z - .045f);
                var hinge = Add(id,pivot,new Vector3(0,left ? 60f : -60f,0));
                part.SetParent(hinge,true);
                if (!rear)
                {
                    var pane = part.Find(left ? "Window doorn" : "Window doorp");
                    if (pane) Windows[left ? 0 : 1] = new SprintGarageWindow(pane.GetComponent<MeshFilter>());
                    var mirror = body.Find(left ? "Left mirror" : "Right mirror");
                    if (mirror) mirror.SetParent(hinge,true);
                }
            }
            else if (marker.Type == SprintBreakawayPart.Kind.Hood)
            {
                Vector3 pivot = axle ? root.InverseTransformPoint(axle.position) :
                    new Vector3(0,bounds.center.y,bounds.min.z + .06f);
                part.SetParent(Add(Panel.Hood,pivot,new Vector3(-55,0,0)),true);
            }
        }

        if (presentation && presentation.HatchHinge)
            hinges.Add(Panel.Hatch,new Hinge { Pivot = presentation.HatchHinge, Rotation = new Vector3(Windows[0] != null ? 78f : 54f,0,0) });

        lighting = model.GetComponent<SprintVehicleLighting>();
        if (lighting) lighting.ConfigureIllumination(true,false);
        var wheels = root.Find("Wheel visuals");
        for (int i = 0; i < 2; i++)
        {
            frontWheels[i] = wheels.GetChild(i);
            wheelRest[i] = frontWheels[i].localRotation;
        }
    }

    private Bounds BoundsOf(Transform group)
    {
        Bounds result = default;
        bool empty = true;
        foreach (var renderer in group.GetComponentsInChildren<Renderer>())
        {
            var b = renderer.bounds;
            for (int i = 0; i < 8; i++)
            {
                var signs = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                var point = root.InverseTransformPoint(b.center + Vector3.Scale(b.extents, signs));
                if (empty) { result = new Bounds(point,Vector3.zero); empty = false; }
                else result.Encapsulate(point);
            }
        }
        return result;
    }

    private Transform Add(Panel id, Vector3 pivot, Vector3 rotation)
    {
        var t = new GameObject(id + " hinge").transform;
        t.SetParent(root,false);
        t.localPosition = pivot;
        hinges.Add(id,new Hinge { Pivot = t, Rotation = rotation });
        return t;
    }

    public bool Has(Panel panel) => hinges.ContainsKey(panel);
    public bool IsOpen(Panel panel) => hinges.TryGetValue(panel,out var hinge) && hinge.Open;
    public void Toggle(Panel panel)
    {
        if (hinges.TryGetValue(panel,out var hinge)) hinge.Open = !hinge.Open;
    }

    public void Animate(float dt,bool brake,int signal,bool flash,SprintVehicleLighting.BeamMode headlights,float steering,bool throttle)
    {
        foreach (var glass in Windows) glass?.Animate(dt);
        foreach (var hinge in hinges.Values)
        {
            hinge.Position = Mathf.MoveTowards(hinge.Position,hinge.Open ? 1f : 0f,dt * 1.65f);
            hinge.Pivot.localRotation = Quaternion.Euler(hinge.Rotation * Mathf.SmoothStep(0,1,hinge.Position));
        }
        if (lighting)
        {
            lighting.UpdateLamps(brake ? 1f : 0f,false);
            lighting.SetBeamMode(headlights);
            lighting.SetIndicators(flash && (signal == -1 || signal == 2),flash && (signal == 1 || signal == 2));
        }
        if (presentation) presentation.SetDriverControls(steering,brake ? 1f : 0f,throttle ? 1f : 0f);
        for (int i = 0; i < 2; i++)
            frontWheels[i].localRotation = Quaternion.Euler(0,steering * 31f,0) * wheelRest[i];
    }
}
