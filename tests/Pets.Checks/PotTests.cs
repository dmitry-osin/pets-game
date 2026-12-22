using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Pets.Rules;
using static Pets.Rules.GrowthStage;

namespace Pets.Checks;

internal static class PotTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    private static Watering Start(out Pantry stock, out CanHome can)
    {
        stock = new();
        can = new();
        can.Visit(GardenSite.Pots, true);
        return new(stock, can, GardenState.Initial);
    }

    public static void Staggered()
    {
        var garden = Start(out var stock, out var can);
        var pot = garden[0];
        Check(pot.Pick(0) != Guid.Empty && pot.Pick(0) == Guid.Empty, "Single pick");
        Check(garden.Apply(0, 1) == WaterResult.Growth, "Regrow");
        garden.Advance(3);
        pot.Pick(1);
        garden.Apply(0, 2);
        Check(pot.State.Slots.SequenceEqual([Ripe, Flower, Ripe]), "Separate flowers");
        var saved = WorldSnapshot.New(Guid.NewGuid()) with { Garden = garden.Capture() };
        var copy = WorldCodec.Decode(WorldCodec.Encode(saved)).State;
        Check(copy == saved, "Preserve mixed harvest");
        var resumed = new Watering(stock,can,copy!.Garden);
        resumed.Advance(500);
        Check(resumed[0].State == pot.State, "Elapsed time is not water");
        resumed.Apply(0,3);
        Check(resumed[0].State.Slots.All(s => s == Ripe), "Third strawberry");
    }

    public static void Swap()
    {
        var garden = Start(out var stock, out _);
        var picked = garden[0].Pick(0);
        garden.Apply(0,1);
        var harvest = garden[0].Plant(FruitKind.Peach);
        Check(harvest == new Harvest(FruitKind.Strawberry,2) && stock.Count(FruitKind.Strawberry)==2,
            "Only ripe fruit goes in basket");
        Check(stock.Outside.Single().Id == picked && garden[0].Pick(0)==Guid.Empty, "Keep loose fruit");
        Check(garden[0].Plant(FruitKind.Kiwi).Count==0 && stock.Count(FruitKind.Strawberry)==2, "No duplicate");
    }

    public static void Hold()
    {
        var garden = Start(out _, out var can);
        Check(garden.Apply(1,1)==WaterResult.None && can.State.Portions==4, "No empty pots");
        for (int i=1;i<4;i++) garden[i].Plant(FruitKind.Blueberry);
        Check(garden.Apply(0,2)==WaterResult.Refresh, "Refresh full plant");
        Check(garden.Apply(0,3)==WaterResult.None, "Busy");
        for(int i=1;i<3;i++) Check(garden.Apply(i,3+i)==WaterResult.Growth, "Neighbors");
        garden.Advance(3);
        Check(garden.Apply(2,5)==WaterResult.None && can.State.Portions==1, "Holding never repeats");
        Check(garden.Apply(3,6)==WaterResult.Growth && can.State is { Portions:0, Invite:true }, "Empty can");
        garden.Advance(3);
        Check(garden.Apply(1,7)==WaterResult.None, "No water");
    }

    public static void Catalog()
    {
        foreach (FruitKind kind in Enum.GetValues<FruitKind>().Take(12))
        {
            var garden = Start(out _, out var can);
            var pot = garden[1];
            pot.Plant(kind);
            int steps = (int)kind < 6 ? 2 : 3;
            for (int i=1;i<=steps;i++)
            {
                Check(pot.Pick(0)==Guid.Empty && garden.Apply(1,i)==WaterResult.Growth, "First crop");
                garden.Advance(3);
            }
            Check(pot.State.Slots.Length==FruitCatalog.Get(kind).Harvest && pot.State.Slots.All(s=>s==Ripe), "Yield");
            pot.Pick(0);
            can.Visit(GardenSite.Spring,true);
            can.Dock(true);
            can.Fill(4);
            can.Visit(GardenSite.Pots,true);
            garden.Apply(1,4);
            garden.Advance(3);
            Check(pot.State.Slots[0]==Flower,"Flower");
            garden.Apply(1,5);
            Check(pot.State.Slots[0]==Ripe,"Regrowth");
        }
    }

    public static void Migration()
    {
        var state = WorldSnapshot.New(Guid.NewGuid());
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        ReadResult Decode() => WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc));
        doc["Garden"]!["First"]!["Kind"] = (int)FruitKind.Apple;
        Check(Decode().Status == ReadStatus.Invalid, "Tree in a pot");
        doc.Remove("Garden");
        Check(Decode().Status == ReadStatus.Invalid, "Missing garden");
        doc.Remove("Orchard");
        doc.Remove("Fatigue");
        doc.Remove("Bed");
        doc.Remove("Prompts");
        doc["Version"] = 8;
        Check(Decode().State == state, "Upgrade v8");
    }
}
