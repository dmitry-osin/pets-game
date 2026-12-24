using System;
using System.Collections.Immutable;

namespace Pets.Rules;

public enum Location { Bedroom, Kitchen, Studio, Pots, Orchard, Meadow, Grove }
public enum TravelSource { Manual, Map, Hint, Return }

public readonly record struct RoutePoint(Location Place, bool Spring = false)
{
    internal bool Valid => Enum.IsDefined(Place) && (!Spring || Place is Location.Pots or Location.Orchard);
    internal int VisitBit => Spring ? 1 << 6 : Place == Location.Grove ? 1 << 7 : 1 << (int)Place;
}

public sealed record RouteSnapshot(RoutePoint Origin, RoutePoint Target, bool InTransit, int Visits,
    ImmutableArray<RoutePoint> ReturnPath)
{
    public static RouteSnapshot Initial { get; } = new(new(Location.Meadow), new(Location.Meadow),
        false, 1 << (int)Location.Meadow, []);

    public bool Visited(RoutePoint point) => point.Valid && (Visits & point.VisitBit) != 0;

    internal bool Valid
    {
        get
        {
            if ((Visits & ~0xff) != 0 || (!Visited(new(Location.Meadow)) && !Visited(new(Location.Grove))) || !Visited(Origin) ||
                !Target.Valid || (!InTransit && Origin != Target) || ReturnPath.IsDefault) return false;
            // Each return must actually move, including the first one after a reload.
            var next = Target;
            for (int i = ReturnPath.Length - 1; i >= 0; i--)
            {
                var previous = ReturnPath[i];
                if (!Visited(previous) || previous == next) return false;
                next = previous;
            }
            return true;
        }
    }

    // Save verification compares decoded snapshots by value, including the path.
    public bool Equals(RouteSnapshot? other) => ReferenceEquals(this, other) || other != null &&
        Origin == other.Origin && Target == other.Target && InTransit == other.InTransit &&
        Visits == other.Visits && ReturnPath.AsSpan().SequenceEqual(other.ReturnPath.AsSpan());

    public override int GetHashCode() => HashCode.Combine(Origin, Target, InTransit, Visits, ReturnPath.AsSpan().Length);
}

public sealed class WorldRoute
{
    public RouteSnapshot State { get; private set; }

    public WorldRoute(RouteSnapshot? saved = null) => State = saved ?? RouteSnapshot.Initial;

    public static int AddressCount(bool grove) => (int)(grove ? Location.Grove : Location.Meadow) + 1;

    public static Location Step(Location from, int direction, bool grove = true)
    {
        int count = AddressCount(grove);
        if ((uint)from >= count) throw new ArgumentOutOfRangeException(nameof(from));
        if (direction is not (-1 or 1)) throw new ArgumentOutOfRangeException(nameof(direction));
        return (Location)(((int)from + direction + count) % count);
    }

    // Both approaches share one spring visit, but keep the inventory of the arrival side.
    public static RoutePoint Page(RoutePoint from, int direction, bool grove = true)
    {
        var next = Step(from.Place, direction, grove);
        if (from.Spring) return new(direction < 0 ? Location.Pots : Location.Orchard);
        if ((from.Place, next) is (Location.Pots, Location.Orchard) or (Location.Orchard, Location.Pots))
            return new(from.Place, true);
        return new(next);
    }

    public bool Confirm(RoutePoint target, TravelSource source)
    {
        if (!target.Valid || target == State.Target) return false;
        var path = State.ReturnPath;
        switch (source)
        {
            case TravelSource.Manual or TravelSource.Map:
                path = [];
                break;
            case TravelSource.Hint when !State.InTransit:
                path = path.Add(State.Origin);
                break;
            case TravelSource.Return when !State.InTransit && !path.IsEmpty && target == path[^1]:
                path = path.RemoveAt(path.Length - 1);
                break;
            default:
                return false;
        }
        State = State with { Target = target, InTransit = true, ReturnPath = path };
        return true;
    }

    public bool Arrive(out bool firstVisit)
    {
        firstVisit = State.InTransit && !State.Visited(State.Target);
        if (!State.InTransit) return false;
        State = State with
        {
            Origin = State.Target,
            InTransit = false,
            Visits = State.Visits | State.Target.VisitBit
        };
        return true;
    }
}
