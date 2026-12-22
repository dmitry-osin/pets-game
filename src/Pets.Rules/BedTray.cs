using System;

namespace Pets.Rules;

public enum TraySource { Basket, Loose, Tree, Pot, Magic }
public readonly record struct TrayOffer(TraySource Source, FruitKind Kind, int Remaining,
    bool Peeled = false, Guid Id = default, int Slot = -1, int Pot = -1);

public readonly record struct TrayState(bool Open, int Water, int Apple)
{
    internal bool Valid(BedState bed) => Open
        ? bed.InBed && !bed.Covered && Water is >= 0 and <= Cup.Portions &&
          Apple >= 0 && Apple <= FruitCatalog.Get(FruitKind.Apple).Bites
        : this == default;
}

// The offer is a view of the current inventory, never a second inventory.
public sealed class BedTray
{
    private static readonly FruitKind[] Kinds = Enum.GetValues<FruitKind>();
    private int _apple;
    public Cup Water { get; private set; } = new();
    public bool IsOpen { get; private set; }
    public TrayState State => IsOpen ? new(true,Water.Remaining,_apple) : default;

    public void Restore(TrayState state)
    {
        IsOpen = state.Open;
        Water = new();
        if (state.Water > 0) Water = Cup.Restore(new(state.Water,null));
        _apple = state.Apple;
    }

    public TrayOffer Open(WorldSnapshot state)
    {
        IsOpen = true;
        return Offer(state.Basket, state.Orchard, state.Garden);
    }

    public TrayOffer Offer(PantrySnapshot basket, OrchardState orchard, GardenState garden)
    {
        foreach (var kind in Kinds)
            if (basket.Counts[(int)kind] != "0")
                return new(TraySource.Basket,kind,FruitCatalog.Get(kind).Bites);
        foreach (var item in basket.Outside)
            if (item.Use == FruitUse.Free)
                return new(TraySource.Loose,item.Kind,item.Remaining,item.Peeled,item.Id);
        int slot = orchard.Apples.IndexOf(0);
        if (slot >= 0) return Ripe(FruitKind.Apple,slot);
        slot = orchard.Pears.IndexOf(0);
        if (slot >= 0) return Ripe(FruitKind.Pear,slot);
        for (int i=0; i<4; i++)
        {
            var pot = garden.At(i);
            slot = pot.Slots.IndexOf(GrowthStage.Ripe);
            if (slot >= 0 && pot.Kind is { } fruit)
                return new(TraySource.Pot,fruit,FruitCatalog.Get(fruit).Bites,Slot:slot,Pot:i);
        }
        return new(TraySource.Magic,FruitKind.Apple,AppleLeft);
    }

    private static TrayOffer Ripe(FruitKind kind, int slot) =>
        new(TraySource.Tree,kind,FruitCatalog.Get(kind).Bites,Slot:slot);

    private int AppleLeft => _apple > 0 ? _apple : FruitCatalog.Get(FruitKind.Apple).Bites;

    public int BiteApple()
    {
        if (!IsOpen) throw new InvalidOperationException("No bedside apple.");
        return _apple = AppleLeft - 1;
    }

    public void Refill()
    {
        if (IsOpen && !Water.Available) Water.Fill(Cup.Portions);
    }

    public void Close() => Restore(default);
}
