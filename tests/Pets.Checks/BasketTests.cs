using Pets.Rules;

namespace Pets.Checks;

// Preserve the 0.1 exchange and generation checks for legacy worlds.
// Current finite stock and migration are covered by PantryTests and KitchenTests.
internal static class BasketTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static Apple Take(Basket basket, int slot)
    {
        basket.Select(slot);
        return basket.Take();
    }

    private static void FillOutside(Basket basket)
    {
        for (int i = 0; i < 3; i++)
        {
            Take(basket, i);
            Check(basket.Refill(i, basket.Generation(i)), "Empty place must refill once.");
        }
    }

    public static void SelectedAppleHitsFlower()
    {
        var basket = new Basket();
        basket.Select(1);
        var apple = new Target(TargetKind.Object, (ulong)basket.At(1)!.Id);
        var flower = new Target(TargetKind.Decoration, 10);
        var lawn = new Target(TargetKind.Ground, 11);
        var hit = TargetOrder.Pick([lawn, flower], apple);
        Check(hit == flower, "A flower wins over the destination under it.");
        Check(TargetOrder.Pick([flower, lawn, apple], apple) == apple, "Grab the selected fruit in front.");
        Check(TargetOrder.Pick([flower], apple, lawn) == lawn, "Keep a gesture started on the lawn.");
        Check(TargetOrder.Pick([lawn], apple) == lawn, "Free grass remains available for placement.");
    }

    public static void ReserveCancel()
    {
        var b = new Basket();
        b.Select(0);
        Check(b.Selected == 0, "Reserve the first fruit.");
        b.Select(2);
        b.Cancel();
        Check(b.Selected == null && b.Outside.Count == 0, "Clear only the reservation.");
        for (int i = 0; i < 3; i++)
            Check(b.At(i)?.Id == i + 1 && b.Generation(i) == 0, "No exchange or timer.");
    }

    public static void OldestWhole()
    {
        var b = new Basket(2, 4, 4);
        FillOutside(b);
        var hand = Take(b, 1);
        Check(b.At(1)?.Id == 2, "B returns before bitten A.");
        Check(b.Outside.Count == 3 && b.Outside.Contains(hand), "Count the hand exactly once.");
        Check(b.Outside[0].Remaining == 2, "Keep A's bite.");
    }

    public static void AllBitten()
    {
        var b = new Basket(2, 1, 3);
        FillOutside(b);
        Take(b, 2);
        Check(b.At(2) is { Id: 1, Remaining: 2 }, "Return A with the same bite.");
        var again = Take(b, 2);
        Check(again.Id == 1 && again.Remaining == 2 && again.Order == 5, "Start a new stay.");
        Check(b.At(2)?.Id == 6, "The whole apple returns first.");
    }

    public static void StaleRefill()
    {
        var b = new Basket();
        Take(b, 0);
        var old = b.Generation(0);
        Check(b.Refill(0, old) && !b.Refill(0, old), "Reject a second delivery.");
        Take(b, 0);
        Check(!b.Refill(0, old) && b.At(0) == null, "Reject an earlier vacancy.");
        Check(b.Refill(0, b.Generation(0)), "Current delivery.");
        Take(b, 1);
        Take(b, 0);
        Check(!b.Refill(0, b.Generation(0)), "Exchange keeps place occupied.");
        Check(b.Refill(1, b.Generation(1)), "Another place may refill.");
        var ids = b.Outside.Select(a => a.Id).ToHashSet();
        for (int i = 0; i < 3; i++) ids.Add(b.At(i)!.Id);
        Check(ids.Count == 6 && b.Outside.Count == 3, "Six distinct apples.");
    }

    public static void ProtectedFruit()
    {
        var b = new Basket();
        FillOutside(b);
        b.ProtectedId = 1;
        Take(b, 0);
        Check(b.At(0)?.Id == 2, "Skip the apple in use.");
        b.ProtectedId = null;
        Take(b, 0);
        Check(b.At(0)?.Id == 1, "Release protection.");
        Take(b, 0);
        Check(b.At(0)?.Id == 3, "B now ranks after C.");
    }
}
