using UnityEngine;

internal static class SprintCarPaint
{
    internal static readonly string[] Finishes = { "高光素色", "金属漆", "珠光漆", "缎面漆" };
    internal static readonly string[] Colours = { "雪山白", "石墨灰", "午夜蓝", "胭脂红", "英伦绿", "赤铜色", "银色", "电光蓝", "荧光绿", "荧光黄", "烈焰橙", "紫水晶", "桃红", "冰川青" };
    internal static readonly Color32[] Palette = {
        new(228,227,217,255), new(55,58,63,255), new(31,64,107,255), new(151,31,43,255),
        new(30,82,65,255), new(172,87,45,255), new(162,171,181,255),
        new(15,118,255,255), new(158,239,29,255), new(255,225,22,255), new(255,78,15,255),
        new(132,43,214,255), new(241,38,143,255), new(20,224,216,255)
    };
    private const int OriginalPaletteSize = 7;
    private static string Key(SprintCarDefinition car) => "Sprint.Paint.Palette2." + car.name;
    internal static int Selection(SprintCarDefinition car)
    {
        if (PlayerPrefs.HasKey(Key(car)))
            return Mathf.Clamp(PlayerPrefs.GetInt(Key(car)), -1, Finishes.Length * Colours.Length - 1);
        int old = PlayerPrefs.GetInt("Sprint.Paint." + car.name, -1);
        return old < 0 || old >= Finishes.Length * OriginalPaletteSize ? -1 :
            old / OriginalPaletteSize * Colours.Length + old % OriginalPaletteSize;
    }

    internal static void Choose(GameObject model, SprintCarDefinition car, int selection)
    {
        PlayerPrefs.SetInt(Key(car), selection);
        PlayerPrefs.Save();
        Apply(model, car);
    }

    internal static void Apply(GameObject model, SprintCarDefinition car)
    {
        int choice = Selection(car);
        var block = new MaterialPropertyBlock();
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
        {
            var slots = renderer.sharedMaterials;
            for (int index = 0; index < slots.Length; index++)
            {
                var material = slots[index];
                if (!material || !material.HasProperty("_Finish") ||
                    (material.GetFloat("_Finish") != 0 && material.GetFloat("_PaintAtlas") == 0) ||
                    material.name.Contains("Accent")) continue;
                if (choice < 0) { renderer.SetPropertyBlock(null, index); continue; }
                int finish = choice / Colours.Length;
                renderer.GetPropertyBlock(block, index);
                block.SetColor("_BaseColor", Palette[choice % Colours.Length]);
                block.SetFloat("_CustomPaint", 1f);
                block.SetFloat("_Metallic", finish == 1 ? .76f : finish == 2 ? .48f : .08f);
                block.SetFloat("_Smoothness", finish == 3 ? .39f : .86f);
                block.SetFloat("_Coat", finish == 3 ? .15f : 1f);
                block.SetFloat("_Pearl", finish == 2 ? 1f : 0f);
                renderer.SetPropertyBlock(block, index);
            }
        }
    }
}
