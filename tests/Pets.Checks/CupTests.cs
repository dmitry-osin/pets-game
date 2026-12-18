using Pets.Rules;

namespace Pets.Checks;

internal static class CupTests
{
    private static readonly Target Drink = new(TargetKind.Object, 14);

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static void OneSip()
    {
        var cup = new Cup();
        var meal = new Feeding();
        meal.Offer(Drink);
        long token = meal.BeginPortion();
        for (int i = 0; i < 2; i++)
            if (meal.Contact(token)) cup.Sip();
        Check(cup.Level == 0.75, "Duplicate contact spent water twice.");
    }

    public static void CupOverFace()
    {
        var meal = new Feeding();
        meal.Offer(Drink);
        long token = meal.BeginPortion();
        var hit = TargetOrder.Pick([new(TargetKind.Leaf, 2), Drink], meal.Item);
        Check(hit == Drink, "Cup must own the click.");
        meal.Withdraw();
        Check(!meal.Contact(token), "No late sip.");
    }

    public static void Partial()
    {
        var cup = new Cup();
        cup.Sip();
        cup.Tick(300);
        Check(cup.Level == 0.75 && cup.Available, "No automatic top-up.");
    }

    private static Cup Drain()
    {
        var cup = new Cup();
        for (int i = 0; i < 4; i++) cup.Sip();
        return cup;
    }

    public static void Empty()
    {
        var cup = Drain();
        cup.Tick(Cup.ReturnSeconds * 0.9);
        Check(cup.Returning && cup.Level == 0 && !cup.Available, "Return empty.");
        cup.Tick(Cup.ReturnSeconds * 0.1 + 0.5);
        Check(!cup.Returning && Math.Abs(cup.Level - 0.25) < 1e-6, "Fill at home only.");
        cup.Tick(10);
        Check(cup.Available && cup.Level == 1, "Full and ready.");
    }

    public static void PauseFill()
    {
        var cup = Drain();
        cup.Tick(Cup.ReturnSeconds + 1);
        cup.Tick(0);
        Check(!cup.Available && cup.Level == 0.5, "Pause during refill.");
        cup.Tick(1);
        Check(cup.Level == 1, "Resume from half full.");
    }
}
