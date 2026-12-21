using System;

namespace Pets.Rules;

public sealed class Cup
{
    public const int Portions = WaterFill.Capacity;
    public const double ReturnSeconds = 0.85;
    private double _elapsed = ReturnSeconds;
    public int Remaining { get; private set; } = Portions;
    public double Level => Remaining / (double)Portions;
    public bool Available => Remaining > 0;
    public bool Returning => !Available && _elapsed < ReturnSeconds;
    public double ReturnProgress => Math.Min(1, _elapsed / ReturnSeconds);

    public static Cup Restore(CupSnapshot state)
    {
        if (!state.Valid) throw new ArgumentException("Invalid cup.", nameof(state));
        return new() { Remaining = state.Portions };
    }

    public void Sip()
    {
        if (!Available) throw new InvalidOperationException("The cup is empty.");
        if (--Remaining == 0) _elapsed = 0;
    }

    public void Fill(int portions)
    {
        if (portions < Remaining || portions > Portions) throw new ArgumentOutOfRangeException(nameof(portions));
        Remaining = portions;
    }

    public void Tick(double seconds)
    {
        if (Returning && seconds > 0) _elapsed += seconds;
    }
}
