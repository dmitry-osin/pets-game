namespace Pets.Rules;

public enum Channel { Master, Leaf, Effects, Ambience }

public sealed record Volume(int Percent, bool Muted)
{
    public float Gain => Muted ? 0 : Percent / 100f;
}

// The original four levels keep their version-22 wire format.
public sealed record EventLevels(Volume Speech,Volume Music,NarrationMode Mode)
{
    public static EventLevels From(LifeState life)=>new(life.Speech,life.Music,life.Narration);
    public static EventLevels Defaults=>new(AudioLevels.Defaults.Leaf,AudioLevels.Defaults.Ambience,NarrationMode.Moderate);
}

public sealed record AudioLevels(Volume Master, Volume Leaf, Volume Effects, Volume Ambience)
{
    public static AudioLevels Defaults { get; } =
        new(new(100, false), new(100, false), new(70, false), new(40, false));

    public Volume this[Channel channel] => channel switch
    {
        Channel.Master => Master,
        Channel.Leaf => Leaf,
        Channel.Effects => Effects,
        Channel.Ambience => Ambience,
        _ => throw new System.ArgumentOutOfRangeException(nameof(channel))
    };

    public AudioLevels With(Channel channel, Volume level) => channel switch
    {
        Channel.Master => this with { Master = level },
        Channel.Leaf => this with { Leaf = level },
        Channel.Effects => this with { Effects = level },
        Channel.Ambience => this with { Ambience = level },
        _ => throw new System.ArgumentOutOfRangeException(nameof(channel))
    };

    public float Effective(Channel channel) =>
        channel == Channel.Master ? Master.Gain : Master.Gain * this[channel].Gain;
}
