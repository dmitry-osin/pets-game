using System;

namespace Pets.Rules;

public readonly record struct StoryId(Guid ProfileId, long Generation);
public enum StoryEvent { FirstMeeting, Birth }
public enum LeafColor { Spring, Summer, Autumn }
public enum FavoriteActivity { Drawing, Ball, Petting, Gardening }
public enum BallId { Original, Rainbow, Flowers, Stars }
public enum NarrationMode { Off, Minimal, Moderate }

public sealed record Preferences(FruitKind Food, BallId Toy, FavoriteActivity Activity,
    bool FoodDiscovered = false, bool ToyDiscovered = false, bool ActivityDiscovered = false);

public enum LifePhase
{
    Intro, Nest, Hatching, Naming, Living, Waking, Cocoon, MagicNight, WaitShell, Reveal, WaitFlight,
    Orbit, FreeFlight, Boxes, Gift, Seed, PersonalFlower, Portrait, StoryEnd, EggGift
}

// This table describes structural edges only. Each feature must also validate the triggering action.
public static class LifeFlow
{
    public static bool Allows(LifePhase from, LifePhase to) => from switch
    {
        LifePhase.Intro or LifePhase.EggGift => to == LifePhase.Nest,
        LifePhase.Nest => to == LifePhase.Hatching,
        LifePhase.Hatching => to == LifePhase.Naming,
        LifePhase.Naming or LifePhase.Waking => to == LifePhase.Living,
        LifePhase.Living => to is LifePhase.Naming or LifePhase.Waking or LifePhase.Cocoon,
        LifePhase.Cocoon => to == LifePhase.MagicNight,
        LifePhase.MagicNight => to == LifePhase.WaitShell,
        LifePhase.WaitShell => to == LifePhase.Reveal,
        LifePhase.Reveal => to == LifePhase.WaitFlight,
        LifePhase.WaitFlight => to == LifePhase.Orbit,
        LifePhase.Orbit => to == LifePhase.FreeFlight,
        LifePhase.FreeFlight => to == LifePhase.Boxes,
        LifePhase.Boxes => to is LifePhase.FreeFlight or LifePhase.Gift,
        LifePhase.Gift => to == LifePhase.Seed,
        LifePhase.Seed => to == LifePhase.PersonalFlower,
        LifePhase.PersonalFlower => to == LifePhase.Portrait,
        LifePhase.Portrait => to == LifePhase.StoryEnd,
        LifePhase.StoryEnd => to == LifePhase.EggGift,
        _ => false
    };
}

