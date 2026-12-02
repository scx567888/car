using UnityEngine;

internal sealed class SprintDrivingHud
{
    internal static readonly Color Player = new(.32f,.94f,1f);
    internal static readonly Color Opponent = new(1f,.64f,.26f);
    private static readonly Color Healthy = new(.31f,.86f,.55f);
    private static readonly Color Damaged = new(1f,.70f,.22f);
    private static readonly Color Critical = new(1f,.32f,.29f);
    private static readonly Color Track = new(.39f,.52f,.64f);
    private static readonly Vector2[] Hull = {
        new(18,1),new(48,1),new(59,12),new(61,70),new(54,82),new(12,82),new(5,70),new(7,12),new(18,1)
    };
    private GUIStyle label, heading, number, tiny;
    private Vector3[] route;
    private Vector2 min, max;

    internal void SetRoute(Vector3[] positions)
    {
        route = positions;
        min = new Vector2(float.PositiveInfinity,float.PositiveInfinity);
        max = new Vector2(float.NegativeInfinity,float.NegativeInfinity);
        foreach (var p in positions)
        {
            var flat = new Vector2(p.x,p.z);
            min = Vector2.Min(min,flat);
            max = Vector2.Max(max,flat);
        }
    }

    private Vector2 Project(Rect box, Vector3 position)
    {
        Vector2 size = max - min;
        float scale = Mathf.Min((box.width - 18f) / Mathf.Max(size.x,1f),
            (box.height - 18f) / Mathf.Max(size.y,1f));
        Vector2 delta = new Vector2(position.x,position.z) - (min + max) * .5f;
        return box.center + new Vector2(delta.x,-delta.y) * scale;
    }

    internal void Map(Rect box, bool drawRoute)
    {
        SprintFacilityGui.Fill(box,new Color(.06f,.10f,.15f));
        if (!drawRoute) return;
        for (int i = 1; i < route.Length; i++)
            Line(Project(box,route[i-1]),Project(box,route[i]),Track,2.4f);
    }

    internal void Marker(Rect box, Vector3 position, Color color, string text = null)
    {
        Vector2 p = Project(box,position);
        p.x = Mathf.Clamp(p.x,box.xMin + 5f,box.xMax - 5f);
        p.y = Mathf.Clamp(p.y,box.yMin + 5f,box.yMax - 5f);
        SprintFacilityGui.Fill(new Rect(p.x-4f,p.y-4f,8f,8f),SprintFacilityGui.Panel);
        SprintFacilityGui.Fill(new Rect(p.x-2.5f,p.y-2.5f,5f,5f),color);
        if (!string.IsNullOrEmpty(text))
        {
            tiny ??= SprintFacilityGui.Label(10,Color.white,FontStyle.Bold);
            GUI.Label(new Rect(p.x+4,p.y-8,26,17),text,tiny);
        }
    }

    private static void Line(Vector2 a,Vector2 b,Color color,float thickness)
    {
        if (Event.current.type != EventType.Repaint) return;
        var previous = GUI.matrix;
        Vector2 delta = b-a;
        var rotation = Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
        GUI.matrix = previous * Matrix4x4.TRS(a,rotation,Vector3.one);
        SprintFacilityGui.Fill(new Rect(0,-thickness*.5f,delta.magnitude+1f,thickness),color);
        GUI.matrix = previous;
    }

    internal void DrawTelemetry(float x,float y,SprintVehicle vehicle)
    {
        label ??= SprintFacilityGui.Label(14,SprintFacilityGui.Muted);
        heading ??= SprintFacilityGui.Label(15,SprintFacilityGui.Accent,FontStyle.Bold);
        number ??= SprintFacilityGui.Label(31,Color.white,FontStyle.Bold);
        SprintFacilityGui.Fill(new Rect(x,y,274,245),SprintFacilityGui.Panel);
        GUI.Label(new Rect(x+13,y+9,247,23),vehicle.Tuning.displayName,heading);
        string gear = vehicle.ReverseEngaged ? "R" : vehicle.Tuning.electricDrive ? "D" : "D"+vehicle.Gear;
        GUI.Label(new Rect(x+13,y+30,247,42),$"{vehicle.IndicatedSpeed*3.6f:0} km/h   {gear}",number);
        GUI.Label(new Rect(x+14,y+73,246,21),$"{vehicle.EngineRpm:0} rpm    {vehicle.DeliveredTorque:0} N·m",label);
        SprintFacilityGui.Fill(new Rect(x+16,y+100,242,4),Track);
        SprintFacilityGui.Fill(new Rect(x+16,y+100,242*Mathf.Clamp01(vehicle.EngineRpm / vehicle.Tuning.redlineRpm),4),Player);
        GUI.Label(new Rect(x+14,y+115,125,23),"车辆损伤",heading);
        var damage = vehicle.Damage;
        DrawCar(x+17,y+144,vehicle);
        GUI.Label(new Rect(x+105,y+145,154,23),$"动力余量  {(damage ? damage.PowerMultiplier : 1f):P0}",label);
        GUI.Label(new Rect(x+105,y+168,154,23),$"脱落部件  {(damage ? damage.DetachedCount : 0)}",label);
        GUI.Label(new Rect(x+105,y+190,154,22),$"玻璃 {(damage ? damage.BrokenGlassCount : 0)}  ·  连接 {(damage ? damage.FailedMountCount : 0)}",label);
        SprintFacilityGui.Fill(new Rect(x+108,y+218,7,7),Healthy);
        SprintFacilityGui.Fill(new Rect(x+154,y+218,7,7),Damaged);
        SprintFacilityGui.Fill(new Rect(x+201,y+218,7,7),Critical);
        tiny ??= SprintFacilityGui.Label(10,Color.white,FontStyle.Bold);
        GUI.Label(new Rect(x+118,y+212,33,19),"完好",tiny);
        GUI.Label(new Rect(x+164,y+212,33,19),"变形",tiny);
        GUI.Label(new Rect(x+211,y+212,33,19),"重损",tiny);
    }

    private static void DrawCar(float x,float y,SprintVehicle vehicle)
    {
        Color outline = new(.64f,.72f,.78f);
        Vector2 origin = new(x,y);
        for (int i = 1; i < Hull.Length; i++)
            Line(Hull[i-1]+origin,Hull[i]+origin,outline,1.4f);
        for (int zone = 0; zone < 6; zone++)
        {
            float amount = vehicle.Damage ? vehicle.Damage.BodyCondition(zone) : 0f;
            int row = zone / 2;
            Color color = amount >= .65f ? Critical : amount > 0f ? Damaged : Healthy;
            SprintFacilityGui.Fill(new Rect(x+17+(zone%2)*17,y+8+row*24,15,19),color*.83f);
        }
        for (int wheel = 0; wheel < 4; wheel++)
        {
            int condition = vehicle.WheelCondition(wheel);
            Color color = condition >= 2 ? Critical : condition == 1 ? Damaged : Healthy;
            float shift = condition == 1 ? (wheel%2 == 0 ? 2 : -2) : 0;
            Rect rect = new(x + (wheel%2 == 0 ? 1 : 56) + shift,y + (wheel<2 ? 17 : 57),9,15);
            SprintFacilityGui.Fill(rect,color);
            if (condition == 3) Line(new Vector2(rect.x,rect.yMax),new Vector2(rect.xMax,rect.y),SprintFacilityGui.Panel,2f);
        }
    }
}
