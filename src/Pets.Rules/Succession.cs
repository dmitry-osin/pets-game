using System;
using System.Linq;

namespace Pets.Rules;

// Originals are append-only. Consecutive end positions identify the drawings of each pet.
public sealed record StoryEnding(StoryId Story, string FirstPage, PetName Name, Preferences Preferences,
    Discoveries Discoveries, ChangeState Change, Grant Gift, int DrawingEnd)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StoryJournal? Journal { get; init; }

    public static StoryEnding From(WorldSnapshot world)
    {
        var life=world.Life!;
        return new(life.Story,life.FirstPage,life.Name,life.Preferences,life.Discoveries,life.Change!,
            life.Rewards!.Grants[^1],world.Catalog.Originals.Length) { Journal=life.Journal };
    }

    public byte[] Encode() => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(this);
    public string Key() => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encode()));
}

public static class Succession
{
    public static bool Available(RewardLedger? rewards, long generation, BallId toy) =>
        toy == BallId.Original || Enum.IsDefined(toy) && rewards?.Grants != null &&
        rewards.Grants.Any(g => g?.Offer?.Story.Generation < generation && g.Item == (int)toy);

    public static WorldSnapshot Offer(WorldSnapshot world, LeafColor color, FruitKind food, BallId toy,
        FavoriteActivity activity)
    {
        if (world.Life is not { Phase: LifePhase.StoryEnd, Rewards: { Editing: false } book } old ||
            old.NextGeneration == long.MaxValue || !Available(book, old.NextGeneration, toy) ||
            !Enum.IsDefined(color) || !Enum.IsDefined(food) || !Enum.IsDefined(activity)) return world;

        var story = new StoryId(world.ProfileId, old.NextGeneration);
        var archive = (Grant[])book.Grants.Clone();
        archive[^1] = archive[^1] with { Ending=StoryEnding.From(world).Key() };
        var life = new LifeState(story, story.Generation + 1, LifePhase.EggGift, world.DaysLived, color,
            new(food,toy,activity), "", old.Narration, old.Speech, old.Music)
            { Native = true, Shelf=old.Shelf, Guidance=old.Guidance with { SleepDay=0 }, Egg = new(story,0), Rewards = book with { Grants=archive },
                Visitors = VisitorsBook.For(old).Completed(old.Story.Generation) };
        // Keep the old supplies and draft until the child completes the three strokes.
        return world with
        {
            Life = life, Pet = default, Trail = null, Position = new(-.46f,.48f),
            Ate = false, Drank = false, Fatigue = 0, Bed = default, Prompts = default,
            Invitations = default, ActiveSeconds = 0, Album = default
        };
    }

    public static WorldSnapshot Land(WorldSnapshot world) =>
        world.Life is { Phase: LifePhase.EggGift } life
            ? world with { Life = life with { Phase = LifePhase.Nest } } : world;

    internal static bool Follows(LifeState old, LifeState next) =>
        old.Phase == LifePhase.StoryEnd && old.Rewards is { Editing:false } &&
        next is { Phase: LifePhase.EggGift, Native:true, Egg.Steps:0 } &&
        next.Story == new StoryId(old.Story.ProfileId, old.NextGeneration) &&
        next.Egg.Story == next.Story && Kept(old.Rewards, next.Rewards) &&
        next.Narration == old.Narration && next.Speech == old.Speech && next.Music == old.Music;

    private static bool Kept(RewardLedger before, RewardLedger? after)
    {
        if (after==null || before.Grants.Length==0 || before.Grants.Length!=after.Grants.Length ||
            after.Grants[^1].Ending==null) return false;
        var entries=(Grant[])after.Grants.Clone();
        entries[^1]=entries[^1] with { Ending=null };
        return before==after with { Grants=entries };
    }

    internal static WorldSnapshot Morning(WorldSnapshot world)
    {
        if (world.Life!.Story.Generation == 1) return world;
        return WorldSnapshot.New(world.ProfileId) with
        {
            Life = world.Life, DaysLived = world.DaysLived, Version = world.Version, Revision = world.Revision,
            Mode = MeadowMode.Explore, Position = new(-.46f,.48f), Route = Birth.AtNest,
            Catalog = world.Catalog, Skills = world.Skills, Audio = world.Audio,
            HouseSeen = world.HouseSeen
        };
    }
}
