using System;
using System.Collections.Immutable;
using System.Linq;

namespace Pets.Rules;

public enum GrowthStage { Sprout, Young, Flower, Ripe, Picked }
public readonly record struct Harvest(FruitKind Kind, int Count);

public readonly record struct PotState(FruitKind? Kind, ImmutableArray<GrowthStage> Slots)
{
    internal static PotState Empty => new(null, []);
    internal static PotState New(FruitKind kind, GrowthStage stage)
    {
        var spec = FruitCatalog.Get(kind);
        if (spec.Plant == FruitPlant.Tree) throw new ArgumentOutOfRangeException(nameof(kind));
        return new(kind, [.. Enumerable.Repeat(stage, spec.Harvest)]);
    }

    internal bool Valid()
    {
        if (Slots.IsDefault) return false;
        if (Kind is not { } kind) return Slots.IsEmpty;
        if (!Enum.IsDefined(kind)) return false;
        var spec = FruitCatalog.Get(kind);
        if (spec.Plant == FruitPlant.Tree || Slots.Length != spec.Harvest) return false;
        var first = Slots[0];
        if (first is GrowthStage.Sprout or GrowthStage.Young)
            return (first != GrowthStage.Young || spec.Plant == FruitPlant.Pot) && Slots.All(s => s == first);
        return Slots.All(s => s is GrowthStage.Picked or GrowthStage.Flower or GrowthStage.Ripe);
    }

    public bool Equals(PotState other) => Kind == other.Kind && Slots.AsSpan().SequenceEqual(other.Slots.AsSpan());
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        foreach (var slot in Slots.AsSpan()) hash.Add(slot);
        return hash.ToHashCode();
    }
}

public readonly record struct GardenState(PotState First, PotState Second, PotState Third, PotState Fourth)
{
    public static GardenState Initial { get; } = new(PotState.New(FruitKind.Strawberry, GrowthStage.Ripe),
        PotState.Empty, PotState.Empty, PotState.Empty);

    public PotState At(int index) => index switch
    {
        0 => First, 1 => Second, 2 => Third, 3 => Fourth,
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    internal bool Valid() => First.Valid() && Second.Valid() && Third.Valid() && Fourth.Valid();
}

public sealed class Pot
{
    private readonly Pantry _stock;
    public PotState State { get; private set; }

    internal Pot(Pantry stock, PotState state) => (_stock, State) = (stock, state);

    public Harvest Plant(FruitKind kind)
    {
        var next = PotState.New(kind, GrowthStage.Sprout);
        var harvest = new Harvest(State.Kind ?? kind, State.Slots.Count(s => s == GrowthStage.Ripe));
        if (harvest.Count > 0) _stock.Store(harvest.Kind, harvest.Count);
        State = next;
        Remaining = 0;
        return harvest;
    }

    public Guid Pick(int slot)
    {
        if ((uint)slot >= State.Slots.Length || State.Slots[slot] != GrowthStage.Ripe) return Guid.Empty;
        var id = _stock.Harvest(State.Kind!.Value, Location.Pots);
        State = State with { Slots = State.Slots.SetItem(slot, GrowthStage.Picked) };
        return id;
    }

    public const double Duration = 2.4;
    public double Remaining { get; internal set; }

    internal WaterResult Grow()
    {
        var slots = State.Slots;
        var next = slots.ToBuilder();
        bool fruit = FruitCatalog.Get(State.Kind!.Value).Plant == FruitPlant.Pot;
        for (int i = 0; i < slots.Length; i++)
            next[i] = slots[i] switch
            {
                GrowthStage.Sprout when fruit => GrowthStage.Young,
                GrowthStage.Ripe or GrowthStage.Flower => GrowthStage.Ripe,
                _ => GrowthStage.Flower
            };
        Remaining = Duration;
        var updated = State with { Slots = next.MoveToImmutable() };
        if (updated == State) return WaterResult.Refresh;
        State = updated;
        return WaterResult.Growth;
    }
}
