using System;

namespace Pets.Rules;

public enum MeadowMode { Greeting, Explore, Close }
public enum MeadowChoice
{
    None, Cup, Seat1, Seat2, Seat3, Loose1, Loose2, Loose3, Loose4, Loose5, Loose6,
    Loose7, Loose8, Loose9, Loose10, Loose11, Loose12, Loose13, Loose14,
    Strawberry, Blueberry, Raspberry, Blackberry, RedCurrant, Gooseberry,
    Mandarin, Lemon, Kiwi, Peach, Pineapple, Banana, Pear
}

public readonly record struct MeadowPoint(float X, float Z)
{
    public const float FrontGrass = 4.65f;
    public static bool HasGrass(Location place) => place is Location.Meadow or Location.Grove or Location.Pots or Location.Orchard;

    internal bool Walkable(RoutePoint origin) => Inside() ||
        !origin.Spring && HasGrass(origin.Place) && Math.Abs(X) <= 4.5f && Z is > 2.6f and <= FrontGrass;

    // The 9 by 5.2 metre floor of Meadow.tscn, in the local ground plane.
    internal bool Inside(float radius = 0) =>
        Math.Abs(X) <= 4.5f - radius && Math.Abs(Z) <= 2.6f - radius;
}

public readonly record struct SegmentPose(MeadowPoint Offset, float Yaw)
{
    internal bool Valid => Math.Abs(Offset.X) <= 3 && Math.Abs(Offset.Z) <= 3 && Math.Abs(Yaw) <= MathF.PI;
}

public readonly record struct TrailSnapshot(SegmentPose Front, SegmentPose Second, SegmentPose Middle,
    SegmentPose Fourth, SegmentPose Tail, float Neck, float RestNeck)
{
    internal bool Valid => Front.Valid && Second.Valid && Middle.Valid && Fourth.Valid && Tail.Valid &&
        Math.Abs(Neck) <= 1.13f && Math.Abs(RestNeck) <= 1.13f;
}

public readonly record struct AppleSeat(int Portions, double RefillSeconds)
{
    internal bool Valid => Portions == 0 ? RefillSeconds is > 0 and <= 3 :
        Portions is > 0 and <= Basket.Portions && RefillSeconds == 0;
}

public readonly record struct GrassApple(int Portions, MeadowPoint Position)
{
    internal bool Valid => Portions is > 0 and <= Basket.Portions && Position.Inside(0.24f);
}

// Loose fruit is stored in extraction order. No runtime instance id crosses a session boundary.
public readonly record struct BasketSnapshot(AppleSeat First, AppleSeat Second, AppleSeat Third,
    GrassApple? Oldest, GrassApple? Next, GrassApple? Last)
{
    internal bool Valid => First.Valid && Second.Valid && Third.Valid &&
        Oldest is not { Valid: false } && Next is not { Valid: false } && Last is not { Valid: false } &&
        (Next == null || Oldest != null) && (Last == null || Next != null);

    internal bool Has(MeadowChoice choice) => choice switch
    {
        MeadowChoice.Seat1 => First.Portions > 0,
        MeadowChoice.Seat2 => Second.Portions > 0,
        MeadowChoice.Seat3 => Third.Portions > 0,
        MeadowChoice.Loose1 => Oldest != null,
        MeadowChoice.Loose2 => Next != null,
        MeadowChoice.Loose3 => Last != null,
        _ => false
    };
}

internal readonly record struct LegacyCup(int Portions, MeadowPoint? Position, double RefillElapsed)
{
    internal bool Valid => Portions == 0
        ? Position == null && RefillElapsed >= 0 && RefillElapsed < 2
        : Portions is > 0 and <= Cup.Portions && RefillElapsed == 0 && (Position?.Inside(0.38f) ?? true);
}

public readonly record struct CupSnapshot(int Portions, MeadowPoint? Position, bool AtSink = false)
{
    internal bool Valid => Portions is >= 0 and <= Cup.Portions &&
        (Position == null || Portions > 0 && !AtSink && Position.Value.Inside(0.38f));
}

