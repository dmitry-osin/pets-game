using System;

namespace Pets.Rules;

public enum Vessel { Cup, WateringCan }
public enum StopKind { Manual, Removed, Leave, Close, Pause }

public readonly record struct WaterFillSnapshot(Vessel Vessel, int Filled);

// Only the stream into a vessel is timed here. The spring waterfall runs independently.
public sealed class WaterFill
{
    private enum Phase { Off, Filling, Finishing }
    public const int Capacity = 4;
    // Adjacent frames can straddle the same boundary by a few floating-point bits.
    private const double BoundaryTolerance = 1e-12;

    private Phase _phase;
    private Vessel _vessel;
    private double _elapsed;
    private double Step => _vessel == Vessel.Cup ? 0.75 : 1;

    public int Filled { get; private set; }
    public bool Paused { get; private set; }
    public bool Flowing => !Paused && _phase != Phase.Off;
    public bool Finishing => _phase == Phase.Finishing;

    // Normalized visual level. Only Filled can be spent or saved.
    public double Level => (Filled - (Finishing ? 1 : 0) + _elapsed / Step) / Capacity;

    public void Start(Vessel vessel, int filled)
    {
        if (!Enum.IsDefined(vessel)) throw new ArgumentOutOfRangeException(nameof(vessel));
        if (filled is < 0 or > Capacity) throw new ArgumentOutOfRangeException(nameof(filled));
        _vessel = vessel;
        Filled = filled;
        _elapsed = 0;
        Paused = false;
        _phase = filled == Capacity ? Phase.Off : Phase.Filling;
    }

    public int Advance(double seconds)
    {
        if (!Flowing || !double.IsFinite(seconds) || seconds <= 0) return Filled;
        _elapsed += seconds;
        while (_elapsed >= Step - BoundaryTolerance)
        {
            if (Finishing) return Close();
            _elapsed -= Step;
            if (_elapsed < BoundaryTolerance) _elapsed = 0;
            Filled++;
            if (Filled == Capacity) return Close();
        }
        return Filled;
    }

    public int Stop(StopKind reason)
    {
        if (!Enum.IsDefined(reason)) throw new ArgumentOutOfRangeException(nameof(reason));
        if (reason == StopKind.Pause)
        {
            Paused = _phase != Phase.Off;
            return Filled;
        }
        if (reason != StopKind.Manual) return Close();
        if (Paused || Finishing) return Filled;
        if (_elapsed == 0) return Close();

        // Commit now. The remaining animation must not add another portion.
        Filled++;
        _phase = Phase.Finishing;
        return Filled;
    }

    public void Resume() => Paused = false;

    private int Close()
    {
        _phase = Phase.Off;
        Paused = false;
        _elapsed = 0;
        return Filled;
    }

    public WaterFillSnapshot Capture() => new(_vessel, Filled);

    public static WaterFill Restore(WaterFillSnapshot snapshot)
    {
        var water = new WaterFill();
        water.Start(snapshot.Vessel, snapshot.Filled);
        water.Close();
        return water;
    }
}
