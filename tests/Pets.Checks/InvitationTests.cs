using Pets.Rules;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class InvitationTests
{
    private static void Check(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    public static void IdleWindows()
    {
        var c = new InvitationContext(RouteSnapshot.Initial,50,19,EnergyBand.Fresh,true,true);
        Check(ActivityChoice.ForPrompt(WishKind.Ball,false)==Activity.Idle &&
            ActivityChoice.ForPrompt(WishKind.Ball,true)==Activity.Invite,"only demonstrate a local toy");
        Check(Invitation.Interest(c)==null && Invitation.Choose(c)==null,"look around");
        Check(Invitation.Interest(c with {Idle=25})==WishKind.Ball,"notice ball");
        Check(Invitation.Choose(c with {Idle=44})==null,"no early bubble");
        c = c with {Idle=50};
        Check(Invitation.Choose(c)==WishKind.Ball && Invitation.Choose(c with {Busy=true})==null,"quiet only");
        Check(Invitation.Choose(c with {BallFree=false})!=WishKind.Ball,"unavailable");
        Check(Invitation.Choose(c with {Energy=EnergyBand.Sleepy})!=WishKind.Ball,"calm");
        Check(Invitation.Choose(c with {Now=600})==WishKind.Fireflies,"evening");
        var room = c.Route with {Origin=new(Location.Bedroom),Target=new(Location.Bedroom),Visits=63};
        Check(Invitation.Choose(c with {Now=600,Route=room})==WishKind.Fireflies,"invite outdoors at dusk");
        var played = default(InvitationHistory).Played(WishKind.Ball,50);
        Check(played.After is >=110 and <=170 && Invitation.Choose(c with {Now=109,History=played})==null,"play delay");
        var ignored = played.Ignored(WishKind.Flowers,170);
        Check(ignored.After is >=350 and <=470 && Invitation.Choose(c with {Now=349,History=ignored})==null,"declined");
        Check(Invitation.Choose(c with {Now=480,History=ignored}) is { } next && next!=WishKind.Flowers,"rotate");
        var stopped = ignored.Ignored(WishKind.Draw,480).Ignored(WishKind.Pond,810);
        Check(Invitation.Choose(c with {Now=1700,History=stopped})==null,"give space");
        Check(Invitation.Choose(c with {Now=1900,History=stopped.Played(WishKind.Draw,1700)})!=null,"together again");
        var offered = new HashSet<WishKind>();
        foreach (Location place in Enum.GetValues<Location>())
        {
            var route = c.Route with {Origin=new(place),Target=new(place)};
            var choice = Invitation.Choose(c with { Route=route });
            Check(choice.HasValue,"activity in "+place);
            offered.Add(choice!.Value);
        }
        Check(offered.Count>=5,"variety");
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Mode=MeadowMode.Explore,ActiveSeconds=175,Invitations=ignored };
        Check(WorldCodec.Decode(WorldCodec.Encode(state)).State==state,"retain refusal");
        var old = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        old["Version"]=20;
        old.Remove("Invitations");
        Check(WorldCodec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(old)).State==state with {Invitations=default},"upgrade");
    }

    public static void NearestMeal()
    {
        var state = WorldSnapshot.New(Guid.NewGuid());
        Check(FoodPath.Find(state)[0].Action==FoodAction.Basket,"use stock");
        var stock = state.Basket with {Counts=[..state.Basket.Counts.Select(_=>"0")]};
        var pots = GardenState.Initial;
        var empty = pots with {First=pots.Second};
        var trees = new OrchardState([60,60,60,60,60,60,60,60],[90,90,90,0,90,90]);
        state = state with {Basket=stock,Orchard=trees,Garden=empty};
        var pear = FoodPath.Find(state);
        Check(pear.Length==2 && pear[0].At.Place==Location.Orchard && pear[1] is {Action:FoodAction.PickTree,Slot:3,Kind:FruitKind.Pear},"nearest ripe pear");
        var fruit = new LooseFruit(Guid.NewGuid(),FruitKind.Lemon,Location.Meadow,FruitUse.Free,1,true,new(0,0));
        Check(FoodPath.Find(state with {Basket=stock with {Outside=[fruit]}})[0].Id==fruit.Id,"loose nearby");
        state = state with {Orchard=trees with {Pears=trees.Pears.SetItem(3,90)},Can=new(GardenSite.Spring,0)};
        var bare = FoodPath.Find(state);
        Check(bare.Any(s=>s.Action==FoodAction.Fill) && bare.Count(s=>s.Action==FoodAction.WaterTree)==2,"bare garden");
        var flower = pots.First with {Slots=[GrowthStage.Picked,GrowthStage.Flower,GrowthStage.Picked]};
        state = state with {Garden=empty with {Third=flower}};
        var path = FoodPath.Find(state);
        Check(path[0].At.Place==Location.Pots && path.Any(s=>s.At.Spring) &&
            path[^1] is {Action:FoodAction.PickPot,Index:2,Slot:1},"spring and single water");
        var wet = FoodPath.Find(state with { Can=new(GardenSite.Pots,1) });
        Check(!wet.Any(s=>s.At.Spring) && wet.Count(s=>s.Action==FoodAction.WaterPot)==1,"one portion enough");
        Check(state.Garden.Third==flower && state.Can.Portions==0,"read only");
    }
}
