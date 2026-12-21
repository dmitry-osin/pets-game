using System;

namespace Pets.Rules;

public readonly record struct KitchenMove(bool BasketToTable, bool CupToTable);

public static class FirstKitchen
{
    public static KitchenMove Arrive(bool carryingCup, bool seen) => new(!seen, !seen && !carryingCup);
}

public sealed class KitchenTap
{
    private readonly WaterFill _fill = new();
    private double _idle;
    public bool Docked { get; private set; }
    public bool Running { get; private set; }
    public int Filled { get; private set; }
    public double Level => Running && Docked ? _fill.Level : Filled / (double)Cup.Portions;

    public void Open()
    {
        if (Running) return;
        _idle = 0;
        Running = true;
        if (Docked) Begin();
    }

    private void Begin()
    {
        _fill.Start(Vessel.Cup, Filled);
        Running = _fill.Flowing;
    }

    public void Dock(int portions)
    {
        if (Docked) return;
        if (portions is < 0 or > Cup.Portions) throw new ArgumentOutOfRangeException(nameof(portions));
        Docked = true;
        Filled = portions;
        _idle = 0;
        if (Running) Begin();
    }

    public void Splash() => _idle = 0;

    public int Advance(double seconds)
    {
        if (!Running || seconds <= 0 || !double.IsFinite(seconds)) return Filled;
        if (Docked)
        {
            Filled = _fill.Advance(seconds);
            Running = _fill.Flowing;
        }
        else
        {
            _idle += seconds;
            if (_idle >= 10 - 1e-10) Running = false;
        }
        return Filled;
    }

    public int Stop(StopKind reason)
    {
        if (Docked && Running)
        {
            Filled = _fill.Stop(reason);
            Running = _fill.Flowing;
        }
        else Running = false;
        if (reason == StopKind.Removed) Docked = false;
        return Filled;
    }
}
