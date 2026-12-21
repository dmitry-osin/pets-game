using System.Text.Json;
using Pets.Rules;

namespace Pets.Checks;

internal static class WaterFillTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    private static readonly (Vessel Vessel, double Step)[] Vessels =
        [(Vessel.Cup, 0.75), (Vessel.WateringCan, 1.0)];

    private static WaterFill Begin(Vessel vessel, int filled = 0)
    {
        var water = new WaterFill();
        water.Start(vessel, filled);
        return water;
    }

    public static void StopAt1200()
    {
        foreach (var (vessel, _) in Vessels)
        foreach (var stop in new[] { StopKind.Manual, StopKind.Removed, StopKind.Leave, StopKind.Close })
        {
            var water = Begin(vessel);
            Check(water.Advance(1.2) == 1, "Only one whole portion before stopping.");
            int expected = stop == StopKind.Manual ? 2 : 1;
            Check(water.Stop(stop) == expected, $"Unexpected {vessel} amount on {stop}.");
            Check(water.Stop(StopKind.Manual) == expected, "A repeated stop cannot grant another portion.");
            Check(water.Stop(StopKind.Close) == expected && water.Advance(10) == expected,
                "Exit during top-up changes the result.");
            Check(!water.Flowing && !water.Finishing, "No stream left after closing.");
        }
    }

    public static void StopAt750Cup()
    {
        var water = Begin(Vessel.Cup);
        Check(water.Advance(0.75) == 1 && water.Stop(StopKind.Manual) == 1, "No second portion yet.");
        Check(!water.Finishing && !water.Flowing, "Nothing to finish on a boundary.");
        foreach (var (vessel, step) in Vessels)
        {
            Check(Begin(vessel).Stop(StopKind.Manual) == 0, "Opening alone is not a portion.");
            var before = Begin(vessel);
            Check(before.Advance(step - 0.000001) == 0, "No early portion.");
            var after = Begin(vessel);
            after.Advance(step + 0.000001);
            Check(after.Stop(StopKind.Manual) == 2, "A real fraction belongs to the next portion.");
        }
    }

    public static void PauseHalf()
    {
        foreach (var (vessel, step) in Vessels)
        {
            var water = Begin(vessel, 1);
            water.Advance(step / 2);
            Check(water.Stop(StopKind.Pause) == 1 && water.Paused, "Pause cannot round up.");
            Check(water.Advance(50) == 1 && water.Level == 0.375, "Pause must freeze the partial portion.");
            water.Resume();
            Check(water.Advance(step / 2) == 2 && water.Level == 0.5, "Resume from the same phase.");
            water.Advance(step / 2);
            water.Stop(StopKind.Pause);
            Check(water.Stop(StopKind.Close) == 2, "Closing while paused keeps only complete portions.");
            water.Resume();
            Check(water.Advance(10) == 2 && !water.Flowing, "Resume after closing must not restart.");
        }
    }

    public static void Full()
    {
        foreach (var (vessel, step) in Vessels)
        for (int initial = 0; initial <= 4; initial++)
        {
            var water = Begin(vessel, initial);
            Check(water.Flowing == (initial < 4), "No supply to an already full vessel.");
            if (initial < 4)
            {
                Check(water.Advance((4 - initial) * step - 0.01) == 3 && water.Flowing, "Stopped early.");
                Check(water.Advance(0.01) == 4, "Fill exactly to the rim.");
            }
            Check(!water.Flowing && water.Level == 1 && water.Advance(100) == 4 &&
                water.Stop(StopKind.Manual) == 4, "No fifth portion.");
        }
    }

    public static void FrameRates()
    {
        foreach (var (vessel, step) in Vessels)
        foreach (int fps in new[] { 30, 60, 120 })
        {
            for (int i = 1; i <= 4 * step * fps; i++)
            {
                var water = Begin(vessel);
                for (int frame = 0; frame < i; frame++) water.Advance(1d / fps);
                double portions = i / (fps * step);
                string at = $"{vessel} at frame {i}, {fps} Hz";
                Check(water.Filled == (int)portions, $"Wrong whole portion for {at}.");
                Check(Math.Abs(water.Level - portions / 4) < 1e-12, $"Level drift for {at}.");
                Check(water.Stop(StopKind.Manual) == (int)Math.Ceiling(portions), $"Extra portion for {at}.");
            }
        }
    }

    public static void TopUpOnce()
    {
        foreach (var (vessel, step) in Vessels)
        {
            var water = Begin(vessel, 2);
            water.Advance(step / 4);
            var level = water.Level;
            Check(water.Stop(StopKind.Manual) == 3 && water.Finishing && water.Level == level,
                "Commit immediately without jumping the displayed level.");
            water.Stop(StopKind.Manual);
            Check(water.Advance(step / 4) == 3 && water.Level == 0.625, "Continue this portion only.");
            water.Stop(StopKind.Pause);
            Check(water.Advance(step) == 3 && water.Level == 0.625, "Pause during the visual finish.");
            water.Resume();
            Check(water.Advance(step / 2) == 3 && !water.Finishing && !water.Flowing, "Finish exactly once.");
            Check(water.Level == 0.75 && water.Advance(20) == 3, "No new portion after the top-up.");
        }
    }

    public static void Snapshot()
    {
        foreach (var (vessel, _) in Vessels)
        foreach (bool manual in new[] { false, true })
        {
            var water = Begin(vessel);
            water.Advance(1.2);
            if (manual) water.Stop(StopKind.Manual);
            var snapshot = water.Capture();
            int expected = manual ? 2 : 1;
            Check(water.Advance(5) == (manual ? 2 : 4), "Autosaving never stops a live stream.");
            var json = JsonSerializer.Serialize(snapshot);
            var restored = WaterFill.Restore(JsonSerializer.Deserialize<WaterFillSnapshot>(json));
            restored.Resume();
            Check(restored.Capture() == snapshot && snapshot.Vessel == vessel && snapshot.Filled == expected,
                "Persist only committed portions.");
            Check(!restored.Flowing && !restored.Finishing && restored.Advance(60) == expected &&
                restored.Level == expected / 4d, "No flow or pending animation after a restart.");
        }
    }

    public static void MixedSteps()
    {
        foreach (var (vessel, step) in Vessels)
        for (int whole = 1; whole <= 4; whole++)
        {
            int hundredths = (int)(whole * step * 100);
            for (int i = 1; i < hundredths; i++)
            {
                var water = Begin(vessel);
                water.Advance(i / 100d);
                water.Advance((hundredths - i) / 100d);
                Check(water.Filled == whole && water.Stop(StopKind.Manual) == whole,
                    $"Split boundary on {vessel} at {i} + {hundredths - i} hundredths.");
            }
        }
    }

    public static void Restart()
    {
        var water = Begin(Vessel.Cup, 3);
        water.Advance(0.1);
        Check(water.Stop(StopKind.Manual) == 4 && water.Advance(12) == 4,
            "Manual finish at the rim cannot grant a fifth portion.");
        water.Start(Vessel.WateringCan, 1);
        Check(water.Advance(0.8) == 1 && water.Stop(StopKind.Removed) == 1, "Removal drops the fraction.");
        water.Start(Vessel.WateringCan, water.Filled);
        Check(water.Advance(0.2) == 1 && water.Advance(0.8) == 2, "New fill starts at a whole portion.");
        water.Stop(StopKind.Pause);
        water.Stop(StopKind.Manual);
        water.Resume();
        Check(water.Advance(1) == 3, "A paused stream ignores a stray manual stop.");
    }

    public static void InvalidInput()
    {
        var water = Begin(Vessel.Cup, 1);
        foreach (double dt in new[] { -1d, 0, double.NaN, double.PositiveInfinity })
            Check(water.Advance(dt) == 1 && water.Level == 0.25, "Invalid step changed the level.");
        foreach (var snapshot in new WaterFillSnapshot[] { new(Vessel.Cup, -1), new(Vessel.WateringCan, 5),
            new((Vessel)99, 2) })
        {
            try { WaterFill.Restore(snapshot); }
            catch (ArgumentOutOfRangeException) { continue; }
            throw new InvalidOperationException("Accepted an invalid water snapshot.");
        }
    }
}
