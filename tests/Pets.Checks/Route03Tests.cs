using Pets.Rules;
using static Pets.Checks.GenerationTests;
using static Pets.Rules.Location;

namespace Pets.Checks;

internal static class Route03Tests
{
    private const Location Garden = (Location)6;
    private static WorldSnapshot Old => WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore };

    public static void Ring()
    {
        Check(Enum.GetName(Garden) == "Grove", "Missing seventh address");
        RoutePoint[] stops = [new(Meadow), new(Garden), new(Bedroom), new(Kitchen), new(Studio),
            new(Pots), new(Pots, true), new(Location.Orchard)];
        foreach (int side in new[] { -1, 1 })
        {
            var route = new WorldRoute();
            for (int i = 1; i <= 16; i++)
            {
                var wanted = stops[(16 + side * i) % 8];
                if (side < 0 && wanted.Spring) wanted = new(Location.Orchard, true);
                var from = route.State.Origin;
                var next = WorldRoute.Page(from, side);
                Check(next == wanted && route.Confirm(next, TravelSource.Manual), $"Page {i} towards {side}");
                if (!from.Spring && !next.Spring)
                    Check(WorldRoute.Step(next.Place, -side) == from.Place, "Reverse address");
                Check(route.Arrive(out bool first) && first == (i < 8), "Duplicate visit");
                Check(route.State.Visited(new(Garden)) == ((route.State.Visits & 128) != 0), "Grove bit");
                Check(route.State.Visited(new(Pots,true)) == ((route.State.Visits & 64) != 0), "Spring bit");
            }
            Check(route.State.Visits == 255, "Incomplete lap");
        }
    }

    public static void Compatibility()
    {
        var old = Old;
        var transit = old.Route with { Target = new(Bedroom), InTransit = true };
        var migrated = LifeState.Import(old with { Route = transit }, new string('A',64));
        var route = new WorldRoute(migrated.Route);
        Check(route.Arrive(out _) && route.State.Origin.Place == Bedroom &&
            !route.State.Visited(new(Garden)), "Old trip redirected");
        var toGarden = transit with { Target = new(Garden) };
        Check(!(old with { Route = toGarden }).IsValid(), "Garden target in v22");
        Check(!(old with { Route = old.Route with { Visits = 160 } }).IsValid(), "Garden visit in v22");
        Check((migrated with { Route = toGarden }).IsValid(), "New trip rejected");
        Check(!(migrated with { Route = toGarden with { Visits = 288 } }).IsValid(), "Unknown visit");
    }

    public static void Picnic()
    {
        Check(Pantry.Limit(Garden) == 6, "Six picnic places");
        var p = new Pantry();
        var first = p.Harvest(FruitKind.Apple, Garden, new(0,0));
        p.Protect(first, FruitUse.Carried);
        var second = p.Harvest(FruitKind.Blueberry, Garden, new(1,0));
        for (int i=0; i<5; i++) p.Harvest(FruitKind.Pear, Garden, new(-1,0));
        Check(p.Outside.Count == 6 && !p.Return(second) && p.Outside.Any(x => x.Id == first), "Held fruit evicted");
        p.Settle(first, Garden, new(0,0));
        var old = Old;
        var basket = p.CaptureAtRest();
        Check(!(old with { Basket = basket }).IsValid(), "Garden fruit in v22");
        var world = LifeState.Import(old, new string('A',64)) with { Basket = basket };
        Check(world.IsValid(), "Picnic inventory rejected");
        foreach (var item in new[] { ItemKind.Fruit, ItemKind.Berry, ItemKind.Cup })
            Check(TransferPolicy.Resolve(item, Garden, 1) == TransferResult.Carry, "Cannot bring " + item);
        Check(TransferPolicy.Resolve(ItemKind.Cup, Garden, 0) == TransferResult.ReturnHome &&
            TransferPolicy.Resolve(ItemKind.WateringCan, Garden, 4) == TransferResult.ReturnHome &&
            TransferPolicy.Resolve(ItemKind.Ball, Garden, 1) == TransferResult.Stay, "Local items");
    }
}
