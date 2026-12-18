using Pets.Rules;

namespace Pets.Checks;

internal static class AudioTests
{
    internal static void Defaults()
    {
        var levels = AudioLevels.Defaults;
        foreach (var (channel, level) in new[] { (Channel.Master, 100), (Channel.Leaf, 100),
                     (Channel.Effects, 70), (Channel.Ambience, 40) })
        {
            if (levels[channel] != new Volume(level, false))
                throw new InvalidOperationException($"Unexpected default for {channel}");
            Check(levels, channel, level / 100f);
        }
    }

    internal static void MasterMute()
    {
        var mix = AudioLevels.Defaults.With(Channel.Master, new(50, false))
            .With(Channel.Leaf, new(67, true));
        Check(mix, Channel.Leaf, 0);
        Check(mix, Channel.Effects, .35f);
        Check(mix, Channel.Ambience, .2f);
        foreach (var silent in new[] { new Volume(50, true), new Volume(0, false) })
        {
            var muted = mix.With(Channel.Master, silent);
            foreach (var channel in Enum.GetValues<Channel>()) Check(muted, channel, 0);
            if (muted.With(Channel.Master, new(50, false)) != mix)
                throw new InvalidOperationException("Master erased a channel");
        }
    }

    internal static void RoundTrip()
    {
        var data = new SettingsData(new(new(73, true), new(0, false), new(29, false), new(33, true)));
        string encoded = data.Encode();
        if (!SettingsData.TryDecode(encoded, out var copy) || copy != data)
            throw new InvalidOperationException("Settings lost volume or mute state");
        foreach (var invalid in new[] { "", "{", "{}", "null", "{\"Audio\":null}",
                     encoded.Replace("73", "101"), encoded.Replace("33", "-1"),
                     encoded.Replace("Percent", "Broken"), encoded.Replace("true", "1") })
            if (SettingsData.TryDecode(invalid, out _))
                throw new InvalidOperationException("Invalid audio settings accepted");
    }

    private static void Check(AudioLevels levels, Channel channel, float expected)
    {
        if (Math.Abs(levels.Effective(channel) - expected) > .00001f)
            throw new InvalidOperationException($"{channel} expected {expected}");
    }
}
