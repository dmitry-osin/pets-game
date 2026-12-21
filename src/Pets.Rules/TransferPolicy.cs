using System;

namespace Pets.Rules;

public enum ItemKind { Fruit, Berry, Cup, WateringCan, Ball, Brush, Seeds, Blanket, Bedside }
public enum TransferResult { Carry, ReturnHome, Stay }

public static class TransferPolicy
{
    public static TransferResult Resolve(ItemKind item, Location target, int portions) =>
        Resolve(item, new RoutePoint(target), portions);

    public static TransferResult Resolve(ItemKind item, RoutePoint target, int portions)
    {
        if (!target.Valid) throw new ArgumentOutOfRangeException(nameof(target));
        return item switch
        {
            ItemKind.Cup or ItemKind.WateringCan when portions <= 0 => TransferResult.ReturnHome,
            ItemKind.WateringCan when target.Place is not (Location.Pots or Location.Orchard) => TransferResult.ReturnHome,
            ItemKind.Fruit or ItemKind.Berry or ItemKind.Cup or ItemKind.WateringCan => TransferResult.Carry,
            _ => TransferResult.Stay
        };
    }
}

// Until arrival the selection still refers to the source inventory, including on disk.
public sealed class TransferOrder(Location origin, MeadowChoice choice)
{
    private long _ticket;
    private Location _destination;
    private bool _delivered;
    public MeadowChoice Choice { get; } = choice;

    public void Confirm(long ticket, Location destination)
    {
        if (_delivered || ticket <= _ticket) return;
        _ticket = ticket;
        _destination = destination;
    }

    public LooseFruit? Commit(long ticket, Pantry stock)
    {
        if (_delivered || ticket == 0 || ticket != _ticket || Choice < MeadowChoice.Seat1) return null;
        _delivered = true;
        Guid id;
        if (!FruitSelection.Loose(Choice))
        {
            var kind = FruitSelection.Kind(Choice);
            if (!stock.Reserve(kind)) return null;
            id = stock.Take(kind, _destination);
        }
        else
        {
            id = SelectedFruit(stock);
            stock.Move(id, _destination);
        }
        foreach (var apple in stock.Outside)
            if (apple.Id == id) return apple;
        throw new InvalidOperationException("Transferred fruit is missing.");
    }

    private Guid SelectedFruit(Pantry stock)
    {
        int index = Choice - MeadowChoice.Loose1;
        foreach (var apple in stock.Outside)
            if (apple.Place == origin && index-- == 0) return apple.Id;
        throw new InvalidOperationException("Missing selection in the source location.");
    }
}
