using Pets.Rules;
using Pets.Storage;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class Resume03Tests
{
    internal static void Interruptions()
    {
        foreach (var cause in Enum.GetValues<InterruptKind>())
        foreach (int duration in new[] { 0, 29000, 29999, 30000, 30001 })
        foreach (bool manual in new[] { false, true })
        {
            var pause = new PauseState();
            pause.Manual(manual);
            pause.LoseFocus(100);
            pause.Resume();
            Check(pause.IsPaused, "Cannot resume in background");
            pause.LoseFocus(100 + duration);
            pause.Return(100 + duration, cause);
            bool wait = manual || duration >= 30000 || cause is InterruptKind.Sleep or InterruptKind.Lock;
            Check(pause.IsPaused == wait, $"{cause} {duration} {manual}");
            pause.Return(101 + duration, InterruptKind.Focus);
            Check(pause.IsPaused == wait, "Duplicate focus must not dismiss a pause");
            pause.Resume();
            Check(!pause.IsPaused, "Fresh click");
        }
    }

    internal static void Boundaries()
    {
        using var box = new Sandbox();
        var state = Birth.Create(Guid.NewGuid(), LeafColor.Summer, FruitKind.Apple, BallId.Original,
            FavoriteActivity.Ball, AudioLevels.Defaults);
        var story = state.Life!.Story;
        var seen = new HashSet<LifePhase>();

        void Save(WorldSnapshot target)
        {
            var next = StoryCatalog.Transition(state,target) with { Revision = state.Revision + 1 };
            var phase = next.Life!.Phase;
            var opened = WorldStore.Open(box.Root);
            using (var store = opened.Store!)
            {
                Check(state.Revision == 0 ? opened.Status == LoadStatus.Empty : opened.State == state, $"Before {phase}");
                if (phase is LifePhase.Gift or LifePhase.Portrait or LifePhase.EggGift)
                {
                    foreach (var stage in Enum.GetValues<WriteStage>())
                    {
                        var result = store.Commit(next, (point, _) =>
                        {
                            if (point == stage) throw new IOException("Simulated storage failure");
                        });
                        Check(result == WriteResult.Failed, $"Inject {stage} in {phase}: {result}");
                        Check(WorldCodec.Decode(File.ReadAllBytes(box.Main), true).State == state, "Atomic root");
                    }
                }
                var write = store.Commit(next);
                Check(write == WriteResult.Success, $"Save {state.Life!.Phase} -> {phase}: {write}");
                Check(store.Commit(next) == WriteResult.Conflict, "Reject stale revision");
            }
            var restored = WorldStore.Open(box.Root);
            using var reader = restored.Store!;
            Check(!restored.Recovered && restored.State == next, $"After {phase}");
            state = restored.State!;
            seen.Add(phase);
        }

        Save(state);
        Save(Birth.EndIntro(state));
        for (int i=0; i<3; i++) Save(Birth.Stroke(state));
        Save(Birth.Hatch(state,StoryStore.BirthKey(state.Life!)));
        Save(Birth.FinishNaming(state,PetName.Leaf));
        Save(Birth.OpenNames(state));
        Save(Birth.FinishNaming(state,null));
        Check(state.Life!.Name == PetName.Leaf,"Cancel rename");
        Save(StoryCatalog.Record(state,18));
        Save(StoryCatalog.Record(state,32));
        var discoveries = state.Life!.Discoveries;
        Check(state.Life.Preferences is { FoodDiscovered:true, ToyDiscovered:true, ActivityDiscovered:true }
            && discoveries.Food != discoveries.Toy && discoveries.Toy == discoveries.Activity,
            "All three preferences restored after apple and original ball");
        Check(StoryCatalog.Record(state,32)==state,"No duplicate discovery");
        for (int day=1; day<10; day++)
        {
            var bed = new Bedtime();
            bed.Enter();
            bed.Evening();
            bed.Cover(true,true);
            var room = new RoutePoint(Location.Bedroom);
            Save(state with { Route=new(room,room,false,state.Route.Visits | 1,[]),
                Bed=bed.State, Ate=true, Drank=true, ActiveSeconds=610 });
            for (int i=0; i<4; i++) Save(Night.Complete(state));
            Check(state.Pet.Day==day+1 && state.DaysLived==day, "Single morning");
        }
        var grove = new RoutePoint(Location.Grove);
        Save(state with { Route=new(grove,grove,false,state.Route.Visits,[]), Ate=true });
        Save(state with { Drank=true, Life=state.Life! with { Readiness=new(10,false) } });
        Save(Transformation.Preview(state,story,BranchChoice.Dew));
        Save(Transformation.Preview(state,story,BranchChoice.Star));
        Save(Transformation.Confirm(state,story,BranchChoice.Star,null));
        foreach (var trigger in new[] { ChangeTrigger.Elapsed, ChangeTrigger.Elapsed, ChangeTrigger.Shell,
            ChangeTrigger.Elapsed, ChangeTrigger.Butterfly, ChangeTrigger.Elapsed })
        {
            var phase = state.Life!.Phase;
            var foreign = story with { ProfileId=Guid.NewGuid() };
            Check(Transformation.Advance(state,foreign,phase,trigger,10)==state,"Foreign callback");
            Check(Transformation.Advance(state,story with { Generation=2 },phase,trigger,10)==state,"Other generation");
            Save(Transformation.Advance(state,story,phase,trigger,10));
            Check(Transformation.Advance(state,story,phase,trigger,10)==state,"Delayed callback");
        }
        Save(RewardLedger.Open(state));
        var offer = state.Life!.Rewards!.Offer!;
        Save(RewardLedger.Back(state));
        Save(RewardLedger.Open(state));
        Save(RewardLedger.Choose(state,offer,0,1));
        Check(RewardLedger.Choose(state,offer,1,1)==state,"Single gift");
        Save(RewardLedger.Store(state));
        Save(RewardLedger.Bloom(state));
        Save(RewardLedger.Pose(state));
        Save(RewardLedger.Finish(state));
        Save(Succession.Offer(state,LeafColor.Spring,FruitKind.Apple,BallId.Original,FavoriteActivity.Drawing));
        Save(Succession.Land(state));
        Check(state.Life!.Story.Generation==2 && seen.SetEquals(Enum.GetValues<LifePhase>()),"Every phase");
    }
}
