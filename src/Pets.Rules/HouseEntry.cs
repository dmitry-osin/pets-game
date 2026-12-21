using System;

namespace Pets.Rules;

public readonly record struct EntryPath(Location? Address, bool Short)
{
    public bool ChooseRoom => Address is null;
}

public static class HouseEntry
{
    public static bool IsRoom(Location place) => place is Location.Bedroom or Location.Kitchen or Location.Studio;

    public static EntryPath Open(bool seen, Location? address)
    {
        if (address is { } place && !IsRoom(place)) throw new ArgumentOutOfRangeException(nameof(address));
        return new(address, seen);
    }
}
