using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class BedTrayTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    private static WorldSnapshot Empty()
    {
        var world = WorldSnapshot.New(Guid.NewGuid());
        return world with
        {
            Basket = world.Basket with { Counts = world.Basket.Counts.SetItem((int)FruitKind.Apple, "0") },
            Orchard = new([1,1,1,1,1,1,1,1], [1,1,1,1,1,1]),
            Garden = GardenState.Initial with { First = GardenState.Initial.Second }
        };
    }

    public static void TrayOrder()
    {
        var tray = new BedTray();
        var world = Empty();
        Check(tray.Open(world).Source == TraySource.Magic, "Only when truly empty");
        world = world with { Garden = GardenState.Initial };
        Check(tray.Open(world).Source == TraySource.Pot, "First ripe strawberry");
        world = world with { Orchard = OrchardState.Initial };
        Check(tray.Open(world).Source == TraySource.Tree && !world.Route.Visited(new(Location.Orchard)),
            "Unvisited trees are real");
        var stock = Pantry.Restore(world.Basket);
        var id = stock.Harvest(FruitKind.Pear, Location.Studio, new(1,1));
        stock.Bite(id);
        var snapshot = stock.Capture();
        var loose = tray.Open(world with { Basket = snapshot });
        Check(loose.Id == id && loose.Remaining == 3 && stock.Capture() == snapshot, "Preview keeps loose remainder");
        stock.Store(FruitKind.Lemon,1);
        Check(tray.Open(world with { Basket = stock.Capture() }).Source == TraySource.Basket, "Basket wins");
        Check(stock.Count(FruitKind.Lemon)==1 && stock.Outside.Count==1, "No withdrawal on show");
    }

    public static void Care()
    {
        var world = Empty() with { Cup = new(0,null) };
        var day = new CareDay(3);
        var tray = new BedTray();
        var original = world.Cup;
        tray.Open(world);
        Check(!day.Ate && !day.Drank && tray.Water.Remaining == Cup.Portions, "Open is not contact");
        for (int i=0; i<8; i++)
        {
            tray.Water.Sip();
            day.Record(new(3,2*i+1,ServingKind.Sip));
            tray.Refill();
            tray.BiteApple();
            day.Record(new(3,2*i+2,ServingKind.Bite));
        }
        tray.Close();
        Check(day.ReadyForBed && world.Cup == original && tray.State == default, "Care survives exit");
        Check(world.Basket == Empty().Basket, "Magic cannot enter pantry");
    }

    public static void Saved()
    {
        var world = WorldSnapshot.New(Guid.NewGuid());
        var route = new WorldRoute();
        route.Confirm(new(Location.Bedroom), TravelSource.Map);
        route.Arrive(out _);
        var tray = new BedTray();
        tray.Open(world);
        tray.Water.Sip();
        world = world with { Mode = MeadowMode.Explore, Route = route.State, Bed = new(InBed:true, Tray:tray.State) };
        var encoded = WorldCodec.Encode(world);
        Check(WorldCodec.Decode(encoded).State == world && world.Bed.Tray.Water == 3, "Bedside water");
        Check(!(world with { Bed = world.Bed with { InBed = false } }).IsValid(), "No table on the floor");
        var doc = JsonNode.Parse(encoded)!.AsObject();
        doc["Version"] = 13;
        doc["Bed"]!.AsObject().Remove("Stage");
        doc["Bed"]!.AsObject().Remove("Tray");
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State?.Bed == new BedState(InBed:true),
            "Old bedroom stays occupied");
    }
}
