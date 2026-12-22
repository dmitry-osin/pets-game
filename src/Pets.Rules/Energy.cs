using System;

namespace Pets.Rules;

public enum Occupation { Normal, Ball, Tickle, Move, Pet, Draw, Watch, Rest }
public enum EnergyBand { Fresh, Calm, Tired, Sleepy }

public sealed class Energy
{
    private const double Calm = 180, Tired = 420;
    public const double Limit = 600;
    private double _roundoff;

    public double Fatigue { get; private set; }
    public EnergyBand Band => Fatigue switch
    {
        < Calm => EnergyBand.Fresh,
        < Tired => EnergyBand.Calm,
        < Limit => EnergyBand.Tired,
        _ => EnergyBand.Sleepy
    };

    public Energy(double fatigue = 0)
    {
        if (fatigue is not (>= 0 and <= Limit)) throw new ArgumentOutOfRangeException(nameof(fatigue));
        Fatigue = fatigue;
    }

    public EnergyBand Advance(Occupation current, double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return Band;
        double rate = current switch
        {
            Occupation.Normal => 1,
            Occupation.Ball or Occupation.Tickle => 1.5,
            Occupation.Move => 1.25,
            Occupation.Pet => -1,
            Occupation.Draw or Occupation.Watch => -.5,
            Occupation.Rest => -.25,
            _ => throw new ArgumentOutOfRangeException(nameof(current))
        };

        // Rest cannot push a fresh pet up to the calm floor or cross it from above.
        if (rate < 0 && Fatigue <= Calm) return Band;
        double change = rate * seconds - _roundoff;
        double next = Fatigue + change;
        double bounded = Math.Clamp(next, rate < 0 ? Calm : 0, Limit);
        _roundoff = bounded == Limit || bounded == Calm ? 0 : (next - Fatigue) - change;
        Fatigue = bounded;
        return Band;
    }

    public void Wake() => Fatigue = _roundoff = 0;
}
