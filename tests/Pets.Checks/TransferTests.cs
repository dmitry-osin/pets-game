using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class TransferTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void AllowedMatrix()
    {
        foreach (var target in Enum.GetValues<Location>())
        {
            foreach (var kind in new[] { ItemKind.Fruit, ItemKind.Berry, ItemKind.Cup })
                foreach (int remaining in new[] { 1, 4 })
                    Check(TransferPolicy.Resolve(kind, target, remaining) == TransferResult.Carry, "Available everywhere.");
            bool garden = target is Location.Pots or Location.Orchard;
            Check((TransferPolicy.Resolve(ItemKind.WateringCan, target, 2) == TransferResult.Carry) == garden, "Garden only.");
            foreach (var kind in new[] { ItemKind.Ball, ItemKind.Brush, ItemKind.Seeds, ItemKind.Blanket, ItemKind.Bedside })
                Check(TransferPolicy.Resolve(kind, target, 1) == TransferResult.Stay, "Keep local props at home.");
            foreach (var kind in new[] { ItemKind.Cup, ItemKind.WateringCan })
                Check(TransferPolicy.Resolve(kind, target, 0) == TransferResult.ReturnHome, "Never carry an empty vessel.");
        }
        Check(TransferPolicy.Resolve(ItemKind.WateringCan, new RoutePoint(Location.Pots, true), 1)
            == TransferResult.Carry, "Reach the spring.");
        Check(TransferPolicy.Resolve(ItemKind.WateringCan, Location.Bedroom, 2)
            == TransferResult.ReturnHome, "Return the can without consuming water.");
    }

    public static void OneArrival()
    {
        var stock = new Pantry();
        var trip = new TransferOrder(Location.Meadow, MeadowChoice.Seat2);
        trip.Confirm(7, Location.Studio);
        trip.Confirm(8, Location.Bedroom);
        Check(trip.Commit(7, stock) == null && stock.Count(FruitKind.Apple) == 3, "Stale landing consumed fruit.");
        var apple = trip.Commit(8, stock);
        Check(apple is { Place: Location.Bedroom, Remaining: 4 } && trip.Commit(8, stock) == null,
            "Only the last ticket can deliver once.");
        Check(stock.Count(FruitKind.Apple) == 2 && stock.Outside.Count == 1, "One object.");
    }

    public static void LocalAge()
    {
        var stock = new Pantry();
        var first = stock.Harvest(FruitKind.Apple, Location.Meadow);
        stock.Bite(first);
        var oldest = stock.Harvest(FruitKind.Apple, Location.Studio);
        for (int i = 0; i < 2; i++) stock.Harvest(FruitKind.Apple, Location.Studio);
        var order = new TransferOrder(Location.Meadow, MeadowChoice.Loose1);
        order.Confirm(1, Location.Studio);
        var apple = order.Commit(1, stock);
        Check(apple?.Id == first && apple.Value.Remaining == 3 && stock.Outside[^1].Id == first,
            "Preserve identity and bites, restart local arrival order.");
        Check(stock.Count(FruitKind.Apple) == 4 && stock.Outside.All(x => x.Id != oldest), "Return oldest free fruit.");
    }

    public static void LegacyMug()
    {
        var route = new WorldRoute();
        route.Confirm(new(Location.Bedroom), TravelSource.Map);
        var start = WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore };
        var doc = JsonNode.Parse(WorldCodec.Encode(start))!.AsObject();
        doc.Remove("Transfer");
        doc.AsObject().Remove("Can");
        doc.AsObject().Remove("Garden");
        doc.AsObject().Remove("Orchard");
        doc.AsObject().Remove("Fatigue");
        doc.AsObject().Remove("Bed");
        doc.AsObject().Remove("Prompts");
        doc["Version"] = 5;
        doc["Basket"] = JsonSerializer.SerializeToNode(new BasketSnapshot(new(4,0), new(4,0), new(4,0), null, null, null));
        doc["Cup"] = JsonSerializer.SerializeToNode(new { Portions = 2, Position = new MeadowPoint(1,1), RefillElapsed = 0 });
        foreach (bool moving in new[] { true, false })
        {
            if (!moving) route.Arrive(out _);
            doc["Route"] = JsonSerializer.SerializeToNode(route.State);
            var upgraded = WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State;
            Check(upgraded is { Cup.Portions: 2, Cup.Position: null } && upgraded.Route.InTransit == moving,
                "Pre-kitchen meadow coordinates cannot follow the pet to the bedroom.");
        }
    }

    public static void SavedSelection()
    {
        var route = new WorldRoute();
        route.Confirm(new(Location.Studio), TravelSource.Map);
        var state = WorldSnapshot.New(Guid.NewGuid()) with
        {
            Route = route.State, Mode = MeadowMode.Explore, Transfer = MeadowChoice.Seat2
        };
        Check(WorldCodec.Decode(WorldCodec.Encode(state)).State == state, "Keep unconsumed trip selection.");
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!;
        doc["Version"] = 6;
        doc.AsObject().Remove("Transfer");
        doc.AsObject().Remove("Can");
        doc.AsObject().Remove("Garden");
        doc.AsObject().Remove("Orchard");
        doc.AsObject().Remove("Fatigue");
        doc.AsObject().Remove("Bed");
        doc.AsObject().Remove("Prompts");
        doc["Route"]!["Target"]!["Place"] = (int)Location.Kitchen;
        doc["Cup"]!["ToKitchen"] = true;
        var legacy = WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State;
        Check(legacy is { Transfer: MeadowChoice.Cup, Route.InTransit: true }, "Resume the original kitchen trip.");
        route.Arrive(out _);
        state = state with { Route = route.State, Transfer = MeadowChoice.None, Choice = MeadowChoice.Cup, Cup = new(3, new(1, 1)) };
        Check(WorldCodec.Decode(WorldCodec.Encode(state)).State == state, "Restore a cup away from home.");
        Check(!(state with { Cup = new(0, null) }).IsValid(), "Reject an empty cup outside the kitchen.");
    }
}
