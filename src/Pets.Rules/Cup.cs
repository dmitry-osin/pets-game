namespace Pets.Rules;

public sealed class Cup
{
    public const int Portions = 4;
    public const double FillSeconds = 2;
    public const double ReturnSeconds = 0.85;
    private double _elapsed;

    public static Cup Restore(CupSnapshot state)
    {
        if (!state.Valid) throw new System.ArgumentException("Invalid cup.", nameof(state));
        if (state.Portions > 0) return new() { Level = (double)state.Portions / Portions };
        // The return flight is over. Keep the 0.1 refill timer until manual filling is introduced.
        return new() { Available = false, Level = state.RefillElapsed / FillSeconds,
            _elapsed = ReturnSeconds + state.RefillElapsed };
    }

    public double Level { get; private set; } = 1;
    public bool Available { get; private set; } = true;
    public bool Returning => !Available && _elapsed < ReturnSeconds;
    public double ReturnProgress => System.Math.Min(1, _elapsed / ReturnSeconds);

    public void Sip()
    {
        if (!Available)
            throw new System.InvalidOperationException("The cup is refilling.");
        Level -= 1.0 / Portions;
        Available = Level > 0;
        _elapsed = 0;
    }

    public void Tick(double seconds)
    {
        if (Available || seconds <= 0)
            return;
        _elapsed += seconds;
        if (Returning)
            return;
        Level = System.Math.Min(1, (_elapsed - ReturnSeconds) / FillSeconds);
        Available = Level == 1;
    }
}
