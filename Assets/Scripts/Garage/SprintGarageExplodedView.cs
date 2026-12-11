using System.Collections.Generic;
using UnityEngine;

internal sealed class SprintGarageExplodedView
{
    private sealed class Part
    {
        public Transform Root;
        public SprintAssemblyPart.System Group;
        public Vector3 Rest, Offset;
        public SprintAssemblyPart Definition;
        public Part Parent;
        public Vector3 Displacement;
        public int HierarchyDepth;
        public Vector3 LabelAnchor;
    }

    private readonly List<Part> parts = new();
    private readonly Transform model;
    private readonly Vector3 rest;
    private readonly SprintStrut[] struts;
    private readonly SprintBmwHubVisual[] hubs;
    private readonly SprintBmwLinkVisual[] links;
    private readonly Renderer[] renderers;
    private readonly SprintAssemblyPart.Station[] rendererStations;
    private bool[] savedVisibility;
    private SprintAssemblyPart.Station isolatedStation;
    private readonly bool[] groups = { true,true,true,true,true };
    internal float Lift { get; private set; }
    internal float Separation { get; private set; }
    internal bool Visible { get; private set; }
    internal bool HasServiceStations { get; private set; }

    internal SprintGarageExplodedView(Transform model)
    {
        this.model = model;
        rest = model.localPosition;
        struts = model.GetComponentsInChildren<SprintStrut>();
        hubs = model.GetComponentsInChildren<SprintBmwHubVisual>();
        links = model.GetComponentsInChildren<SprintBmwLinkVisual>();
        renderers=model.GetComponentsInChildren<Renderer>();
        rendererStations=new SprintAssemblyPart.Station[renderers.Length];
        for(int i=0;i<renderers.Length;i++)
        {
            var part=renderers[i].GetComponentInParent<SprintAssemblyPart>();
            if(part)rendererStations[i]=part.ServiceStation;
        }
        var identified = new HashSet<Transform>();
        foreach (var part in model.GetComponentsInChildren<SprintAssemblyPart>())
        {
            if (!identified.Add(part.transform)) continue;
            Add(part.transform,part.Category,part.Separation,part);
            HasServiceStations |= part.ServiceStation!=SprintAssemblyPart.Station.None;
        }

        foreach (var item in model.GetComponentsInChildren<SprintBreakawayPart>())
        {
            if (!identified.Add(item.transform)) continue;
            Vector3 local = LocalBounds(item.transform).center;
            float side = Mathf.Sign(local.x);
            Vector3 offset = item.Type switch
            {
                SprintBreakawayPart.Kind.Hood => new Vector3(0,.83f,.50f),
                SprintBreakawayPart.Kind.Hatch => new Vector3(0,.72f,-.68f),
                SprintBreakawayPart.Kind.Door => new Vector3(side*1.05f,.13f,0),
                SprintBreakawayPart.Kind.Mirror => new Vector3(side*1.50f,.24f,0),
                SprintBreakawayPart.Kind.Bumper => new Vector3(0,.12f,Mathf.Sign(local.z)*1.32f),
                SprintBreakawayPart.Kind.Fender or SprintBreakawayPart.Kind.Sill => new Vector3(side*.68f,.08f,Mathf.Sign(local.z)*.3f),
                SprintBreakawayPart.Kind.Lamp => new Vector3(side*.38f,.22f,Mathf.Sign(local.z)*.90f),
                _ => new Vector3(side*.36f,-.34f,Mathf.Sign(local.z)*.65f)
            };
            Add(item.transform,SprintAssemblyPart.System.Bodywork,offset);
        }

        var wheels = model.Find("WheelVisuals") ?? model.Find("Wheel visuals");
        foreach (Transform wheel in wheels)
        {
            if (!identified.Add(wheel)) continue;
            Vector3 p = model.InverseTransformPoint(wheel.position);
            Add(wheel,SprintAssemblyPart.System.RunningGear,new Vector3(Mathf.Sign(p.x)*1.30f,-.36f,Mathf.Sign(p.z)*.16f));
        }

        foreach (var glass in model.GetComponentsInChildren<SprintBreakableGlass>())
        {
            if (!identified.Add(glass.transform)) continue;
            Vector3 local = LocalBounds(glass.transform).center;
            Add(glass.transform,SprintAssemblyPart.System.Glass,
                new Vector3(local.x*.50f,.59f,Mathf.Clamp(local.z,-1,1)*.42f));
        }
        foreach(var part in parts)
            for(var ancestor=part.Root.parent;ancestor&&ancestor!=model;ancestor=ancestor.parent)
            {
                part.Parent ??= parts.Find(candidate=>candidate.Root==ancestor);
                part.HierarchyDepth++;
            }
        parts.Sort((a,b)=>a.HierarchyDepth.CompareTo(b.HierarchyDepth));
    }

    private Bounds LocalBounds(Transform target)
    {
        var renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(model.InverseTransformPoint(target.position),Vector3.zero);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        bounds.center = model.InverseTransformPoint(bounds.center);
        return bounds;
    }

