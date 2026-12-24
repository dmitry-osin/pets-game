using System.Numerics;
using System.Text.Json;
using Pets.Rules;

namespace Pets.Checks;

internal static class PantryTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static Guid Take(Pantry pantry, FruitKind kind, Location place)
    {
        Check(pantry.Reserve(kind), $"Missing {kind}.");
        return pantry.Take(kind, place);
    }

    public static void FruitRows()
    {
        FruitKind[] kinds = [FruitKind.Strawberry, FruitKind.Blueberry, FruitKind.Raspberry,
            FruitKind.Blackberry, FruitKind.RedCurrant, FruitKind.Gooseberry, FruitKind.Mandarin,
            FruitKind.Lemon, FruitKind.Kiwi, FruitKind.Peach, FruitKind.Pineapple, FruitKind.Banana,
            FruitKind.Apple, FruitKind.Pear];
        int[] harvest = [3,5,4,4,5,4,3,3,3,2,1,4,8,6];
        int[] bites = [3,1,2,2,1,2,3,3,3,4,5,4,4,4];
        Check(kinds.SequenceEqual(Enum.GetValues<FruitKind>()), "Keep the catalog order stable.");
        var pantry = new Pantry();
        for (int i = 0; i < kinds.Length; i++)
        {
            var kind = kinds[i];
            var row = FruitCatalog.Get(kind);
            Check(row.Harvest == harvest[i] && row.Bites == bites[i], $"Wrong quantities for {kind}.");
            Check(row.Plant == (i < 6 ? FruitPlant.BerryBush : i < 12 ? FruitPlant.Pot : FruitPlant.Tree),
                $"Wrong plant for {kind}.");
            Check(row.Flavor == (i is 4 or 5 or 7 or 8 ? Flavor.Sour :
                i is 3 or 6 or 10 or 12 or 13 ? Flavor.Juicy : Flavor.Sweet), $"Wrong taste for {kind}.");
            Check(row.NeedsPeeling == (i is 6 or 7 or 8 or 10 or 11) && row.Favorite == (i == 12),
                $"Wrong preparation or preference for {kind}.");
            Check(pantry.Count(kind) == (kind == FruitKind.Apple ? 3 : 0), "Only three apples initially.");
        }
    }

    public static void ReserveCancel()
    {
        var p = new Pantry();
        Check(!p.Reserve(FruitKind.Pear), "Cannot reserve empty stock.");
        Check(p.Reserve(FruitKind.Apple) && p.Reserve(FruitKind.Apple), "Repeated selection is harmless.");
        Check(p.Count(FruitKind.Apple) == 3 && p.Outside.Count == 0, "Selection spends nothing.");
        p.CancelReservation();
        Check(p.Reserved == null && p.Count(FruitKind.Apple) == 3, "Cancel before extraction.");
        var id = Take(p, FruitKind.Apple, Location.Meadow);
        Check(p.Reserved == null && p.Count(FruitKind.Apple) == 2, "Charge once.");
        Check(p.Take(FruitKind.Apple, Location.Meadow) == Guid.Empty && p.Outside.Single().Id == id,
            "Do not repeat a completed take.");
        Check(p.Return(id) && !p.Return(id) && p.Count(FruitKind.Apple) == 3, "No double return.");
    }

    public static void Protected()
    {
        var p = new Pantry();
        var chosen = Take(p, FruitKind.Apple, Location.Orchard);
        var first = p.Harvest(FruitKind.Pear, Location.Orchard);
        for (int i = 0; i < 12; i++) p.Harvest(FruitKind.Apple, Location.Orchard);
        var fallen = p.Harvest(FruitKind.Apple, Location.Orchard);
        Check(p.Outside.Count == 14 && p.Outside.Any(f => f.Id == chosen) && p.Outside.Any(f => f.Id == fallen),
            "Keep the selection and the newly fallen apple.");
        Check(!p.Return(first) && p.Count(FruitKind.Pear) == 1, "Only the oldest free fruit returns.");
    }

    public static void SixLimits()
    {
        var p = new Pantry();
        int[] limits = [3,6,3,8,14,6,6];
        foreach (var place in Enum.GetValues<Location>())
        {
            int limit = limits[(int)place];
            var oldest = p.Harvest(FruitKind.Banana, place);
            p.Peel(oldest);
            p.Bite(oldest);
            for (int i = 1; i < limit; i++) p.Harvest(FruitKind.Blueberry, place);
            Check(p.Outside.Count(f => f.Place == place) == limit, $"Early overflow in {place}.");
            p.Harvest(FruitKind.Pear, place);
            Check(!p.Return(oldest) && p.Outside.Count(f => f.Place == place) == limit,
                $"Oldest bitten fruit returns first in {place}.");
        }
        Check(p.Outside.Count == 46 && p.Count(FruitKind.Banana) == 7, "Independent limits.");
    }

    public static void AllBusy()
    {
        var p = new Pantry();
        var room = Location.Bedroom;
        var a = Take(p, FruitKind.Apple, room);
        var b = Take(p, FruitKind.Apple, room);
        var c = Take(p, FruitKind.Apple, room);
        p.Protect(a, FruitUse.AtMouth);
        p.Protect(b, FruitUse.InAction);
        Check(p.Harvest(FruitKind.Pear, room) == Guid.Empty && p.Count(FruitKind.Pear) == 1,
            "No free candidate. Store the new harvest directly.");
        var carried = Take(p, FruitKind.Pear, Location.Pots);
        p.Protect(carried, FruitUse.Carried);
        p.Move(carried, room);
        Check(p.Outside.Count == 4 && p.Count(FruitKind.Pear) == 0, "Never take fruit from a hand.");
        Check(p.Settle(c, room) == c && p.Count(FruitKind.Apple) == 1 && p.Outside.Count == 3,
            "Recheck the limit when one fruit becomes free.");
        Check(p.Settle(carried, room) == null, "Room is back within its limit.");
    }

    public static void WholeOnlyOnReturn()
    {
        var p = new Pantry();
        var id = p.Harvest(FruitKind.Mandarin, Location.Pots);
        p.Peel(id);
        Check(p.Bite(id) == 2, "One bite.");
        p.Settle(id, Location.Meadow);
        Check(p.Outside.Single() is { Peeled: true, Remaining: 2 }, "Travel preserves the fruit.");
        Check(p.Return(id) && !p.Return(id), "One deposit.");
        var whole = Take(p, FruitKind.Mandarin, Location.Kitchen);
        Check(whole != id && p.Outside.Single() is { Peeled: false, Remaining: 3 }, "Whole again.");
        p.Peel(whole);
        for (int left = 2; left >= 0; left--) Check(p.Bite(whole) == left, "Wrong remainder.");
        var berry = p.Harvest(FruitKind.Blueberry, Location.Pots);
        Check(p.Bite(berry) == 0 && !p.Return(berry) && !p.Return(whole) && p.Outside.Count == 0,
            "Eaten fruit cannot be put back.");
        Check(!p.Reserve(FruitKind.Mandarin) && !p.Reserve(FruitKind.Blueberry), "No automatic refill.");
    }

    public static void ExactSnapshot()
    {
        var p = new Pantry();
        var amount = BigInteger.Pow(10, 100) + 37;
        p.Store(FruitKind.Pear, amount);
        var banana = p.Harvest(FruitKind.Banana, Location.Pots);
        p.Peel(banana);
        p.Bite(banana);
        var older = p.Harvest(FruitKind.Peach, Location.Studio);
        p.Settle(banana, Location.Studio, new(1, -2));
        p.Settle(older, Location.Studio);
        var held = Take(p, FruitKind.Pear, Location.Studio);
        p.Reserve(FruitKind.Apple);
        var state = p.Capture();
        p.Return(held);
        p.Bite(banana);
        var json = JsonSerializer.Serialize(state);
        Check(json.Contains($"\"{amount - 1}\""), "Persist an exact decimal string.");
        var copy = Pantry.Restore(JsonSerializer.Deserialize<PantrySnapshot>(json)!);
        Check(copy.Count(FruitKind.Pear) == amount - 1 && copy.Reserved == FruitKind.Apple,
            "Independent snapshot with a pending reservation.");
        Check(copy.Outside[1] is { Peeled: true, Remaining: 3, Position: { X: 1, Z: -2 } } &&
            copy.Outside[2].Use == FruitUse.Selected, "Restore pose, bites, skin and protection.");
        copy.Harvest(FruitKind.Pear, Location.Studio);
        Check(!copy.Return(older) && copy.Outside[0].Id == banana, "Order by local arrival, not pickup.");
        Check(copy.Return(held) && copy.Count(FruitKind.Pear) == amount, "Exact arithmetic after loading.");
    }

    public static void RejectInvalid()
    {
        var p = new Pantry();
        var id = p.Harvest(FruitKind.Pear, Location.Orchard);
        var state = p.Capture();
        var fruit = state.Outside.Single();
        void Reject(PantrySnapshot bad)
        {
            try { Pantry.Restore(bad); }
            catch (ArgumentException) { return; }
            throw new InvalidOperationException("Accepted invalid stock or loose fruit.");
        }

        Reject(state with { Counts = state.Counts.SetItem(0, "-1") });
        Reject(state with { Counts = state.Counts.SetItem(0, "1.5") });
        Reject(state with { Counts = state.Counts.RemoveAt(0) });
        Reject(state with { Reserved = FruitKind.Pear });
        Reject(state with { Outside = [fruit, fruit] });
        Reject(state with { Outside = [fruit with { Remaining = 0 }] });
        Reject(state with { Outside = [fruit with { Peeled = true }] });
        Reject(state with { Outside = [fruit with { Use = (FruitUse)100 }] });
        Reject(state with { Outside = [fruit with { Position = new(float.NaN, 0) }] });
        Reject(state with { Outside = [fruit with { Id = Guid.Empty }] });
        var extras = Enumerable.Range(0, 15).Select(_ => fruit with { Id = Guid.NewGuid() });
        Reject(state with { Outside = [.. extras] });
        Check(p.Return(id), "Failed loads do not affect a running session.");
    }

    public static void MoveAndRelease()
    {
        var p = new Pantry();
        var first = p.Harvest(FruitKind.Peach, Location.Bedroom);
        var oldestFree = p.Harvest(FruitKind.Lemon, Location.Bedroom);
        p.Harvest(FruitKind.Banana, Location.Bedroom);
        p.Protect(first, FruitUse.InAction);
        var held = Take(p, FruitKind.Apple, Location.Kitchen);
        Check(p.Move(held, Location.Bedroom) == oldestFree, "Report the displaced fruit to the view.");
        Check(p.Outside.Single(f => f.Id == held).Use == FruitUse.Carried, "Keep the hand protected.");
        Check(p.Settle(held, Location.Bedroom) == null, "Do not displace a second fruit.");
        p.Settle(first, Location.Bedroom);
        p.Harvest(FruitKind.Pear, Location.Bedroom);
        Check(!p.Return(first), "Protection does not reset local arrival order.");
    }

    public static void CancelInPlace()
    {
        var p = new Pantry();
        var point = new MeadowPoint(2, -1);
        var id = p.Harvest(FruitKind.Pear, Location.Orchard, point);
        p.Protect(id, FruitUse.Selected);
        p.Settle(id, Location.Orchard);
        var copy = Pantry.Restore(p.Capture());
        Check(copy.Outside.Single().Position == point, "Keep the last point when deselecting in place.");
        copy.Move(id, Location.Orchard);
        copy.Settle(id, Location.Orchard, new(-2, 1));
        Check(copy.Outside.Single().Position == new MeadowPoint(-2, 1), "Explicit placement wins.");
        copy.Move(id, Location.Kitchen);
        Check(copy.Outside.Single().Position == null, "Do not reuse coordinates from another location.");
    }
}
