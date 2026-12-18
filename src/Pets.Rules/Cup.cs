namespace Pets.Rules;

public sealed class Cup
{
    private const int Portions = 4;
    private const double FillSeconds = 2;
    public const double ReturnSeconds = 0.85;
    private double _elapsed;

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
