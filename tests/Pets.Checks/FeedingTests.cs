using Pets.Rules;

namespace Pets.Checks;

internal static class FeedingTests
{
    private static readonly Target Fruit = new(TargetKind.Object, 1);

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static Pantry Start(Feeding feeding)
    {
        var basket = new Pantry();
        basket.Reserve(FruitKind.Apple);
        basket.Take(FruitKind.Apple, Location.Meadow);
        feeding.Offer(Fruit);
        return basket;
    }

    public static void WithdrawBeforeBite()
    {
        var f = new Feeding();
        var b = Start(f);
        var token = f.BeginPortion();
        f.Withdraw();
        Check(!f.Contact(token), "Withdrawn before contact.");
        Check(b.Outside.Single().Remaining == 4 && !f.Chewing, "Fruit intact.");
        f.Offer(Fruit);
        var next = f.BeginPortion();
        Check(next != token && !f.Contact(token), "No late bite on re-entry.");
        f.Finish(token);
        Check(f.Contact(next), "Fresh portion.");
    }

    public static void BiteTwiceSameToken()
    {
        var f = new Feeding();
        var b = Start(f);
        var token = f.BeginPortion();
        Check(f.Contact(token) && b.Bite(b.Outside.Single().Id) == 3, "One bite.");
        Check(!f.Contact(token) && f.Chewing, "Reject duplicate.");
        f.Finish(token);
        Check(!f.Contact(token) && !f.Chewing, "Reject delayed duplicate.");
    }

    public static void AppleOverNose()
    {
        var f = new Feeding();
        Start(f);
        var token = f.BeginPortion();
        var hit = TargetOrder.Pick([new(TargetKind.Leaf, 2), Fruit], f.Item);
        Check(hit == f.Item, "Apple owns click.");
        f.Withdraw();
        Check(f.Item == default && !f.Contact(token), "Stop without a nose cue.");
    }

    public static void CarryMidChew()
    {
        var f = new Feeding();
        var b = Start(f);
        var token = f.BeginPortion();
        Check(f.Contact(token), "Accept.");
        b.Bite(b.Outside.Single().Id);
        f.Withdraw();
        Check(f.Chewing && !f.Contact(token), "Finish only the accepted bite.");
        f.Finish(token + 1);
        Check(f.Chewing, "A foreign callback cannot free the pet.");
        f.Finish(token);
        f.Finish(token);
        Check(!f.Chewing && f.Item == default && b.Outside.Single().Remaining == 3, "Ready to lift.");
    }

    // Legacy 0.1: automatic exchange only existed before the common pantry.
    public static void EatAfterExchange()
    {
        var b = new Basket();
        for (int i = 0; i < 3; i++)
        {
            b.Select(i);
            var id = b.Take().Id;
            for (int j = 0; j <= i; j++) b.Bite(id);
            b.Refill(i, b.Generation(i));
        }
        b.Select(0);
        b.Take();
        Check(b.At(0) is { Id: 1, Remaining: 3 }, "A returned with a bite.");
        b.Select(0);
        Check(b.Take().Id == 1, "Take the same apple.");
        Check(b.Bite(1) == 2 && b.Bite(1) == 1 && b.Bite(1) == 0, "Eat the remainder.");
        Check(b.Outside.Count == 2 && b.Outside.All(a => a.Id != 1), "Free the outside place.");
    }
}
