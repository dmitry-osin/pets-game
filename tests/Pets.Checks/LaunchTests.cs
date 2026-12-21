using System.Text.Json.Nodes;
using Pets.Rules;
using Pets.Storage;

namespace Pets.Checks;

internal static class LaunchTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void LegacySettings()
    {
        var old = new SettingsData(AudioLevels.Defaults.With(Channel.Leaf, new(36, true)))
        {
            Display = new(ScreenMode.Window, 1280, 800)
        };
        Check(SettingsData.TryDecode(old.Encode(), out var legacy), "Invalid 0.1 fixture.");
        var launch = new LaunchState();
        Check(launch.Select(LoadStatus.Empty, false) == EntryMode.New, "Settings mistaken for a world.");
        var initial = launch.Open(null, legacy!);
        Check(initial.Audio == old.Audio && initial.Mode == MeadowMode.Greeting, "Legacy audio not transferred.");
        var edited = initial with { Audio = AudioLevels.Defaults, Revision = 9 };
        var copy = WorldCodec.Decode(WorldCodec.Encode(edited)).State!;
        Check(launch.Open(copy, old) == edited, "Legacy audio overwrote profile on relaunch.");
        var device = old.EncodeDevice();
        Check(!device.Contains("Audio") && SettingsData.TryDevice(device, out var saved) &&
            saved!.Display == old.Display && saved.Graphics == old.Graphics, "Device settings contain profile data.");
        Check(!SettingsData.TryDevice("{}", out _), "Missing display accepted.");
    }

    public static void TestRoot()
    {
        var folder = Directory.CreateTempSubdirectory("Pets-test-");
        try
        {
            string arg = "--pets-test-root=" + folder.FullName;
            Check(StorageRoot.Resolve("live", [], []) == "live" && StorageRoot.Resolve(null, [], []) == null,
                "Unexpected default root.");
            Check(StorageRoot.Resolve("live", [], [arg]) == null, "Unmarked root accepted.");
            File.WriteAllText(Path.Combine(folder.FullName, ".pets-test"), "");
            Check(StorageRoot.Resolve(null, [], [arg]) == folder.FullName, "Valid test root refused.");
            Check(StorageRoot.Resolve("live", [arg], []) == null, "Misplaced test flag selected live profile.");
            Check(StorageRoot.Resolve("live", [], [arg, arg]) == null, "Ambiguous test root accepted.");
        }
        finally { folder.Delete(true); }
    }

    public static void RepeatReadOnly()
    {
        var world = WorldSnapshot.New(Guid.NewGuid()) with { Revision = 8, Mode = MeadowMode.Close, Ate = true };
        var launch = new LaunchState();
        var before = WorldCodec.Encode(world);
        Check(launch.Select(LoadStatus.Success, false) == EntryMode.Start, "No start screen.");
        for (int i = 0; i < 2; i++)
        {
            launch.Replay();
            Check(launch.Mode == EntryMode.Replay && !launch.CanSave, "Replay can write.");
            Check(launch.FinishGreeting() == EntryMode.Start && !launch.CanSave, "Replay entered gameplay.");
        }
        Check(launch.Continue() == EntryMode.Play && launch.CanSave &&
            before.SequenceEqual(WorldCodec.Encode(launch.Open(world, new(AudioLevels.Defaults)))),
            "Lost the continuation point.");
    }

    public static void InterruptedIntro()
    {
        var launch = new LaunchState();
        Check(launch.Select(LoadStatus.Success, true) == EntryMode.Start, "Existing intro bypassed start.");
        launch.Replay();
        launch.FinishGreeting();
        Check(launch.Continue() == EntryMode.Intro && launch.CanSave, "Replay completed the real intro.");
        Check(launch.FinishGreeting() == EntryMode.Play, "Intro did not unlock play.");
    }

    public static void Unreadable()
    {
        foreach (var status in new[] { LoadStatus.Denied, LoadStatus.Locked, LoadStatus.Invalid, LoadStatus.Unsupported })
        {
            var launch = new LaunchState();
            Check(launch.Select(status, false) == EntryMode.Error && !launch.CanSave, "Unsafe entry.");
        }
    }

    public static void ProfileFormat()
    {
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Audio = AudioLevels.Defaults.With(Channel.Master, new(61, false)) };
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!;
        Check(doc["Audio"] != null && WorldCodec.Decode(WorldCodec.Encode(state)).State == state, "Missing audio.");
        doc["Audio"]!["Master"]!["Percent"] = -1;
        Check(WorldCodec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(doc)).Status == ReadStatus.Invalid,
            "Invalid audio accepted.");
        doc.AsObject().Remove("Audio");
        Check(WorldCodec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(doc)).Status == ReadStatus.Invalid,
            "Missing audio accepted.");
        doc.AsObject().Remove("HouseSeen");
        KitchenTests.Legacy(doc);
        doc["Version"] = 1;
        doc.AsObject().Remove("ActiveSeconds");
        doc.AsObject().Remove("Route");
        var previous = WorldCodec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(doc));
        Check(previous.State == state with { Audio = AudioLevels.Defaults }, "Cannot read a 0.2 task 05 snapshot.");
    }
}
