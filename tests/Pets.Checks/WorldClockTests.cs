using System.Text.Json;
using System.Text.Json.Nodes;
using Pets.Rules;
using Pets.Storage;

namespace Pets.Checks;

internal static class WorldClockTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void Modes()
    {
        var clock = new WorldClock();
        foreach (var mode in new[] { WorldMode.Basket, WorldMode.Easel, WorldMode.Spring,
            WorldMode.Location, WorldMode.Close, WorldMode.Care, WorldMode.Observation })
            Check(clock.Advance(1, mode) == 1, $"Lost active step in {mode}.");
        foreach (var mode in new[] { WorldMode.Cutaway, WorldMode.Preview, WorldMode.Map, WorldMode.Book,
            WorldMode.Intro, WorldMode.Start, WorldMode.Replay, WorldMode.Settings, WorldMode.Pause,
            WorldMode.Interrupted, WorldMode.Night, (WorldMode)999 })
            Check(clock.Advance(1, mode) == 0, $"Unexpected step in {mode}.");
        foreach (double dt in new[] { 0, -1, double.NaN, double.PositiveInfinity })
            Check(clock.Advance(dt, WorldMode.Location) == 0, "Invalid step accepted.");
        Check(clock.ActiveSeconds == 7, "World time was lost or counted twice.");
    }

    public static void Boundaries()
    {
        foreach (var (time, phase) in new[] { (0d, DayPhase.Morning), (179.99, DayPhase.Morning),
            (180d, DayPhase.Day), (599.99, DayPhase.Day), (600d, DayPhase.Evening), (86400d, DayPhase.Evening) })
            Check(WorldClock.PhaseAt(time) == phase, $"Wrong phase at {time}.");
        var clock = new WorldClock(179.9);
        clock.Advance(86400, WorldMode.Pause);
        Check(clock.ActiveSeconds == 179.9, "Pause advanced the morning.");
        clock.Advance(0.1, WorldMode.Observation);
        Check(WorldClock.PhaseAt(clock.ActiveSeconds) == DayPhase.Day, "Resume missed the boundary.");
    }

    public static void FrameRates()
    {
        foreach (int fps in new[] { 15, 30, 60, 120, 144 })
        {
            var clock = new WorldClock();
            for (int i = 1; i <= 600 * fps; i++)
            {
                clock.Advance(1d / fps, WorldMode.Location);
                var expected = i < 180 * fps ? DayPhase.Morning : i < 600 * fps ? DayPhase.Day : DayPhase.Evening;
                Check(WorldClock.PhaseAt(clock.ActiveSeconds) == expected, "Phase depends on frame rate.");
            }
            Check(Math.Abs(clock.ActiveSeconds - 600) < 1e-10, $"Drift at {fps} FPS.");
        }
    }

    public static void ResumeNearBoundary()
    {
        foreach (var (frame, boundary, phase) in new[] { (10786, 180, DayPhase.Day), (35989, 600, DayPhase.Evening) })
        {
            var clock = new WorldClock();
            for (int i = 0; i < frame; i++) clock.Advance(1d / 60, WorldMode.Location);
            var state = WorldSnapshot.New(Guid.NewGuid()) with
                { ActiveSeconds = clock.ActiveSeconds, Mode = MeadowMode.Explore };
            var restored = new WorldClock(WorldCodec.Decode(WorldCodec.Encode(state)).State!.ActiveSeconds);
            for (int i = frame; i < boundary * 60; i++) restored.Advance(1d / 60, WorldMode.Location);
            Check(WorldClock.PhaseAt(restored.ActiveSeconds) == phase, $"Late phase at {restored.ActiveSeconds:R}.");
        }
    }

    public static void ResumeTomorrow()
    {
        var dir = Directory.CreateTempSubdirectory("PetsClock-");
        try
        {
            var date = new DateOnly(2026, 12, 31);
            var state = WorldSnapshot.New(Guid.NewGuid()) with
                { Revision = 1, DaysLived = 5, ActiveSeconds = 179.9, Mode = MeadowMode.Close };
            using (var store = WorldStore.Open(dir.FullName).Store!)
                Check(store.Commit(state, date) == WriteResult.Success, "First save failed.");
            var opened = WorldStore.Open(dir.FullName);
            using var next = opened.Store!;
            Check(opened.State == state, "Reopening changed the day.");
            var clock = new WorldClock(opened.State!.ActiveSeconds);
            clock.Advance(TimeSpan.FromDays(1).TotalSeconds, WorldMode.Start);
            var saved = opened.State with { Revision = 2, ActiveSeconds = clock.ActiveSeconds };
            Check(saved == state with { Revision = 2 } && next.Commit(saved, date.AddDays(1)) == WriteResult.Success,
                "Calendar rollover changed world progress.");
            Check(Directory.GetFiles(dir.FullName, "daily-*.json", SearchOption.AllDirectories).Length == 2,
                "Daily rotation did not follow the calendar.");
        }
        finally { dir.Delete(true); }
    }

    public static void SnapshotVersions()
    {
        var state = WorldSnapshot.New(Guid.NewGuid()) with
            { DaysLived = 12, Mode = MeadowMode.Explore, Audio = AudioLevels.Defaults.With(Channel.Leaf, new(43, true)) };
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        ReadResult Decode() => WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc));
        doc["ActiveSeconds"] = -0.5;
        Check(Decode().Status == ReadStatus.Invalid, "Negative time accepted.");
        doc.Remove("ActiveSeconds");
        Check(Decode().Status == ReadStatus.Invalid, "Missing current time silently reset.");
        doc.AsObject().Remove("HouseSeen");
        KitchenTests.Legacy(doc);
        doc["Version"] = 2;
        doc.Remove("Route");
        Check(Decode().State == state, "Lost progress or sound from version 2.");
        doc.Remove("Audio");
        Check(Decode().Status == ReadStatus.Invalid, "Incomplete version 2 accepted.");
        doc["Version"] = 1;
        Check(Decode().State == state with { Audio = AudioLevels.Defaults }, "Version 1 upgrade failed.");
        doc["ActiveSeconds"] = 600;
        Check(Decode().Status == ReadStatus.Invalid, "Mixed schema accepted.");
    }
}
