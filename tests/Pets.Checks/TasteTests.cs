using Pets.Rules;

namespace Pets.Checks;

internal static class TasteTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void TasteOnce()
    {
        int[] bites = [3,1,2,2,1,2,3,3,3,4,5,4,4,4];
        Flavor[] tastes = [Flavor.Sweet, Flavor.Sweet, Flavor.Sweet, Flavor.Juicy, Flavor.Sour,
            Flavor.Sour, Flavor.Juicy, Flavor.Sour, Flavor.Sour, Flavor.Sweet, Flavor.Juicy,
            Flavor.Sweet, Flavor.Juicy, Flavor.Juicy];
        foreach (var kind in Enum.GetValues<FruitKind>())
        {
            int n = (int)kind;
            var spec = FruitCatalog.Get(kind);
            Check(spec.Bites == bites[n] && spec.Flavor == tastes[n] &&
                spec.NeedsPeeling == (n is 6 or 7 or 8 or 10 or 11), kind.ToString());
            var stock = new Pantry();
            var id = stock.Harvest(kind, Location.Meadow);
            for (int left = bites[n]; left > 0; left--)
            {
                var response = Taste.AtBite(kind, stock.Outside.Single().Remaining);
                Check(response.Taste == (left == bites[n] ? tastes[n] : null), $"Taste at {kind}/{left}");
                Check(response.Hearts == (kind == FruitKind.Apple && left == 4), "Favorite reaction.");
                Check(stock.Bite(id) == left-1, "One bite per contact.");
                stock = Pantry.Restore(stock.Capture());
            }
            Check(stock.Outside.Count == 0, "Remove the last piece.");
        }
    }

    public static void ReturnBanana()
    {
        var stock = new Pantry();
        var id = stock.Harvest(FruitKind.Banana, Location.Pots);
        stock.Peel(id);
        stock = Pantry.Restore(stock.Capture());
        Check(stock.Outside.Single() is { Peeled:true, Remaining:4 }, "Interrupt before first bite.");
        stock.Bite(id);
        stock.Return(id);
        stock.Reserve(FruitKind.Banana);
        stock.Take(FruitKind.Banana, Location.Kitchen);
        Check(stock.Outside.Single() is { Peeled:false, Remaining:4 }, "Whole in its peel.");
    }

    public static void TravellingSelection()
    {
        foreach (var kind in Enum.GetValues<FruitKind>())
        {
            var stock = new Pantry();
            stock.Store(kind, 1);
            var choice = FruitSelection.For(kind);
            var state = WorldSnapshot.New(Guid.NewGuid()) with
                { Mode = MeadowMode.Explore, Choice = choice, Basket = stock.Capture() };
            Check(WorldCodec.Decode(WorldCodec.Encode(state)).State == state, "Restore selected kind.");
            var order = new TransferOrder(Location.Meadow, choice);
            order.Confirm(7, Location.Orchard);
            Check(order.Commit(7,stock)?.Kind == kind, $"Carried {kind}.");
        }
    }
}
