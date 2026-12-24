using Pets.Rules;
using Pets.Storage;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class RewardTests
{
    internal static WorldSnapshot Flight()
    {
        var world=Birth.Create(Guid.NewGuid(), LeafColor.Spring, FruitKind.Apple, BallId.Original,
            FavoriteActivity.Drawing, AudioLevels.Defaults);
        var born=Birth.FinishNaming(Birth.Hatch(Birth.Stroke(Birth.Stroke(Birth.Stroke(Birth.EndIntro(world)))),
            new string('A',64)),PetName.Leaf);
        var life=born.Life! with { Readiness=new(10,true),Phase=LifePhase.FreeFlight,
            Change=new(BranchChoice.Dew,false,Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid()) };
        return born with { Pet=SessionStart.AtAge(10), DaysLived=9, Ate=true,Drank=true,
            Life=life with { FirstPage=StoryStore.BirthKey(life) } };
    }

    internal static void Choices()
    {
        foreach (var order in new[] {"012","021","102","120","201","210"})
        {
            var ids=new List<int>();
            foreach (char group in order)
            for(int i=0;i<3;i++)
            {
                var catalog=RewardCatalog.Current;
                var box=catalog.Plan(ids);
                int key=group-'0';
                Check(box.At(key)==key && !box.Direct,"Available group");
                int item=catalog.Pick(box,key,ids,0);
                Check(!ids.Contains(item) && (int)catalog.Find(item).Group==key,"New gift in group");
                ids.Add(item);
                if (i==2 && ids.Count<9) Check(catalog.Plan(ids).At(key)!=key,"Exhausted");
            }
            var direct=RewardCatalog.Current.Plan(ids);
            Check(direct.Direct,"Direct after nine");
            foreach(int index in new[]{0,0,0,1,2})
            {
                int id=RewardCatalog.Current.Pick(direct,index,ids,17);
                Check(id==7+index,"Exact decoration");
                ids.Add(id);
            }
        }
        var expanded=RewardCatalog.Current.Items.Concat(Enumerable.Range(10,39)
            .Select(i=>new RewardItem(i,RewardGroup.Home,RewardSlot.Rug,"test"+i))).Reverse();
        var big=new RewardCatalog(expanded);
        var owned=new List<int>();
        for(int i=0;i<48;i++)
        {
            var plan=big.Plan(owned);
            var id=big.Pick(plan,0,owned,i);
            Check(!owned.Contains(id) && big.Find(id).Id==id,"48 stable IDs");
            owned.Add(id);
        }
        Check(big.Plan(owned).Direct && big.Find(7).Key=="lantern","Stable direct choices");
    }

    private static WorldSnapshot CompletedSet()
    {
        var world=Flight();
        var life=world.Life!;
        var grants=new List<Grant>();
        for(int i=1;i<=9;i++)
        {
            var offer=new RewardOffer(new(world.ProfileId,i),Guid.NewGuid(),
                RewardCatalog.Version03.Plan(grants.Select(g=>g.Item)));
            grants.Add(new(offer,0,i,LeafColor.Spring,Guid.NewGuid(),new(Guid.NewGuid(),-1)));
        }
        life=life with { Story=new(world.ProfileId,10),NextGeneration=11,Rewards=RewardLedger.Empty with { Grants=[..grants] } };
        return world with { Life=life with { FirstPage=StoryStore.BirthKey(life) } };
    }

    internal static void Archive()
    {
        var boxes=RewardLedger.Open(CompletedSet());
        var bytes=WorldCodec.Encode(boxes);
        var big=new RewardCatalog(RewardCatalog.Version03.Items.Concat(Enumerable.Range(10,39)
            .Select(i=>new RewardItem(i,RewardGroup.Home,RewardSlot.Rug,"test"+i))));
        var history=boxes.Life!.Rewards!.Grants;
        Check(!big.Plan(history.Select(x=>x.Item)).Direct,"Expanded queue differs");
        var prior=WorldCodec.Decode(bytes,true).State!;
        Check(prior==boxes && prior.Life!.Rewards!.Offer!.Boxes.Direct,"Read original 0.3 proposal");
        var offer=prior.Life!.Rewards!.Offer!;
        var granted=RewardLedger.Choose(prior,offer,0,500);
        var g=granted.Life!.Rewards!;
        Check(g.Available(new(7,0))==2,"Repeat lantern");
        Check(RewardLedger.Choose(granted,offer,2,0)==granted,"Never grant twice");
        var other=g.Grants[^1] with { Item=9 };
        var malformed=granted with { Life=granted.Life with { Rewards=g with { Grants=[..history,other] } } };
        Check(!malformed.IsValid(),"Box content must match");
        var changed=g with { Grants=[..history,other with { Box=2 }] };
        Check(!(granted.Life with { Rewards=changed }).CanFollow(granted.Life),"No rewriting history");
        var misplaced=g with { Places=[new(20,new(0,10))] };
        Check(!(granted with { Life=granted.Life with { Rewards=misplaced } }).IsValid(),"No flower before bloom");
    }

    internal static void Disk()
    {
        CheckDisk(Flight(),1,6);
        CheckDisk(CompletedSet(),2,9);
    }

    private static void CheckDisk(WorldSnapshot source,int slot,int expected)
    {
        using var box=new Sandbox();
        var w=source with { Revision=1 };
        StoryStore.ForTest(box.Root)!.PrepareBirth(w.Life!,null);
        File.WriteAllBytes(box.Main,WorldCodec.Encode(w));
        var opened=WorldStore.Open(box.Root);
        using var store=opened.Store!;
        var boxes=RewardLedger.Open(w) with { Revision=2 };
        Check(WorldCodec.Decode(WorldCodec.Encode(boxes),true).State==boxes,"Offer serialization equality");
        var result=store.Commit(boxes,new DateOnly(2026,12,24));
        Check(result==WriteResult.Success,$"Offer published {result} {boxes.IsValid()} {boxes.Life!.CanFollow(w.Life!)}");
        var offer=boxes.Life!.Rewards!.Offer!;
        var gift=RewardLedger.Choose(boxes,offer,slot,2) with { Revision=3 };
        Check(store.Commit(gift,new DateOnly(2026,12,24),(_,_)=>throw new IOException())==WriteResult.Failed,"Interrupted");
        Check(WorldCodec.Decode(File.ReadAllBytes(box.Main),true).State!.Life!.Phase==LifePhase.Boxes,"Still closed");
        Check(store.Commit(gift,new DateOnly(2026,12,24))==WriteResult.Success,"Retry");
        Check(WorldCodec.Decode(File.ReadAllBytes(box.Main),true).State!.Life!.Rewards!.Grants[^1].Item==expected,"Same reward");
    }

    internal static void Resume()
    {
        var world=Flight();
        Check(world.IsValid(),"Valid after flight");
        var boxes=RewardLedger.Open(world);
        var offer=boxes.Life!.Rewards!.Offer!;
        Check(RewardLedger.Open(RewardLedger.Back(boxes)).Life!.Rewards!.Offer==offer,"Same offer");
        Check(RewardLedger.Choose(boxes,offer with { Id=Guid.NewGuid() },0,2)==boxes,"Stale offer");
        var gift=RewardLedger.Choose(boxes,offer,0,2);
        Check(RewardLedger.Choose(gift,offer,1,0)==gift,"Double tap");
        var bloom=RewardLedger.Bloom(RewardLedger.Store(RewardLedger.Equip(gift,3)));
        var photo=RewardLedger.Pose(bloom);
        var end=RewardLedger.Finish(photo);
        Check(end.Life!.Phase==LifePhase.StoryEnd && RewardLedger.Finish(end)==end,"One portrait");
        Check(end.Life.Rewards!.Wear.Ball==BallId.Stars,"Selected ball survives");
        Check(RewardLedger.Equip(end,0).Life!.Rewards!.Wear.Ball==BallId.Original,"Restore original");
        Check(WorldCodec.Decode(WorldCodec.Encode(end),true).State?.Life?.Rewards?.Grants.Single().Photo!=null,"Photo saved");
        Check(LifeFlow.Allows(LifePhase.Boxes,LifePhase.FreeFlight),"Close unopened boxes and keep flying");
    }
}
