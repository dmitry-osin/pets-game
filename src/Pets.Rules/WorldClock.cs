using System;

namespace Pets.Rules;

public enum WorldMode
{
    Start, Intro, Replay, Location, Close, Care, Observation, Basket, Easel, Spring,
    Cutaway, Preview, Map, Book, Settings, Pause, Interrupted, Night
}

public enum DayPhase { Morning, Day, Evening }

public sealed class WorldClock
{
    private double _roundoff;
    public double ActiveSeconds { get; private set; }

    public WorldClock(double activeSeconds = 0)
    {
        if (!double.IsFinite(activeSeconds) || activeSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(activeSeconds));
        ActiveSeconds = activeSeconds;
    }

    public double Advance(double seconds, WorldMode mode)
    {
        if (mode is not (WorldMode.Location or WorldMode.Close or WorldMode.Care or WorldMode.Observation
            or WorldMode.Basket or WorldMode.Easel or WorldMode.Spring)) return 0;
        if (!double.IsFinite(seconds) || seconds <= 0) return 0;

        // Compensate for lost fractions so many small frames reach the same boundary as one long step.
        double step = seconds - _roundoff;
        double next = ActiveSeconds + step;
        if (!double.IsFinite(next)) return 0;
        _roundoff = (next - ActiveSeconds) - step;
        ActiveSeconds = next;
        return seconds;
    }

    // A snapshot stores seconds, not the accumulator's residual. Allow one last-bit
    // rounding error when the first frames after a reload land on a boundary.
    public static DayPhase PhaseAt(double activeSeconds) => Math.BitIncrement(activeSeconds) switch
    {
        < 180 => DayPhase.Morning,
        < 600 => DayPhase.Day,
        _ => DayPhase.Evening
    };
}
