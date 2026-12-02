using UnityEngine;

internal sealed class SprintVehicleSoundBank
{
    internal static SprintVehicleSoundBank Shared { get; } = new();
    internal static readonly float[] EngineRpm = { 1000f, 2400f, 4100f, 6500f };
    internal readonly AudioClip[] Power = new AudioClip[4], Coast = new AudioClip[4];
    internal readonly AudioClip Road, Dirt, Skid, Brakes, Wind, Turbo, Electric, HornStart, HornLoop, TickOn, TickOff, Gear;
    internal readonly AudioClip Glass, Scrape, MotorStart;
    internal readonly AudioClip[] Concrete, Metal, Landing, Wood, Plastic;

    private SprintVehicleSoundBank()
    {
        for (int band = 0; band < 4; band++)
        {
            Power[band] = Clip("Engine Drive " + band);
            Coast[band] = Clip("Engine Coast " + band);
        }
        Road = Clip("Road");
        Dirt = Clip("Gravel");
        Skid = Clip("Tyre Slip");
        Brakes = Clip("Brake Pads");
        Wind = Clip("Wind");
        Turbo = Clip("Turbo");
        Electric = Clip("Electric Drive");
        HornStart = Clip("Horn Attack");
        HornLoop = Clip("Horn Sustain");
        TickOn = Clip("Relay On");
        TickOff = Clip("Relay Off");
        Gear = Clip("Gear Change");
        Glass = Clip("Glass");
        Scrape = Clip("Metal Scrape");
        MotorStart = Clip("Starter");
        Concrete = Clips("Concrete");
        Metal = Clips("Metal Hit");
        Landing = Clips("Landing");
        Wood = Clips("Wood Break");
        Plastic = Clips("Plastic Break");
    }

    private static AudioClip Clip(string name) => Resources.Load<AudioClip>("Vehicle Sound/" + name);
    private static AudioClip[] Clips(string name) => new[] { Clip(name + " A"), Clip(name + " B"), Clip(name + " C") };
}
