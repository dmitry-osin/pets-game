using Pets.Rules;
using Pets.Storage;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class BirthTests
{
    private static WorldSnapshot Create(LeafColor color) => Birth.Create(Guid.NewGuid(), color,
        FruitKind.Strawberry, BallId.Original, FavoriteActivity.Ball, AudioLevels.Defaults);

    public static void Gestures()
    {
        var g = new EggGesture();
        g.Press(true);
        Check(!g.Move(.005f,true) && !g.Move(0,true) && g.Move(.06f,true) && !g.Move(.1f,true),"One stroke");
        g.Cancel();
        Check(!g.Move(.2f,true),"Restart or pause");
        g.Press(false);
        Check(!g.Move(.3f,true),"Pressed outside");
        g.Cancel();
        g.Press(true);
        Check(!g.Move(.4f,false) && !g.Move(.4f,true),"Exited egg");
    }

    public static void Checkpoints()
    {
        using var box = new Sandbox();
        var state = Create(LeafColor.Summer);
        void Publish(WorldSnapshot next)
        {
            state = next with { Revision = state.Revision + 1 };
            using (var store = WorldStore.Open(box.Root).Store!)
                Check(store.Commit(state)==WriteResult.Success, "Publish "+state.Life!.Phase);
            var result = WorldStore.Open(box.Root);
            using var reopened = result.Store;
            Check(result.State == state && !result.Recovered,"Reopen "+state.Life.Phase);
        }
        Publish(state);
        Publish(Birth.EndIntro(state));
        for (int i=1;i<=3;i++)
        {
            Publish(Birth.Stroke(state));
            Check(state.Life!.Egg?.Steps==i && state.Pet==default,"Gesture "+i);
        }
        Check(state.Life!.Phase==LifePhase.Hatching && Birth.Stroke(state)==state,"Fourth gesture");
        var key = StoryStore.BirthKey(state.Life);
        Publish(Birth.Hatch(state,key));
        Check(state.Pet.Day==1 && state.Life!.Egg==null && Birth.Hatch(state,key)==state,"Duplicate birth");
        Publish(Birth.FinishNaming(state,null));
        Check(state.Life!.Name==PetName.None && state.Life.Phase==LifePhase.Living,"Unnamed");
        Publish(Birth.OpenNames(state));
        Publish(Birth.FinishNaming(state,PetName.Spark));
        Publish(Birth.OpenNames(state));
        Publish(Birth.FinishNaming(state,null));
        Check(state.Life.Name==PetName.Spark && StoryStore.ForTest(box.Root)!.Read(state.Life.Story,key)?.Opening==StoryEvent.Birth,
            "Stable book");
        var edited = System.Text.Json.Nodes.JsonNode.Parse(WorldCodec.Encode(state))!;
        edited["Life"]!.AsObject().Remove("Name");
        Check(WorldCodec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(edited),true).Status==ReadStatus.Invalid,
            "Missing name must not reset a named pet");
        using var active = WorldStore.Open(box.Root).Store!;
        Check(active.Commit(state with {Revision=state.Revision+1,Life=state.Life with {Color=LeafColor.Autumn}})
            != WriteResult.Success,"Changed color");
    }

    public static void Favorites()
    {
        var born = Birth.Hatch(Birth.Stroke(Birth.Stroke(Birth.Stroke(Birth.EndIntro(Create(LeafColor.Spring))))),
            new string('B',64));
        var life = Birth.FinishNaming(born,null).Life!;
        var id = Guid.NewGuid();
        Check(life.Discover(id, activity:FavoriteActivity.Ball,toy:BallId.Original,participated:false)==life,"Solo");
        var both = life.Discover(id,activity:FavoriteActivity.Ball,toy:BallId.Original);
        Check(both.Discoveries.Toy==id && both.Discoveries.Activity==id &&
            both.Discover(Guid.NewGuid(),activity:FavoriteActivity.Ball,toy:BallId.Original)==both,"Combined result");
        Check(both.Discover(Guid.NewGuid(),food:FruitKind.Apple)==both,"Not favorite");
        Check(both.Discover(Guid.NewGuid(),food:FruitKind.Strawberry).Preferences.FoodDiscovered,"Favorite");
        var story = life.Story;
        Check(PetNames.OfferBeforeCocoon(PetName.None,false) && !PetNames.OfferBeforeCocoon(PetName.None,true) &&
            !PetNames.OfferBeforeCocoon(PetName.Leaf,false),"Offer before cocoon");
        var named = PetNames.Confirm(story,story,PetName.None,PetName.Dew,true);
        Check(named == PetName.Dew && PetNames.Confirm(story,story,named,PetName.Leaf,true)==named &&
            PetNames.Confirm(story,new(story.ProfileId,2),PetName.None,PetName.Spark,false)==PetName.None,"Late name");
        Check(!PetNames.CanNameButterfly(PetName.Dew) && PetNames.CanNameButterfly(PetName.None),"Late name gate");
        foreach (var food in Enum.GetValues<FruitKind>())
        {
            var pick = life with { Preferences = life.Preferences with { Food=food } };
            Check(pick.Discover(id,food).Discoveries.Food==id,"Discover "+food);
            foreach (var offered in Enum.GetValues<FruitKind>())
                Check(Taste.AtBite(offered,FruitCatalog.Get(offered).Bites,food).Hearts==(food==offered),"Taste "+food);
        }
        foreach (var activity in Enum.GetValues<FavoriteActivity>())
        {
            var pick = life with { Preferences = life.Preferences with { Activity=activity } };
            var first = pick.Discover(id,activity:activity);
            Check(first.Discoveries.Activity==id && !first.Preferences.ToyDiscovered &&
                first.Discover(Guid.NewGuid(),activity:activity)==first,"Distinct "+activity);
        }
        bool rejected = false;
        try
        {
            Birth.Create(Guid.NewGuid(),LeafColor.Spring,FruitKind.Pear,BallId.Stars,FavoriteActivity.Drawing,AudioLevels.Defaults);
        }
        catch (ArgumentException) { rejected=true; }
        Check(rejected,"No gifted balls in first nest");
    }

    public static void FirstMorning()
    {
        var grove = new RoutePoint(Location.Grove);
        var route = new RouteSnapshot(grove, grove, false, 128, []);
        var world = WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore };
        var migrated = LifeState.Import(world, new string('A',64));
        var legacy = System.Text.Json.Nodes.JsonNode.Parse(WorldCodec.Encode(migrated))!;
        foreach (var key in new[] {"Name","Native","Egg","Discoveries"}) legacy["Life"]!.AsObject().Remove(key);
        Check(WorldCodec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(legacy),true).State==migrated,"Original test import");
        Check(!(migrated with { Route = route }).IsValid(), "Imported world lost meadow");
        foreach (var color in new[] { LeafColor.Spring, LeafColor.Summer, LeafColor.Autumn, LeafColor.Spring })
        {
            var egg = Create(color);
            Check(egg.Route == route && egg.IsValid() && egg.Pet == default, "Egg is not a pet");
            Check(WorldCodec.Decode(WorldCodec.Encode(egg),true).State == egg, "Changed egg");
            Check(WorldCodec.Decode(WorldCodec.Encode(egg)).Status == ReadStatus.Unsupported,"Ungated egg");
        }
        Check(!route.Visited(new(Location.Meadow)), "No automatic visit");
        Check(!(world with { Route = route }).IsValid(), "No Grove in 0.2");
    }
}