public sealed record WorldSnapshot(int Version, long Revision, Guid ProfileId, int DaysLived,
    SessionStart Pet, MeadowMode Mode, MeadowPoint Position, TrailSnapshot? Trail, MeadowPoint Ball,
    PantrySnapshot Basket, CupSnapshot Cup, MeadowChoice Choice, bool Ate, bool Drank)
{
    public const int CurrentVersion = 22;
    public const int GenerationVersion = 23;

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public LifeState? Life { get; init; }
    public SkillProgress Skills { get; init; }
    public InvitationHistory Invitations { get; init; }
    public PictureState Pictures { get; init; }
    public AlbumState Album { get; init; }
    public ArtworkCatalog Catalog { get; init; } = ArtworkCatalog.Empty;
    public DraftReference? Draft { get; init; }
    public BedState Bed { get; init; }
    public PromptState Prompts { get; init; }
    public double Fatigue { get; init; }
    public OrchardState Orchard { get; init; } = OrchardState.Initial;
    public GardenState Garden { get; init; } = GardenState.Initial;
    public CanPlacement Can { get; init; }
    public MeadowChoice Transfer { get; init; }
    public bool HouseSeen { get; init; }
    public RouteSnapshot Route { get; init; } = RouteSnapshot.Initial;
    public double ActiveSeconds { get; init; }
    public AudioLevels Audio { get; init; } = AudioLevels.Defaults;

    public static WorldSnapshot New(Guid profileId)
    {
        if (profileId == Guid.Empty) throw new ArgumentException("Missing profile id.", nameof(profileId));
        return new(CurrentVersion, 0, profileId, 0, SessionStart.New(), MeadowMode.Greeting,
            default, null, new(2.2f, 1.2f), new Pantry().Capture(),
            new(Rules.Cup.Portions, null), MeadowChoice.None, false, false);
    }

    public bool IsValid() => Revision is >= 0 and < long.MaxValue &&
        ProfileId != Guid.Empty && DaysLived >= 0 && (Version == CurrentVersion
            ? Life == null && Pet == SessionStart.New()
            : Version == GenerationVersion && Route != null && Life != null && Life.Valid(this)) &&
        double.IsFinite(ActiveSeconds) && ActiveSeconds >= 0 && Route is { Valid: true } &&
        (Version == GenerationVersion || (Route.Visits < 128 && Route.Target.Place != Location.Grove)) &&
        Catalog is { Valid: true } && Album.Valid(this) && Pictures.Valid(this) && Skills.Valid && Invitations.Valid(ActiveSeconds) &&
        (Draft == null || Draft.Id != Guid.Empty && !Catalog.Originals.Contains(Draft.Id) && (!Draft.AtEasel ||
            Mode == MeadowMode.Explore && !Route.InTransit && Route.Origin.Place == Location.Studio)) &&
        Fatigue is >= 0 and <= Energy.Limit &&
        Prompts.Valid(ActiveSeconds, Drank, Ate) && Bed.Valid(this) &&
        (Mode != MeadowMode.Greeting || !HouseSeen && Route == RouteSnapshot.Initial) &&
        (Route.InTransit ? Mode == MeadowMode.Explore && Cup.Position == null && Choice == MeadowChoice.None
            : Transfer == MeadowChoice.None) &&
        Audio is { Master.Percent: >= 0 and <= 100, Leaf.Percent: >= 0 and <= 100,
            Effects.Percent: >= 0 and <= 100, Ambience.Percent: >= 0 and <= 100 } &&
        Position.Walkable(Route.Origin) && Trail is not { Valid: false } && Ball.Inside(0.43f) &&
        Cup.Valid && Orchard.Valid() && Garden.Valid() && Can.Valid() && (!Can.Selected || Can.Site == CanHome.SiteOf(Route.Origin) &&
            Choice == MeadowChoice.None && Transfer == MeadowChoice.None) && Enum.IsDefined(Mode) &&
        (!Cup.AtSink || Route.Visited(new(Location.Kitchen))) && ValidFood();

    internal bool ValidFood()
    {
        var selected = Route.InTransit ? Transfer : Choice;
        if (Basket == null || Basket.Reserved != null || !Enum.IsDefined(selected)) return false;
        Pantry pantry;
        try { pantry = Pantry.Restore(Basket); }
        catch (ArgumentException) { return false; }
        int count = 0;
        foreach (var fruit in pantry.Outside)
        {
            if (Version == CurrentVersion && fruit.Place == Location.Grove) return false;
            if (fruit.Use != FruitUse.Free || fruit.Position is not { } p || !p.Inside(0.24f)) return false;
            if (fruit.Place == Route.Origin.Place) count++;
        }
        if (selected == MeadowChoice.None) return true;
        if (Mode != MeadowMode.Explore) return false;
        if (FruitSelection.Loose(selected)) return count > selected - MeadowChoice.Loose1;
        var home = Route.Visited(new(Location.Kitchen)) ? Location.Kitchen : Location.Meadow;
        if (selected == MeadowChoice.Cup)
            return Route.InTransit ? Cup.Portions > 0 && !Cup.AtSink :
                Cup.Position.HasValue || Route.Origin.Place == (Cup.Portions == 0 ? Location.Kitchen : home);
        bool tray = Route.Origin.Place == Location.Bedroom && (Route.InTransit || Bed.Tray.Open);
        if (Route.Origin.Spring || !tray && !PileView.AvailableAt(Route.Origin.Place, home == Location.Kitchen)) return false;
        var kind = FruitSelection.Kind(selected);
        return pantry.Count(kind) > (kind == FruitKind.Apple ? selected - MeadowChoice.Seat1 : 0);
    }
}
