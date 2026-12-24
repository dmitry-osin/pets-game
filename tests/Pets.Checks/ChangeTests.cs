using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class ChangeTests
{
    private static WorldSnapshot Ready()
    {
        var egg = Birth.Create(Guid.NewGuid(), LeafColor.Spring, FruitKind.Apple, BallId.Original,
            FavoriteActivity.Drawing, AudioLevels.Defaults);
        var born = Birth.FinishNaming(Birth.Hatch(Birth.Stroke(Birth.Stroke(Birth.Stroke(Birth.EndIntro(egg)))),
            new string('A',64)),PetName.Leaf);
        return born with { Pet=SessionStart.AtAge(10), DaysLived=9, Ate=true, Drank=true,
            Life=born.Life! with { Readiness=new(10,true) } };
    }

    internal static void Choice()
    {
        var world=Ready();
        var life=world.Life!;
        var id=life.Story;
        var other=id with { Generation=2 };
        const BranchChoice flower=BranchChoice.Blossom;
        var early=world with { Life=life with { Readiness=default }, Ate=false };
        Check(Transformation.Preview(early,id,flower)==early,"Locked");
        Check(Transformation.Preview(world,other,flower)==world,"Stale story");
        var draft=Guid.NewGuid();
        world=world with { Life=life with { Name=PetName.None }, Draft=new(draft,false) };
        var ask=Transformation.Preview(world,id,flower);
        Check(ask.IsValid() && ask.Life!.Phase==LifePhase.Naming,"Offer name");
        var leave=Transformation.Preview(Birth.FinishNaming(ask,null),id,BranchChoice.None);
        Check(leave.Draft==world.Draft && leave.Life!.Readiness.Ready,"Cancel preserves work");
        var retry=Transformation.Preview(leave,id,BranchChoice.Dew);
        Check(retry.Life!.Phase==LifePhase.Living,"Do not insist");
        Check(Transformation.Confirm(retry,id,flower,draft)==retry,"Wrong preview");
        Check(Transformation.Confirm(retry,id,BranchChoice.Dew,null)==retry,"Need draft decision");
        var confirmed=Transformation.Confirm(retry,id,BranchChoice.Dew,draft);
        Check(confirmed.IsValid() && confirmed.Draft==world.Draft && confirmed.Life!.Phase==LifePhase.Cocoon,"Keep draft");
        Check(Transformation.Preview(confirmed,id,flower)==confirmed,"No second choice");
    }

    internal static void Timeline()
    {
        var ready=Ready();
        var id=ready.Life!.Story;
        foreach (var branch in new[] {BranchChoice.Blossom,BranchChoice.Dew,BranchChoice.Star})
        {
            var state=Transformation.Confirm(Transformation.Preview(ready,id,branch),id,branch,null);
            foreach (var phase in new[] {LifePhase.Cocoon,LifePhase.MagicNight,LifePhase.WaitShell,
                LifePhase.Reveal,LifePhase.WaitFlight,LifePhase.Orbit})
            {
                var old=state.Life!;
                Check(old.Phase==phase && state.IsValid(),"Checkpoint "+phase);
                Check(WorldCodec.Decode(WorldCodec.Encode(state),true).State==state,"Read "+phase);
                var input=phase switch {LifePhase.WaitShell=>ChangeTrigger.Shell,
                    LifePhase.WaitFlight=>ChangeTrigger.Butterfly, _=>ChangeTrigger.Elapsed};
                var duration=phase==LifePhase.Orbit ? 7 : 10;
                Check(Transformation.Advance(state,id,phase,ChangeTrigger.Elapsed,
                    input==ChangeTrigger.Elapsed ? duration-.001 : 3600)==state,"No skip");
                Check(Transformation.Advance(state,id with { Generation=2 },phase,input,duration)==state,"Other story");
                state=Transformation.Advance(state,id,phase,input,duration);
                Check(state.Life!.CanFollow(old) && state.Life.Phase!=phase,"Valid transition");
                Check(Transformation.Advance(state,id,phase,input,60)==state,"Ignore stale event");
                Check(state.Life.Color==ready.Life.Color && state.Life.Preferences==ready.Life.Preferences &&
                    state.ActiveSeconds==ready.ActiveSeconds && state.Pet==ready.Pet,"Independent of branch");
            }
            var end=state.Life!;
            Check(state.IsValid() && end.Phase==LifePhase.FreeFlight && end.Change!.FirstFlight!=Guid.Empty,"Permanent flight");
            Check(!end.CanFollow(end with {Change=end.Change! with { Branch=BranchChoice.None }}),"Fixed branch");
            Check(Transformation.Advance(state,id,end.Phase,ChangeTrigger.Elapsed,3600)==state,"Unlimited flight");
        }
    }

    internal static void Resume()
    {
        var record = JsonNode.Parse(WorldCodec.Encode(Ready()))!;
        var life = record["Life"]!;
        life["Phase"] = (int)LifePhase.Cocoon;
        life["Change"] = new JsonObject
        {
            ["Branch"]=1, ["NameOffered"]=false, ["Decision"]=Guid.NewGuid(),
            ["Emergence"]=Guid.Empty, ["FirstFlight"]=Guid.Empty
        };
        WorldSnapshot? Load() => WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(record),true).State;
        Check(Load()?.Life?.Phase==LifePhase.Cocoon,"Resume confirmed branch");
        life["Change"]!["Branch"] = 0;
        Check(Load()==null,"Missing branch");
    }
}
