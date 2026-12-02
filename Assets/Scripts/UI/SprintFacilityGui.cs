using UnityEngine;

internal static class SprintFacilityGui
{
    private static Font chinese;
    public static Font Chinese => chinese ? chinese : chinese = Font.CreateDynamicFontFromOSFont(
        new[] { "Microsoft YaHei", "Microsoft JhengHei", "Noto Sans CJK SC", "PingFang SC", "Arial Unicode MS" }, 18);
    public static readonly Color Panel = new(.035f,.067f,.095f,.96f);
    public static readonly Color Row = new(.083f,.136f,.174f);
    public static readonly Color Active = new(.13f,.34f,.36f);
    public static readonly Color Accent = new(.51f,.94f,.89f);
    public static readonly Color Muted = new(.70f,.79f,.84f);

    public static GUIStyle Label(int size, Color color, FontStyle weight = FontStyle.Normal)
    {
        var style = new GUIStyle(GUI.skin.label) { font = Chinese, fontSize = size, fontStyle = weight };
        style.normal.textColor = color;
        return style;
    }

    public static void SetSignFont()
    {
        foreach (var sign in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
        {
            if (string.IsNullOrEmpty(sign.text) || sign.text[0] < 128) continue;
            sign.font = Chinese;
            sign.GetComponent<Renderer>().sharedMaterial = Chinese.material;
        }
    }

    public static void Fill(Rect rect, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color = old;
    }

    public static bool Button(Rect rect, string text, GUIStyle label, bool selected = false)
    {
        bool hovered = rect.Contains(Event.current.mousePosition);
        Fill(rect, selected || hovered ? Active : Row);
        GUI.Label(new Rect(rect.x+10,rect.y+2,rect.width-14,rect.height-3),text,label);
        return GUI.Button(rect,GUIContent.none,GUIStyle.none);
    }
}