// A native generation starts in an egg. Imported generations retain their original first page.
public sealed record LifeState(StoryId Story, long NextGeneration, LifePhase Phase, int NightsAtImport,
    LeafColor Color, Preferences Preferences, string FirstPage, NarrationMode Narration, Volume Speech, Volume Music)
{
    public Guidance Guidance { get; init; }=new();
    public BookShelf? Shelf { get; init; }
    public StoryJournal? Journal { get; init; }
    public VisitorsBook? Visitors { get; init; }
    public RewardLedger? Rewards { get; init; }
    public ChangeState? Change { get; init; }
    public ChangeReadiness Readiness { get; init; }
    public bool Native { get; init; }
    public EggState? Egg { get; init; }
    public PetName Name { get; init; }
    public Discoveries Discoveries { get; init; }

    public LifeState Discover(Guid id, FruitKind? food = null, BallId? toy = null,
        FavoriteActivity? activity = null, bool participated = true)
    {
        if (Phase != LifePhase.Living || id == Guid.Empty || !participated) return this;
        var p = Preferences;
        var d = Discoveries;
        if (food == p.Food && !p.FoodDiscovered) d = d with { Food = id };
        if (toy == p.Toy && !p.ToyDiscovered) d = d with { Toy = id };
        if (activity == p.Activity && !p.ActivityDiscovered) d = d with { Activity = id };
        if (d == Discoveries) return this;
        return this with { Discoveries = d, Preferences = p with
        {
            FoodDiscovered = d.Food != Guid.Empty, ToyDiscovered = d.Toy != Guid.Empty,
            ActivityDiscovered = d.Activity != Guid.Empty
        } };
    }

    public bool CanFollow(LifeState prior)
    {
        if (Story != prior.Story) return Succession.Follows(prior,this);
        if (prior.Journal!=null && Journal?.Extends(prior.Journal)!=true) return false;
        if (prior.Phase != Phase && !LifeFlow.Allows(prior.Phase,Phase)) return false;
        if (!RewardLedger.Follows(prior,this) || !ChangeState.Follows(prior.Change,Change) || !Readiness.Follows(prior.Readiness)) return false;
        if (Native != prior.Native || Story != prior.Story || Color != prior.Color ||
            NightsAtImport != prior.NightsAtImport || Preferences.Activity != prior.Preferences.Activity ||
            Preferences.Food != prior.Preferences.Food || Preferences.Toy != prior.Preferences.Toy) return false;
        if (prior.Phase != LifePhase.Naming && Name != prior.Name) return false;
        if (prior.Egg is { } egg && Egg is { } next &&
            (next.Steps < egg.Steps || next.Steps > egg.Steps + (prior.Phase == LifePhase.Nest ? 1 : 0))) return false;
        if (prior.Phase != LifePhase.Hatching && prior.FirstPage != FirstPage) return false;
        static bool Kept(Guid from, Guid to) => from == Guid.Empty || from == to;
        return Kept(prior.Discoveries.Food,Discoveries.Food) && Kept(prior.Discoveries.Toy,Discoveries.Toy) &&
            Kept(prior.Discoveries.Activity,Discoveries.Activity);
    }

    public static WorldSnapshot Import(WorldSnapshot source, string firstPage)
    {
        if (source.Version != WorldSnapshot.CurrentVersion || !source.IsValid() || source.Revision >= long.MaxValue - 2)
            throw new ArgumentException("Cannot migrate this world.", nameof(source));
        // A per-profile draw makes retries and recovery from the old copy agree.
        var activity = (FavoriteActivity)(source.ProfileId.ToByteArray()[0] % 4);
        var phase = source.Bed.Stage == NightStage.Waking ? LifePhase.Waking : LifePhase.Living;
        var life = new LifeState(new(source.ProfileId, 1), 2, phase, source.DaysLived,
            LeafColor.Spring, new(FruitKind.Apple, BallId.Original, activity), firstPage,
            NarrationMode.Moderate, source.Audio.Leaf, source.Audio.Ambience);
        return source with { Version = WorldSnapshot.GenerationVersion, Revision = source.Revision + 1, Life = life };
    }

    internal bool Valid(WorldSnapshot world)
    {
        if (Story.ProfileId!=world.ProfileId || Story.Generation is <1 or >=long.MaxValue ||
            NextGeneration!=Story.Generation+1 || !Enum.IsDefined(Phase) ||
            (Rewards==null ? Story.Generation!=1 || Phase>=LifePhase.Boxes : !Rewards.Valid(this))) return false;
        if (Guidance==null || !Guidance.Valid()) return false;
        if (Shelf!=null && !Shelf.Valid(Story.Generation)) return false;
        if (Journal!=null && (Egg!=null || !Journal.Valid(Story,Color,world.Catalog))) return false;
        if (Visitors != null && !Visitors.Valid(this)) return false;
        if (Change != null && !Change.Valid(world,this)) return false;
        if (!Readiness.Valid(world) || !Enum.IsDefined(Name) ||
            !Enum.IsDefined(Color) || !Enum.IsDefined(Narration) || Speech.Percent is < 0 or > 100 ||
            Music.Percent is < 0 or > 100 || Preferences is not { } p ||
            !Succession.Available(Rewards, Story.Generation, p.Toy) ||
            !Enum.IsDefined(p.Food) || !Enum.IsDefined(p.Activity) ||
            p.FoodDiscovered != (Discoveries.Food != Guid.Empty) ||
            p.ToyDiscovered != (Discoveries.Toy != Guid.Empty) ||
            p.ActivityDiscovered != (Discoveries.Activity != Guid.Empty)) return false;
        if (Native)
        {
            if (NightsAtImport < 0 || NightsAtImport > world.DaysLived || Story.Generation==1 && NightsAtImport!=0 ||
                !world.Route.Visited(new(Location.Grove))) return false;
        }
        else if (Color != LeafColor.Spring || p.Food != FruitKind.Apple || NightsAtImport < 0 ||
            NightsAtImport > world.DaysLived || !world.Route.Visited(new(Location.Meadow))) return false;
        if (Egg is { } egg)
        {
            if (!Native || egg.Story != Story || FirstPage != "" || Name != PetName.None || Discoveries != default ||
                world.Pet != default || world.DaysLived != NightsAtImport || world.ActiveSeconds != 0 || world.Ate || world.Drank ||
                (Story.Generation == 1 ? world.Route != Birth.AtNest || world.Draft != null : !Transformation.InGrove(world)) ||
                world.Mode != MeadowMode.Explore || world.Choice != MeadowChoice.None ||
                world.Bed != default || world.Album.Open || world.Fatigue != 0) return false;
            return Phase switch
            {
                LifePhase.Intro => Story.Generation == 1 && egg.Steps == 0,
                LifePhase.EggGift => Story.Generation > 1 && egg.Steps == 0,
                LifePhase.Nest => egg.Steps is >= 0 and <= 2,
                LifePhase.Hatching => egg.Steps == 3,
                _ => false
            };
        }
        if (FirstPage is not { Length: 64 } || FirstPage.AsSpan().ContainsAnyExcept("0123456789ABCDEF".AsSpan()) ||
            world.Pet.Day != (Native ? 1L : 7L) + world.DaysLived - NightsAtImport ||
            world.Pet != SessionStart.AtAge(world.Pet.Day)) return false;
        if (Phase is >= LifePhase.Cocoon and <= LifePhase.StoryEnd) return Change != null;
        if (Phase == LifePhase.Naming) return !world.Route.InTransit && !world.Bed.InBed &&
            !world.Album.Open && world.Mode == MeadowMode.Explore && world.Draft?.AtEasel != true;
        return Phase == (world.Bed.Stage == NightStage.Waking ? LifePhase.Waking : LifePhase.Living);
    }
}
