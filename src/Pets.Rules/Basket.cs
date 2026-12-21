using System;
using System.Collections.Generic;

namespace Pets.Rules;

public sealed record Apple(int Id, int Remaining, int Order);

public sealed class Basket
{
    public const int Portions = 4;
    private readonly Apple?[] _slots;
    private readonly int[] _generation = new int[3];
    private readonly List<Apple> _outside = new(3);
    private int _lastId = 3;
    private int _order;

    public static Basket Restore(BasketSnapshot state)
    {
        if (!state.Valid) throw new ArgumentException("Invalid basket.", nameof(state));
        var basket = new Basket(state.First.Portions, state.Second.Portions, state.Third.Portions);
        for (int i = 0; i < basket._slots.Length; i++)
            if (basket._slots[i]!.Remaining == 0) basket._slots[i] = null;
        foreach (var apple in new[] { state.Oldest, state.Next, state.Last })
            if (apple.HasValue)
                basket._outside.Add(new(++basket._lastId, apple.Value.Portions, ++basket._order));
        return basket;
    }

    public Basket(int first = Portions, int second = Portions, int third = Portions)
    {
        _slots = [new(1, first, 0), new(2, second, 0), new(3, third, 0)];
    }

    public IReadOnlyList<Apple> Outside => _outside;
    public int? Selected { get; private set; }
    public int? ProtectedId { get; set; }
    public Apple? At(int slot) => _slots[slot];
    public int Generation(int slot) => _generation[slot];

    public void Select(int slot)
    {
        if (_slots[slot] != null)
            Selected = slot;
    }

    public void Cancel() => Selected = null;

    public Apple Take()
    {
        if (Selected is not int slot || _slots[slot] is not Apple fruit)
            throw new InvalidOperationException("Select an occupied place first.");

        var returning = _outside.Count == 3 ? OldestFree() : null;
        if (returning != null)
            _outside.Remove(returning);
        _slots[slot] = returning;
        _generation[slot]++;
        Selected = null;
        var taken = fruit with { Order = ++_order };
        _outside.Add(taken);
        return taken;
    }

    // Removing a fruit preserves the order of the other stays.
    private Apple OldestFree()
    {
        Apple? first = null;
        foreach (var apple in _outside)
        {
            if (apple.Id == ProtectedId)
                continue;
            if (apple.Remaining == Portions)
                return apple;
            first ??= apple;
        }
        return first ?? throw new InvalidOperationException("No free apple.");
    }

    public int Bite(int appleId)
    {
        int index = _outside.FindIndex(a => a.Id == appleId);
        if (index < 0)
            throw new InvalidOperationException("Only a fruit outside the basket can be eaten.");
        var apple = _outside[index];
        int remaining = apple.Remaining - 1;
        if (remaining > 0)
            _outside[index] = apple with { Remaining = remaining };
        else
        {
            _outside.RemoveAt(index);
            if (ProtectedId == appleId)
                ProtectedId = null;
        }
        return remaining;
    }

    public bool Refill(int slot, int generation)
    {
        if (_generation[slot] != generation || _slots[slot] != null)
            return false;
        _slots[slot] = new(++_lastId, Portions, 0);
        return true;
    }
}
