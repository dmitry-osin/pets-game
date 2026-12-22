using System.Text.Json;
using System.Text.Json.Nodes;
using Pets.Rules;

namespace Pets.Checks;

internal static class OrchardTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void Slots()
    {
        foreach (var tree in new[] { TreeKind.Apple, TreeKind.Pear })
        {
            var stock = new Pantry();
            var orchard = new Orchard(stock, new(), OrchardState.Initial);
            int count = tree == TreeKind.Apple ? 8 : 6;
            int unit = tree == TreeKind.Apple ? 10 : 15;
            for (int i=0; i<count; i++)
            {
                Check(orchard.Stage(tree,i)==TreeStage.Ripe, "Initial harvest");
                var id = orchard.Pick(tree,i);
                Check(id!=Guid.Empty && stock.Outside[i].Id==id && stock.Outside[i].Place==Location.Orchard &&
                    stock.Outside[i].Kind==(tree==TreeKind.Apple ? FruitKind.Apple : FruitKind.Pear), "One loose fruit");
                Check(orchard.Pick(tree,i)==Guid.Empty && stock.Outside.Count==i+1, "No double pick");
            }
            Check(orchard.Pick(tree,count)==Guid.Empty && orchard.Pick(tree,-1)==Guid.Empty, "No phantom slot");
            foreach (var step in new[] {unit, unit, unit*2, unit*2})
            {
                var stage = orchard.Stage(tree,0);
                orchard.Advance(step-.001);
                Check(orchard.Stage(tree,0)==stage,"Early change");
                orchard.Advance(.001);
                Check(orchard.Stage(tree,0)==stage+1,"Boundary "+stage);
            }
            Check(orchard.Stage(tree,count-1)==TreeStage.Ripe, "Last fruit ripe");
        }
    }

    public static void Water()
    {
        var can = new CanHome();
        var orchard = new Orchard(new(),can,OrchardState.Initial);
        Check(orchard.Water(TreeKind.Apple)==WaterResult.None, "No can");
        can.Visit(GardenSite.Orchard,true);
        orchard.Pick(TreeKind.Pear,0);
        for (int i=3;i>=0;i--)
        {
            orchard.Pick(TreeKind.Apple,i);
            orchard.Advance(i==0 ? 5 : 15);
        }
        Check(orchard.Water(TreeKind.Apple)==WaterResult.Growth && can.State.Portions==3, "One portion");
        Check(orchard.Capture().Apples.Take(4).SequenceEqual(new double[]{25,10,0,0}), "Independent acceleration");
        Check(orchard.Remaining(TreeKind.Pear,0)==40 && orchard.Remaining(TreeKind.Apple,7)==0, "Other slots");
        orchard.Pick(TreeKind.Apple,3);
        Check(orchard.Remaining(TreeKind.Apple,3)==60,"No carryover");
        orchard.Water(TreeKind.Apple);
        Check(orchard.Remaining(TreeKind.Apple,3)==30 && can.State.Portions==2,"Successive watering");
        orchard.Water(TreeKind.Apple);
        Check(orchard.Water(TreeKind.Apple)==WaterResult.Refresh && can.State.Portions==0,"Refresh full tree");
        Check(orchard.Water(TreeKind.Pear)==WaterResult.None && orchard.Remaining(TreeKind.Pear,0)==40,"Empty can");
    }

    public static void Resume()
    {
        var orchard = new Orchard(new(),new(),OrchardState.Initial);
        orchard.Pick(TreeKind.Pear,5);
        var clock = new WorldClock(0);
        orchard.Advance(clock.Advance(100,WorldMode.Map));
        orchard.Advance(clock.Advance(27.5,WorldMode.Easel));
        orchard.Advance(double.NaN);
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Orchard=orchard.Capture() };
        var saved = WorldCodec.Decode(WorldCodec.Encode(state)).State;
        Check(saved==state,"Round trip");
        var restored = new Orchard(new(),new(),saved!.Orchard);
        Check(restored.Remaining(TreeKind.Pear,5)==62.5 && restored.Stage(TreeKind.Pear,5)==TreeStage.Flower,"Resume outside garden");
        for (int i=0;i<3750;i++) restored.Advance(1d/60);
        Check(restored.Stage(TreeKind.Pear,5)==TreeStage.Ripe,"Frame boundary");
    }

    public static void Migration()
    {
        var state = WorldSnapshot.New(Guid.NewGuid());
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        ReadResult Decode() => WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc));
        var tree = doc["Orchard"]!;
        tree["Apples"]![0]=60.001;
        Check(Decode().Status==ReadStatus.Invalid,"Overdue");
        tree["Apples"]![0]=0;
        tree["Pears"]![0]=-1;
        Check(Decode().Status==ReadStatus.Invalid,"Negative");
        tree["Pears"]!.AsArray().RemoveAt(0);
        Check(Decode().Status==ReadStatus.Invalid,"Missing pear");
        doc.Remove("Orchard");
        Check(Decode().Status==ReadStatus.Invalid,"Missing orchard");
        doc.Remove("Fatigue");
        doc.Remove("Bed");
        doc.Remove("Prompts");
        doc["Version"]=9;
        Check(Decode().State==state,"Upgrade v9");
    }
}
