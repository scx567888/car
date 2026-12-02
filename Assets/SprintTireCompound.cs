using UnityEngine;

internal sealed class SprintTireCompound
{
    internal static readonly SprintTireCompound[] Options =
    {
        new("街道胎",1f,.74f,.55f,1f,1f),
        new("半热熔胎",1.13f,.66f,.46f,1.08f,.95f),
        new("碎石混合胎",.89f,.95f,.81f,1.13f,1.12f)
    };

    internal readonly string Name;
    internal readonly float DryFriction, GravelFriction, SoilFriction;
    internal readonly float RollingResistance, ImpactTolerance;

    private SprintTireCompound(string name,float dry,float gravel,float soil,float rolling,float toughness)
    {
        Name = name;
        DryFriction = dry;
        GravelFriction = gravel;
        SoilFriction = soil;
        RollingResistance = rolling;
        ImpactTolerance = toughness;
    }

    internal static int Selection(SprintCarDefinition car) =>
        Mathf.Clamp(PlayerPrefs.GetInt("Sprint.TireCompound." + car.name),0,Options.Length-1);

    internal static SprintTireCompound For(SprintCarDefinition car) => Options[Selection(car)];

    internal static void Select(SprintCarDefinition car,int index)
    {
        PlayerPrefs.SetInt("Sprint.TireCompound." + car.name,index);
        PlayerPrefs.Save();
    }

    internal float Friction(SprintRoadSurface.Kind surface) => surface switch
    {
        SprintRoadSurface.Kind.Gravel => GravelFriction,
        SprintRoadSurface.Kind.Soil => SoilFriction,
        _ => DryFriction
    };
}
