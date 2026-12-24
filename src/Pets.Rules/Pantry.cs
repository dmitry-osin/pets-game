using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;

namespace Pets.Rules;

public enum FruitUse { Free, Selected, Carried, AtMouth, InAction }

public readonly record struct LooseFruit(Guid Id, FruitKind Kind, Location Place, FruitUse Use,
    int Remaining, bool Peeled, MeadowPoint? Position);

public sealed record PantrySnapshot(ImmutableArray<string> Counts, ImmutableArray<LooseFruit> Outside,
    FruitKind? Reserved)
{
    public bool Equals(PantrySnapshot? other) => other != null && Reserved == other.Reserved &&
        Counts.AsSpan().SequenceEqual(other.Counts.AsSpan()) && Outside.AsSpan().SequenceEqual(other.Outside.AsSpan());

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Reserved);
        foreach (var count in Counts) hash.Add(count);
        foreach (var fruit in Outside) hash.Add(fruit);
        return hash.ToHashCode();
    }
}

public sealed class Pantry
{
    private readonly BigInteger[] _stock = new BigInteger[Enum.GetValues<FruitKind>().Length];
    // Order is the arrival order in each location, including temporarily protected fruit.
    private readonly List<LooseFruit> _outside = new(46);
    public IReadOnlyList<LooseFruit> Outside { get; }
    public FruitKind? Reserved { get; private set; }

    public Pantry()
    {
        _stock[(int)FruitKind.Apple] = 3;
        Outside = _outside.AsReadOnly();
    }

    public BigInteger Count(FruitKind kind) => _stock[(int)kind];

    public void Store(FruitKind kind, BigInteger amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        _stock[(int)kind] += amount;
    }

    public bool Reserve(FruitKind kind)
    {
        if (Count(kind).IsZero) return false;
        Reserved = kind;
        return true;
    }

    public void CancelReservation() => Reserved = null;

    // Guid.Empty means no new fruit appeared outside.
    public Guid Take(FruitKind kind, Location place)
    {
        if (Reserved != kind) return Guid.Empty;
        var id = Add(kind, place, FruitUse.Selected, null);
        _stock[(int)kind]--;
        Reserved = null;
        return id;
    }

    public Guid Harvest(FruitKind kind, Location place, MeadowPoint? position = null) =>
        Add(kind, place, FruitUse.Free, position);

    private Guid Add(FruitKind kind, Location place, FruitUse use, MeadowPoint? position)
    {
        ValidatePlacement(place, position);
        var fruit = new LooseFruit(Guid.NewGuid(), kind, place, use, FruitCatalog.Get(kind).Bites, false, position);
        _outside.Add(fruit);
        return EnforceLimit(place) == fruit.Id ? Guid.Empty : fruit.Id;
    }

    public bool Return(Guid fruit)
    {
        int i = Index(fruit);
        if (i < 0) return false;
        _stock[(int)_outside[i].Kind]++;
        _outside.RemoveAt(i);
        return true;
    }

    public void Protect(Guid fruit, FruitUse use)
    {
        if (use == FruitUse.Free || !Enum.IsDefined(use)) throw new ArgumentOutOfRangeException(nameof(use));
        int i = Require(fruit);
        _outside[i] = _outside[i] with { Use = use };
    }

    public Guid? Move(Guid fruit, Location place) =>
        PlaceFruit(fruit, place, FruitUse.Carried, null);

    public Guid? Settle(Guid fruit, Location place, MeadowPoint? position = null) =>
        PlaceFruit(fruit, place, FruitUse.Free, position);

    private Guid? PlaceFruit(Guid fruit, Location place, FruitUse use, MeadowPoint? position)
    {
        ValidatePlacement(place, position);
        int i = Require(fruit);
        var previous = _outside[i];
        if (previous.Place == place) position ??= previous.Position;
        var next = previous with { Place = place, Use = use, Position = position };
        if (previous.Place == place) _outside[i] = next;
        else
        {
            _outside.RemoveAt(i);
            _outside.Add(next);
        }
        return EnforceLimit(place);
    }

    private static void ValidatePlacement(Location place, MeadowPoint? position)
    {
        if (!Enum.IsDefined(place)) throw new ArgumentOutOfRangeException(nameof(place));
        if (position is { } p && (!float.IsFinite(p.X) || !float.IsFinite(p.Z)))
            throw new ArgumentOutOfRangeException(nameof(position));
    }