    private void Add(Transform target,SprintAssemblyPart.System group,Vector3 offset,SprintAssemblyPart definition = null)
    {
        Vector3 anchor=definition?target.InverseTransformPoint(model.TransformPoint(LocalBounds(target).center)):Vector3.zero;
        parts.Add(new Part { Root=target,Group=group,Rest=target.localPosition,Offset=offset,Definition=definition,LabelAnchor=anchor });
    }

    private bool Includes(Part part,int system,SprintAssemblyPart.Station station)
    {
        if(station!=SprintAssemblyPart.Station.None)
            return part.Definition && (part.Definition.ServiceStation & station)!=0;
        return groups[(int)part.Group];
    }

    internal void Apply(float lift,float separation,int system,SprintAssemblyPart.Station station)
    {
        Lift = lift;
        Separation = separation;
        bool active = lift > .001f || separation > .001f;
        model.localPosition = rest + Vector3.up*lift;
        if (!active && !Visible) return;
        foreach (var strut in struts)
            strut.enabled = separation < .01f;
        foreach(var hub in hubs)hub.enabled=separation<.01f;
        foreach(var link in links)link.enabled=separation<.01f;
        for (int i=0;i<groups.Length;i++) groups[i] = system==0 || i==system-1;
        foreach (var part in parts)
        {
            float start=part.Definition?part.Definition.ReleaseAt:0f;
            bool selected=Includes(part,system,station);
            float amount=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(start,1f,separation));
            part.Displacement=selected?part.Offset*amount:part.Parent?.Displacement??Vector3.zero;
        }
        foreach(var part in parts)
        {
            Vector3 parentOffset=part.Parent==null?Vector3.zero:part.Parent.Displacement;
            part.Root.localPosition=part.Rest+
                part.Root.parent.InverseTransformVector(model.TransformVector(part.Displacement-parentOffset));
        }
        Visible = active;
    }

    internal void Isolate(SprintAssemblyPart.Station station)
    {
        if(station==isolatedStation)return;
        if(station==SprintAssemblyPart.Station.None)
        {
            for(int i=0;i<renderers.Length;i++)
                if(renderers[i])renderers[i].forceRenderingOff=savedVisibility[i];
            savedVisibility=null;
        }
        else
        {
            if(savedVisibility==null)
            {
                savedVisibility=new bool[renderers.Length];
                for(int i=0;i<renderers.Length;i++)savedVisibility[i]=renderers[i]&&renderers[i].forceRenderingOff;
            }
            for(int i=0;i<renderers.Length;i++)
                if(renderers[i])renderers[i].forceRenderingOff=savedVisibility[i]||(rendererStations[i]&station)==0;
        }
        isolatedStation=station;
    }

    internal void DrawLabels(Camera camera,int system,SprintAssemblyPart.Station station,float scale,GUIStyle style)
    {
        if ((system==0 && station==SprintAssemblyPart.Station.None) ||
            Separation<.28f || Event.current.type!=EventType.Repaint) return;
        var occupied = new List<Rect>();
        foreach (var part in parts)
        {
            if (!part.Definition || !Includes(part,system,station) || part.Displacement.sqrMagnitude<.003f) continue;
            Vector3 anchor=part.Root.TransformPoint(part.LabelAnchor);
            Vector3 px = camera.WorldToScreenPoint(anchor);
            float x = px.x/scale;
            float y = (Screen.height-px.y)/scale;
            if (px.z<=0f || x<278f || x>Screen.width/scale-475f || y<48f || y>Screen.height/scale-55f) continue;
            var label = new Rect(x+7f,y-10f,129f,22f);
            if (occupied.Exists(other=>other.Overlaps(label))) continue;
            occupied.Add(label);
            Vector3 mount=camera.WorldToScreenPoint(anchor-model.TransformVector(part.Displacement));
            Vector2 origin=new(x,y), target=new(mount.x/scale,(Screen.height-mount.y)/scale);
            if(mount.z>0f && target.x>278f && target.x<Screen.width/scale-340f) DrawGuide(origin,target);
            SprintFacilityGui.Fill(new Rect(x-2,y-2,5,5),SprintFacilityGui.Accent);
            SprintFacilityGui.Fill(label,SprintFacilityGui.Panel);
            GUI.Label(new Rect(label.x+4,label.y,label.width-6,label.height),part.Definition.DisplayName,style);
        }
    }

    private static void DrawGuide(Vector2 a,Vector2 b)
    {
        Vector2 delta=b-a;
        var previous=GUI.matrix;
        GUI.matrix=previous*Matrix4x4.TRS(a,Quaternion.Euler(0f,0f,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg),Vector3.one);
        SprintFacilityGui.Fill(new Rect(0,-.5f,delta.magnitude,1),new Color(.54f,.87f,.91f,.44f));
        GUI.matrix=previous;
    }
}
