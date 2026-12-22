using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class KitchenTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void FirstVisit()
    {
        Check(FirstKitchen.Arrive(true, false) == new KitchenMove(true, false), "Keep a held cup.");
        Check(FirstKitchen.Arrive(false, false) == new KitchenMove(true, true), "Move both free props.");
        Check(FirstKitchen.Arrive(false, true) == default, "Do not repeat the welcome.");
    }

    public static void EmptyBeforeHome()
    {
        var cup = new Cup();
        for (int i = 0; i < 4; i++) cup.Sip();
        cup.Tick(10);
        Check(cup.Level == 0 && !cup.Available, "No automatic water before the first visit.");
    }

    public static void TapIdle()
    {
        var tap = new KitchenTap();
        tap.Open();
        tap.Advance(9.99);
        Check(tap.Running, "The child can play without a vessel.");
        tap.Advance(0.01);
        Check(!tap.Running, "Ten idle seconds close the tap.");
        tap.Open();
        tap.Advance(9);
        tap.Splash();
        tap.Advance(8);
        Check(tap.Running, "Playing with the water renews the timeout.");
        tap.Stop(StopKind.Leave);
        Check(!tap.Running, "Do not leave the tap running.");
    }

    public static void DockDuringPlay()
    {
        var tap = new KitchenTap();
        tap.Open();
        tap.Advance(8);
        tap.Dock(1);
        Check(tap.Advance(1.2) == 2 && tap.Running, "Only time under the tap counts.");
        Check(tap.Stop(StopKind.Manual) == 3 && tap.Stop(StopKind.Close) == 3, "Commit top-up once.");
        tap.Dock(3);
        Check(!tap.Running, "Docking does not turn the tap on.");
        tap.Open();
        Check(tap.Advance(0.75) == 4 && !tap.Running, "Automatic stop at the rim.");
    }

    internal static void Legacy(JsonNode doc)
    {
        doc.AsObject().Remove("Transfer");
        doc.AsObject().Remove("Can");
        doc.AsObject().Remove("Garden");
        doc.AsObject().Remove("Orchard");
        doc.AsObject().Remove("Fatigue");
        doc.AsObject().Remove("Bed");
        doc.AsObject().Remove("Prompts");
        var full = new AppleSeat(4, 0);
        doc["Basket"] = JsonSerializer.SerializeToNode(new BasketSnapshot(full, full, full, null, null, null));
        doc["Cup"] = JsonSerializer.SerializeToNode(new { Portions = 4, Position = (MeadowPoint?)null, RefillElapsed = 0 });
    }

    public static void LegacySupplies()
    {
        var start = WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore, Revision = 7 };
        var doc = JsonNode.Parse(WorldCodec.Encode(start))!;
        Legacy(doc);
        doc["Version"] = 5;
        doc["Basket"] = JsonSerializer.SerializeToNode(new BasketSnapshot(new(4,0), new(0,1.3), new(2,0),
            new GrassApple(3, new(1,1)), null, null));
        doc["Cup"]!["Portions"] = 0;
        doc["Cup"]!["RefillElapsed"] = 1.75;
        var loaded = WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State!;
        Check(loaded.Version == WorldSnapshot.CurrentVersion && loaded.Revision == 7 && loaded.Cup.Portions == 0, "Cancel automatic timers.");
        var pantry = Pantry.Restore(loaded.Basket);
        Check(pantry.Count(FruitKind.Apple) == 1 && pantry.Outside.Select(f => f.Remaining).SequenceEqual([3,2]),
            "Keep both bitten apples without healing or refilling empty seats.");
        Check(WorldCodec.Decode(WorldCodec.Encode(loaded)).State == loaded, "Stable upgraded world.");
        doc["Cup"] = JsonSerializer.SerializeToNode(new { Portions = 2, Position = new MeadowPoint(1,1), RefillElapsed = 0 });
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State!.Cup.Portions == 2, "Keep remaining water.");
        doc["Route"]!["Visits"] = 34;
        foreach (var choice in new[] { MeadowChoice.Seat1, MeadowChoice.Cup })
        {
            doc["Choice"] = (int)choice;
            var relocated = WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State!;
            Check(relocated.Choice == MeadowChoice.None && relocated.Cup.Position == null,
                "Do not select supplies that have already moved to another room.");
            Check(!(relocated with { Choice = choice }).IsValid(), "Reject selection from another room.");
        }
    }
}
