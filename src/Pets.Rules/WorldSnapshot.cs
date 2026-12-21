using System;

namespace Pets.Rules;

public enum MeadowMode { Greeting, Explore, Close }
public enum MeadowChoice { None, Cup, Seat1, Seat2, Seat3, Loose1, Loose2, Loose3 }

public readonly record struct MeadowPoint(float X, float Z)
{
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

public readonly record struct CupSnapshot(int Portions, MeadowPoint? Position, double RefillElapsed)
{
    internal bool Valid => Portions == 0
        ? Position == null && RefillElapsed >= 0 && RefillElapsed < Cup.FillSeconds
        : Portions is > 0 and <= Cup.Portions && RefillElapsed == 0 && (Position?.Inside(0.38f) ?? true);
}

public sealed record WorldSnapshot(int Version, long Revision, Guid ProfileId, int DaysLived,
    SessionStart Pet, MeadowMode Mode, MeadowPoint Position, TrailSnapshot? Trail, MeadowPoint Ball,
    BasketSnapshot Basket, CupSnapshot Cup, MeadowChoice Choice, bool Ate, bool Drank)
{
    public const int CurrentVersion = 5;
    public bool HouseSeen { get; init; }
    public RouteSnapshot Route { get; init; } = RouteSnapshot.Initial;
    public double ActiveSeconds { get; init; }
    public AudioLevels Audio { get; init; } = AudioLevels.Defaults;

    public static WorldSnapshot New(Guid profileId)
    {
        if (profileId == Guid.Empty) throw new ArgumentException("Missing profile id.", nameof(profileId));
        var full = new AppleSeat(Rules.Basket.Portions, 0);
        return new(CurrentVersion, 0, profileId, 0, SessionStart.New(), MeadowMode.Greeting,
            default, null, new(2.2f, 1.2f), new(full, full, full, null, null, null),
            new(Rules.Cup.Portions, null, 0), MeadowChoice.None, false, false);
    }

    public bool IsValid() => Version == CurrentVersion && Revision is >= 0 and < long.MaxValue &&
        ProfileId != Guid.Empty && DaysLived >= 0 && Pet == SessionStart.New() &&
        double.IsFinite(ActiveSeconds) && ActiveSeconds >= 0 && Route is { Valid: true } &&
        (Mode != MeadowMode.Greeting || !HouseSeen && Route == RouteSnapshot.Initial) &&
        (!Route.InTransit || Mode == MeadowMode.Explore && Choice == MeadowChoice.None) &&
        Audio is { Master.Percent: >= 0 and <= 100, Leaf.Percent: >= 0 and <= 100,
            Effects.Percent: >= 0 and <= 100, Ambience.Percent: >= 0 and <= 100 } &&
        Position.Inside() && Trail is not { Valid: false } && Ball.Inside(0.43f) &&
        Basket.Valid && Cup.Valid && Enum.IsDefined(Mode) &&
        (Choice == MeadowChoice.None || Mode == MeadowMode.Explore &&
            (Choice == MeadowChoice.Cup ? Cup.Portions > 0 : Basket.Has(Choice)));
}
