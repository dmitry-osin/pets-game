using Pets.Rules;

namespace Pets.Checks;

internal static class DisplayTests
{
    private static readonly DisplayChoice Small = new(ScreenMode.Window, 960, 600);
    private static readonly DisplayChoice Large = new(ScreenMode.Window, 1920, 1080);

    internal static void RejectOrTimeout()
    {
        var trial = new DisplayTrial(Small);
        trial.Begin(Large);
        Check(trial.Confirmed == Small && trial.Resolve(false) == Small);
        Check(trial.Resolve(true) == Small);
    }

    internal static void RelaunchDuringTrial()
    {
        var trial = new DisplayTrial(Large);
        trial.Begin(DisplayChoice.Desktop);
        var saved = new SettingsData(AudioLevels.Defaults) { Display = trial.Confirmed };
        Check(SettingsData.TryDecode(saved.Encode(), out var copy) && copy!.Display == Large);
    }

    internal static void Confirm()
    {
        var trial = new DisplayTrial(DisplayChoice.Desktop);
        trial.Begin(Small);
        Check(trial.Resolve(true) == Small && trial.Confirmed == Small);
        trial.Begin(Large);
        Check(trial.Resolve(false) == Small);
    }

    internal static void AudioSurvivesDisplayChange()
    {
        var audio = AudioLevels.Defaults.With(Channel.Leaf, new(42, true));
        var legacy = System.Text.Json.JsonSerializer.Serialize(new { Audio = audio });
        Check(SettingsData.TryDecode(legacy, out var data) && data!.Display == DisplayChoice.Desktop);
        var updated = data! with { Display = Large, Graphics = new(120, false, ShadowLevel.Low, false) };
        Check(SettingsData.TryDecode(updated.Encode(), out var copy) && copy == updated && copy.Audio == audio);
        Check(!SettingsData.TryDecode(updated.Encode().Replace("120", "13"), out _));
    }

    internal static void SmallerWorkArea()
    {
        Check(Large.Fits(1920, 1080) && !Large.Fits(1920, 1040));
        Check(!Large.Fits(1800, 1200) && Small.Fits(1000, 640));
        Check(!new DisplayChoice(ScreenMode.Window, 11, 11).Fits(1000, 640));
        Check(DisplayChoice.Desktop.Fits(800, 600));
    }

    private static void Check(bool success)
    {
        if (!success) throw new InvalidOperationException("Unexpected display state");
    }
}
