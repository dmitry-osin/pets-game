using System;

namespace Pets.Rules;

public readonly record struct StoryId(Guid ProfileId, long Generation);
public enum StoryEvent { FirstMeeting }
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
        LifePhase.Boxes => to == LifePhase.Gift,
        LifePhase.Gift => to == LifePhase.Seed,
        LifePhase.Seed => to == LifePhase.PersonalFlower,
        LifePhase.PersonalFlower => to == LifePhase.Portrait,
        LifePhase.Portrait => to == LifePhase.StoryEnd,
        LifePhase.StoryEnd => to == LifePhase.EggGift,
        _ => false
    };
}

// Only migrated caterpillars are playable in the first increment. Never silently load a later phase.
public sealed record LifeState(StoryId Story, long NextGeneration, LifePhase Phase, int NightsAtImport,
    LeafColor Color, Preferences Preferences, string FirstPage, NarrationMode Narration, Volume Speech, Volume Music)
{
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

    internal bool Valid(WorldSnapshot world) =>
        Story == new StoryId(world.ProfileId, 1) && NextGeneration == 2 &&
        Phase == (world.Bed.Stage == NightStage.Waking ? LifePhase.Waking : LifePhase.Living) &&
        NightsAtImport >= 0 && NightsAtImport <= world.DaysLived &&
        world.Pet.Day == 7L + world.DaysLived - NightsAtImport &&
        world.Pet == SessionStart.AtAge(world.Pet.Day) && Color == LeafColor.Spring &&
        Preferences is { Food: FruitKind.Apple, Toy: BallId.Original } && Enum.IsDefined(Preferences.Activity) &&
        FirstPage is { Length: 64 } && !FirstPage.AsSpan().ContainsAnyExcept("0123456789ABCDEF".AsSpan()) &&
        Enum.IsDefined(Narration) && Speech is { Percent: >= 0 and <= 100 } && Music is { Percent: >= 0 and <= 100 };
}
