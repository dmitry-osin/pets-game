using System;

namespace Pets.Rules;

public sealed class Needs(CareDay day, double thirst = 0, double hunger = 0)
{
    private double _drinkError, _foodError;
    public double Thirst { get; private set; } = thirst;
    public double Hunger { get; private set; } = hunger;
    private double DrinkAt => day.Drank ? 300 : 60;
    private double EatAt => day.Ate ? 420 : 120;
    public bool Thirsty => Thirst >= DrinkAt;
    public bool Hungry => Hunger >= EatAt;
    internal bool DueSoon => !Thirsty && DrinkAt-Thirst<=5 || !Hungry && EatAt-Hunger<=5;

    public static FruitKind? RipeTreat(OrchardState orchard, GardenState garden)
    {
        if (orchard.Apples.Contains(0)) return FruitKind.Apple;
        if (orchard.Pears.Contains(0)) return FruitKind.Pear;
        for (int i = 0; i < 4; i++)
        {
            var pot = garden.At(i);
            if (pot.Slots.Contains(GrowthStage.Ripe)) return pot.Kind;
        }
        return null;
    }

    public void Advance(Occupation current, double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        var (drink, food) = current switch
        {
            Occupation.Normal => (1d, 1d),
            Occupation.Ball => (1.5, 1.5),
            Occupation.Tickle => (1.5, 1.25),
            Occupation.Move => (1.25, 1.25),
            Occupation.Pet or Occupation.Draw => (.75, .75),
            Occupation.Watch or Occupation.Rest => (.5, .5),
            _ => throw new ArgumentOutOfRangeException(nameof(current))
        };
        if (!Thirsty) Thirst = Add(Thirst, seconds * drink, DrinkAt, ref _drinkError);
        if (!Hungry) Hunger = Add(Hunger, seconds * food, EatAt, ref _foodError);
    }

    private static double Add(double value, double amount, double limit, ref double error)
    {
        double step = amount - error;
        double next = value + step;
        error = (next - value) - step;
        return Math.BitIncrement(next) >= limit ? limit : next;
    }

    public bool Record(Serving portion)
    {
        if (!day.Record(portion)) return false;
        if (portion.Kind == ServingKind.Sip) Thirst = _drinkError = 0;
        else Hunger = _foodError = 0;
        return true;
    }
}
