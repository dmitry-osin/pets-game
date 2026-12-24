using System;

namespace Pets.Rules;

// Color and preferences live on the owning LifeState through every phase.
public sealed record EggState(StoryId Story, int Steps);
public readonly record struct Discoveries(Guid Food, Guid Toy, Guid Activity);

public static class Birth
{
    private static readonly RoutePoint Grove = new(Location.Grove);
    internal static readonly RouteSnapshot AtNest = new(Grove,Grove,false,1 << 7,[]);

    public static WorldSnapshot Create(Guid profile, LeafColor color, FruitKind food, BallId toy,
        FavoriteActivity activity, AudioLevels audio)
    {
        if (!Enum.IsDefined(color) || !Enum.IsDefined(food) || !Enum.IsDefined(activity) || toy != BallId.Original)
            throw new ArgumentException("Unavailable first egg variant.");
        var story = new StoryId(profile,1);
        var life = new LifeState(story,2,LifePhase.Intro,0,color,new(food,toy,activity),"",
            NarrationMode.Moderate,audio.Leaf,audio.Ambience) { Native = true, Egg = new(story,0) };
        return WorldSnapshot.New(profile) with
        {
            Version = WorldSnapshot.GenerationVersion, Life = life, Audio = audio, Pet = default,
            Route = AtNest, Mode = MeadowMode.Explore, Position = new(-.46f,.48f)
        };
    }

    public static WorldSnapshot EndIntro(WorldSnapshot state) =>
        state.Life is { Phase: LifePhase.Intro } life
            ? state with { Life = life with { Phase = LifePhase.Nest } } : state;

    public static WorldSnapshot Stroke(WorldSnapshot state)
    {
        if (state.Life is { Phase: LifePhase.Nest, Visitors.Garden: true }) return state;
        if (state.Life is not { Phase: LifePhase.Nest, Egg: { Steps: < 3 } egg } life) return state;
        var step = egg.Steps + 1;
        return state with { Life = life with { Egg = egg with { Steps = step },
            Phase = step == 3 ? LifePhase.Hatching : LifePhase.Nest } };
    }

    public static WorldSnapshot Hatch(WorldSnapshot state, string page) =>
        state.Life is { Phase: LifePhase.Hatching, Egg.Steps: 3 } life
            ? Succession.Morning(state) with { Pet = SessionStart.AtAge(1),
                Life = life with { Phase = LifePhase.Naming, Egg = null, FirstPage = page,
                    Visitors = life.Visitors?.Leave(birth:true) } }
            : state;

    public static WorldSnapshot OpenNames(WorldSnapshot state) =>
        state.Life is { Phase: LifePhase.Living } life && !state.Route.InTransit &&
        state.Mode == MeadowMode.Explore && !state.Bed.InBed && !state.Album.Open && state.Draft?.AtEasel != true
            ? state with { Life = life with { Phase = LifePhase.Naming, Visitors=life.Visitors?.CloseView() } } : state;

    public static WorldSnapshot FinishNaming(WorldSnapshot state, PetName? choice) =>
        state.Life is { Phase: LifePhase.Naming } life
            ? state with { Life = life with { Phase = LifePhase.Living,
                Name = PetNames.Confirm(life.Story,life.Story,life.Name,choice ?? PetName.None,false) } }
            : state;
}
