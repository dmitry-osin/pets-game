using Pets.Rules;
using Pets.Storage;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class NightTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    private static WorldSnapshot Evening()
    {
        var route = new WorldRoute();
        route.Confirm(new(Location.Bedroom), TravelSource.Map);
        route.Arrive(out _);
        var stock = new Pantry();
        stock.Bite(stock.Harvest(FruitKind.Pear, Location.Orchard, new(1,1)));
        stock.Harvest(FruitKind.Apple, Location.Bedroom, new(2,1));
        var bed = new Bedtime();
        bed.Enter();
        bed.Evening();
        bed.Cover(true,true);
        return WorldSnapshot.New(Guid.NewGuid()) with
        {
            Route = route.State, Mode = MeadowMode.Explore, DaysLived = 5, ActiveSeconds = 700,
            Ate = true, Drank = true, Fatigue = 550, Bed = bed.State, Basket = stock.Capture(),
            Garden = GardenState.Initial with
            {
                First = new(FruitKind.Strawberry,[GrowthStage.Picked,GrowthStage.Flower,GrowthStage.Ripe])
            },
            Orchard = new([1,2,3,4,0,0,0,0],[1,2,3,4,5,6])
        };
    }

    public static void DawnOnce()
    {
        var initial = Evening();
        foreach (int interrupt in new[] { 1,3,5,7 })
        {
            var clock = new Night();
            var world = initial;
            clock.Resume(world.Bed.Stage);
            for (int i=0; i<interrupt; i++)
                if (clock.Advance(1) != world.Bed.Stage) world = Night.Complete(world);
            var saved = WorldCodec.Decode(WorldCodec.Encode(world)).State!;
            clock.Resume(saved.Bed.Stage);
            Check(clock.Seconds == interrupt - 1, "Only unfinished segment restarts");
            world = saved;
            while (clock.Stage != NightStage.Awake)
            {
                var stage = clock.Advance(2);
                world = Night.Complete(world);
                Check(world.Bed.Stage == stage && world.IsValid(), "Stage and result in one snapshot");
            }
            Check(world.DaysLived==6 && world.ActiveSeconds==0 && !world.Drank && !world.Ate &&
                  world.Fatigue==0 && world.Prompts==default && world.Bed==default, "One morning");
            Check(world.Orchard==OrchardState.Initial && world.Garden==initial.Garden && world.Pet==initial.Pet,
                "Eight apples, six pears, same pots and pet");
            Check(world.Basket.Outside.IsEmpty && world.Basket.Counts[12]=="4" && world.Basket.Counts[13]=="1" &&
                  Night.Complete(world)==world, "Return each fruit once");
        }
    }

    public static void Pause()
    {
        var clock = new Night();
        clock.Resume(NightStage.Settling);
        clock.Advance(5.5);
        Check(clock.Advance(0)==NightStage.Dawn && clock.Seconds==5.5, "Pause preserves fraction");
        Check(clock.Advance(.5)==NightStage.Waking, "Wake at six seconds");
        Check(clock.Advance(2)==NightStage.Awake, "Control after eight seconds");
        foreach (int fps in new[] {30,60,120})
        {
            clock.Resume(NightStage.Settling);
            for (int i=1; i<=8*fps; i++)
                Check(clock.Advance(1d/fps)==(NightStage)((1+i/(2*fps))%5), "Frame boundary");
        }
    }

    public static void FailedDawn()
    {
        var root = Directory.CreateTempSubdirectory("PetsChecks-night-");
        try
        {
            var dawn = Night.Complete(Night.Complete(Evening())) with { Revision = 1 };
            var waking = Night.Complete(dawn) with { Revision = 2 };
            using (var store = WorldStore.Open(root.FullName).Store!)
            {
                Check(store.Commit(dawn)==WriteResult.Success, "Dawn checkpoint");
                bool failed = false;
                var queue = new WriteQueue(snapshot => store.Commit(snapshot,(stage,_) =>
                {
                    if (stage != WriteStage.BeforePublish || failed) return;
                    failed = true;
                    throw new IOException("Simulated interruption before sunrise");
                }));
                Check(queue.Enqueue(waking).GetAwaiter().GetResult()==WriteResult.Failed && failed, "Write failed");
                var primary = Path.Combine(root.FullName,WorldStore.FileName);
                Check(WorldCodec.Decode(File.ReadAllBytes(primary)).State==dawn,"Old day still intact");
                Check(queue.Retry().GetAwaiter().GetResult()==WriteResult.Success,"Retry immutable result");
            }
            var restored = WorldStore.Open(root.FullName);
            using (restored.Store)
                Check(restored.State==waking && Night.Complete(waking).DaysLived==6,"One published morning");
        }
        finally { root.Delete(recursive:true); }
    }

    public static void Migration()
    {
        var world = Evening();
        var doc = JsonNode.Parse(WorldCodec.Encode(world))!.AsObject();
        doc["Version"] = 14;
        doc["Bed"]!.AsObject().Remove("Stage");
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State==world,"Old confirmed cover");
        doc["Choice"] = (int)MeadowChoice.Loose1;
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State==world,"Release old bedside selection");
        doc["Choice"] = (int)MeadowChoice.Loose2;
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State==null,"No phantom selection");
        Check(!(world with { Bed=world.Bed with { Stage=NightStage.Waking } }).IsValid(),"No stale morning");
        Check(!(world with { Bed=world.Bed with { Stage=NightStage.Moon } }).IsValid(),"No missed harvest");
    }
}