    public static int Limit(Location place) => place switch
    {
        Location.Bedroom or Location.Studio => 3,
        Location.Kitchen or Location.Meadow or Location.Grove => 6,
        Location.Pots => 8,
        Location.Orchard => 14,
        _ => throw new ArgumentOutOfRangeException(nameof(place))
    };

    private Guid? Overflow(Location place)
    {
        Guid? oldestFree = null;
        int count = 0;
        foreach (var item in _outside)
        {
            if (item.Place != place) continue;
            count++;
            if (item.Use == FruitUse.Free) oldestFree ??= item.Id;
        }
        // A protected excess can only be resolved on release.
        return count > Limit(place) ? oldestFree : null;
    }

    private Guid? EnforceLimit(Location place)
    {
        var excess = Overflow(place);
        if (excess.HasValue) Return(excess.Value);
        return excess;
    }

    public void Peel(Guid fruit)
    {
        int i = Require(fruit);
        var item = _outside[i];
        if (FruitCatalog.Get(item.Kind).NeedsPeeling) _outside[i] = item with { Peeled = true };
    }

    public int Bite(Guid fruit)
    {
        int i = Require(fruit);
        var item = _outside[i];
        int left = item.Remaining - 1;
        if (left == 0) _outside.RemoveAt(i);
        else _outside[i] = item with { Remaining = left, Peeled = FruitCatalog.Get(item.Kind).NeedsPeeling };
        return left;
    }

    private int Index(Guid id)
    {
        for (int i = 0; i < _outside.Count; i++)
            if (_outside[i].Id == id) return i;
        return -1;
    }

    private int Require(Guid id)
    {
        int i = Index(id);
        if (i < 0) throw new InvalidOperationException("Fruit must be outside the basket.");
        return i;
    }

    // A snapshot resumes airborne fruit on the ground, without replaying the harvest.
    public PantrySnapshot CaptureAtRest()
    {
        var state = Capture();
        ImmutableArray<LooseFruit>.Builder? fruit = null;
        for (int i=0;i<state.Outside.Length;i++)
        {
            if (state.Outside[i].Use!=FruitUse.InAction) continue;
            fruit ??= state.Outside.ToBuilder();
            fruit[i] = fruit[i] with { Use=FruitUse.Free };
        }
        return fruit==null ? state : state with { Outside=fruit.MoveToImmutable() };
    }

    public PantrySnapshot Capture() => new(
        ImmutableArray.Create(Array.ConvertAll(_stock, n => n.ToString(CultureInfo.InvariantCulture))),
        [.. _outside], Reserved);

    public static Pantry Restore(PantrySnapshot state)
    {
        var pantry = new Pantry { Reserved = state.Reserved };
        if (state.Counts.IsDefault || state.Counts.Length != pantry._stock.Length || state.Outside.IsDefault)
            throw new ArgumentException("Incomplete pantry.", nameof(state));
        for (int i = 0; i < pantry._stock.Length; i++)
        {
            var digits = state.Counts[i];
            if (!BigInteger.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ||
                value.ToString(CultureInfo.InvariantCulture) != digits)
                throw new ArgumentException("Invalid stock count.", nameof(state));
            pantry._stock[i] = value;
        }
        if (state.Reserved is { } kind && (!Enum.IsDefined(kind) || pantry.Count(kind).IsZero))
            throw new ArgumentException("Missing reserved fruit.", nameof(state));

        var ids = new HashSet<Guid>();
        foreach (var item in state.Outside)
        {
            ValidatePlacement(item.Place, item.Position);
            var spec = FruitCatalog.Get(item.Kind);
            if (item.Id == Guid.Empty || !ids.Add(item.Id) || !Enum.IsDefined(item.Use) ||
                item.Remaining < 1 || item.Remaining > spec.Bites ||
                (item.Peeled && !spec.NeedsPeeling) ||
                (!item.Peeled && spec.NeedsPeeling && item.Remaining < spec.Bites))
                throw new ArgumentException("Invalid loose fruit.", nameof(state));
            pantry._outside.Add(item);
        }
        foreach (var place in Enum.GetValues<Location>())
            if (pantry.Overflow(place).HasValue)
                throw new ArgumentException("Unresolved loose fruit overflow.", nameof(state));
        return pantry;
    }
}
