using Pets.Rules;
using Pets.Storage;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class SuccessionTests
{
    private static WorldSnapshot End()
    {
        var boxes=RewardLedger.Open(RewardTests.Flight() with { Cup=new(1,null) });
        var gift=RewardLedger.Choose(boxes,boxes.Life!.Rewards!.Offer!,0,2);
        var seed=RewardLedger.Store(RewardLedger.Equip(gift,3));
        return RewardLedger.Finish(RewardLedger.Pose(RewardLedger.Bloom(seed)));
    }

    internal static void Restart()
    {
        using var box = new Sandbox();
        var end = End() with { Revision=1 };
        var help=new Guidance { SleepDay=5 }.Learn("H05",InputMethod.Drag,false);
        end=end with { Life=end.Life! with { Guidance=help,Speech=new(33,false),Music=new(71,true),Narration=NarrationMode.Minimal } };
        var pages = StoryStore.ForTest(box.Root)!;
        pages.PrepareBirth(end.Life!,null);
        File.WriteAllBytes(box.Main,WorldCodec.Encode(end));
        var state = Succession.Offer(end,LeafColor.Autumn,FruitKind.Pear,BallId.Stars,FavoriteActivity.Petting)
            with { Revision=2 };
        Check(state.DaysLived==end.DaysLived,"Total nights belong to the profile");
        Check(EventLevels.From(state.Life!)==EventLevels.From(end.Life!) &&
            state.Life!.Guidance==help with { SleepDay=0 },"generation carries mixer and learning, resets sleep hint");
        Check(state.IsValid() && state.Cup.Portions==1 && state.Life!.Story.Generation==2,"Garden before birth");
        Check(Succession.Offer(end,LeafColor.Summer,FruitKind.Pear,BallId.Flowers,FavoriteActivity.Ball)==end,
            "No unknown ball");
        using (var store=WorldStore.Open(box.Root).Store!)
        {
            Check(store.Commit(state,new DateOnly(2026,12,24),(_,_)=>throw new IOException())==WriteResult.Failed,
                "Interrupted ending write");
            Check(WorldCodec.Decode(File.ReadAllBytes(box.Main),true).State==end,"Root unchanged");
            Check(store.Commit(state)==WriteResult.Success,"Retry");
        }
        var reopened=WorldStore.Open(box.Root);
        using var writer=reopened.Store!;
        Check(reopened.State==state && pages.ReadEnd(state.Life!.Rewards!.Grants[0])?.Name==PetName.Leaf,"Recover both stories");
        var file = Directory.GetFiles(Path.Combine(box.Root,"stories"),"*.ending").Single();
        File.WriteAllText(file,File.ReadAllText(file).Replace("\"Name\":1","\"Name\":2"));
        Check(pages.ReadEnd(state.Life!.Rewards!.Grants[0])?.Name==PetName.Leaf,"Recover the original name from backup");
        Check(Succession.Offer(state,LeafColor.Spring,FruitKind.Apple,BallId.Original,FavoriteActivity.Ball)==state,"No reroll");
        void Step(WorldSnapshot next)
        {
            state=next with { Revision=state.Revision+1 };
            Check(writer.Commit(state)==WriteResult.Success,$"Save {state.Life!.Phase}");
        }
        Step(Succession.Land(state));
        for (int i=0;i<3;i++) Step(Birth.Stroke(state));
        Check(state.Cup.Portions==1,"No early reset");
        Step(Birth.Hatch(state,StoryStore.BirthKey(state.Life!)));
        Check(state.Cup.Portions==Cup.Portions && state.Pet.Day==1 && state.Life!.Rewards!.Wear.Ball==BallId.Stars,
            "New morning keeps the installed gift");
        Check(state.DaysLived==end.DaysLived,"No reset of the profile at birth");
        var used=state with { Cup=new(1,null) };
        Check(Birth.Hatch(used,"")==used,"Only one reset");
    }

    internal static void AfterVisit()
    {
        var egg=Succession.Offer(End(),LeafColor.Autumn,FruitKind.Pear,BallId.Stars,FavoriteActivity.Petting);
        var shell=Succession.Land(egg);
        for(int i=0;i<3;i++) shell=Birth.Stroke(shell);
        var visitor=VisitorsBook.For(shell.Life!).Heart(1).Invite(1);
        shell=shell with { Life=shell.Life! with { Visitors=visitor with { Focus=0 } } };
        var morning=Birth.FinishNaming(Birth.Hatch(shell,StoryStore.BirthKey(shell.Life!)),PetName.Spark);
        var life=morning.Life!;
        Check(morning.IsValid() && life.Visitors?.Guest==1,"An invited guest stays throughout birth");
        var visited=morning with { Life=life with { Visitors=VisitorsBook.For(life).Invite(1) } };
        Check(new VisitorsBook([1,2,3,4,5,6,7,8]).Invite(9).Invite(1).Guest==0,"Another visit ends an invitation");
        Check(visited.IsValid(),"Visit on the lawn");
        var naming=Birth.OpenNames(visited);
        Check(naming.IsValid() && naming.Life!.Visitors?.Guest==1,"Naming after invitation");
        Check(new VisitorsBook([1], Focus:1, Reading:1).Heart(1).Guest==1,"Keep the open portrait visible");
        var ready=visited with { DaysLived=visited.DaysLived+9,Ate=true,Drank=true,Pet=SessionStart.AtAge(10),
            Life=visited.Life! with { Readiness=new(10,true) } };
        var chosen=Transformation.Preview(ready,life.Story,BranchChoice.Dew);
        var cocoon=Transformation.Confirm(chosen,life.Story,BranchChoice.Dew,null);
        Check(cocoon.IsValid() && cocoon.Life!.Phase==LifePhase.Cocoon,"Cocoon after invitation");
    }

    internal static void Branches()
    {
        var book=new VisitorsBook([]);
        for(int i=1;i<=1000;i++)
        {
            book=book.Completed(i);
            Check(VisitorsBook.BranchOf(i)==(i-1)/8+1,"Stable branch");
            Check(book.Hearts.Length==Math.Min(i,8),"Heart capacity");
            if (i<=8) continue;
            Check(book.Guest==i && book.Leave().Guest==i && book.Leave(true).Guest==0,"New visitor");
            var guest=book.Invite(i-1);
            if(i>9) Check(guest.Leave().Guest==0 && guest.Invite(i-1)==guest,"Invitation");
            Check(book.Heart(i)==book && book.Heart(i,1).Guest==0,"Replacement");
        }
    }

    internal static void HandOff()
    {
        var end=End();
        var next=Succession.Offer(end,LeafColor.Autumn,FruitKind.Pear,BallId.Stars,FavoriteActivity.Petting).Life!;
        Check(next.CanFollow(end.Life!),"The next egg can follow a completed portrait");
        Check(!(next with { Story=new(end.ProfileId,3) }).CanFollow(end.Life!),"No skipped ID");
        Check(!next.CanFollow(RewardTests.Flight().Life!),"No egg before closing");
    }
}
