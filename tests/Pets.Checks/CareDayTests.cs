using Pets.Rules;

namespace Pets.Checks;

internal static class CareDayTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static Serving Offer(Feeding feeding, long session, ServingKind kind)
    {
        feeding.Offer(new Target(TargetKind.Object, kind == ServingKind.Bite ? 1UL : 2UL));
        return feeding.BeginPortion(session, kind);
    }

    public static void OnlyAtContact()
    {
        var day = new CareDay(1);
        var meal = new Feeding();
        foreach (var kind in Enum.GetValues<ServingKind>())
        {
            var portion = Offer(meal, 1, kind);
            meal.Withdraw();
            Check(!meal.Contact(portion.Token), "Withdrawal cancels the pending contact.");
            Check(!day.Ate && !day.Drank && !day.ReadyForBed, "Approach does not count.");
        }
        var bite = Offer(meal, 1, ServingKind.Bite);
        Check(meal.Contact(bite.Token) && day.Record(bite), "Accept the new offer.");
        meal.Withdraw();
        meal.Finish(bite.Token);
        Check(day.Ate && !day.Drank && !day.ReadyForBed, "Withdrawal after contact keeps one mark.");
    }

    public static void DuplicateToken()
    {
        var meal = new Feeding();
        var day = new CareDay(7);
        var pantry = new Pantry();
        pantry.Reserve(FruitKind.Apple);
        var apple = pantry.Take(FruitKind.Apple, Location.Meadow);
        var cup = new Cup();
        var bite = Offer(meal, 7, ServingKind.Bite);
        for (int i = 0; i < 2; i++)
            if (meal.Contact(bite.Token)) { pantry.Bite(apple); Check(day.Record(bite), "New bite."); }
        Check(!day.Record(bite) && !day.Record(bite with { Kind = ServingKind.Sip }) && !day.Drank,
            "Duplicate reports cannot create a sip.");
        meal.Finish(bite.Token);
        var sip = Offer(meal, 7, ServingKind.Sip);
        for (int i = 0; i < 2; i++)
            if (meal.Contact(sip.Token)) { cup.Sip(); Check(day.Record(sip), "New sip."); }
        Check(day.ReadyForBed && !day.Record(bite) && !day.Record(sip), "Reject delayed callbacks.");
        Check(pantry.Outside.Single().Remaining == 3 && cup.Level == 0.75, "Exactly one bite and one sip.");
    }

    public static void EitherOrder()
    {
        foreach (var first in Enum.GetValues<ServingKind>())
        {
            var day = new CareDay(1);
            var other = first == ServingKind.Bite ? ServingKind.Sip : ServingKind.Bite;
            Check(day.Record(first, 1) && day.Record(first, 2) && !day.ReadyForBed, "One need remains.");
            Check(day.Record(other, 3) && day.ReadyForBed, "Both needs met.");
            Check(day.Record(ServingKind.Bite, 4) && day.Record(ServingKind.Sip, 5) && day.ReadyForBed,
                "Extra portions still count without revoking readiness.");
        }
    }

    public static void SessionBoundary()
    {
        var old = new Feeding();
        var previous = Offer(old, 3, ServingKind.Bite);
        var day = new CareDay(4, ate: false, drank: true);
        Check(!day.Record(previous) && !day.Ate && day.Drank, "Previous session cannot complete today's care.");
        var meal = new Feeding();
        var next = Offer(meal, 4, ServingKind.Bite);
        Check(previous.Token == next.Token && meal.Contact(next.Token) && day.Record(next) && day.ReadyForBed,
            "A fresh local token can repeat after restart.");
        Check(!day.Record(ServingKind.Sip, 0) && !day.Record((ServingKind)42, 2) &&
            day.Record(ServingKind.Sip, 2), "Invalid events must not consume a token.");
    }
}
