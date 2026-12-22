using System;

namespace Pets.Rules;

// The three wall references remain stable until an explicit confirmation.
public readonly record struct PictureState(Guid? Bedroom, Guid? Kitchen, Guid? Studio,
    Guid? Candidate = null, Location? Room = null, bool FromStudio = false, Location? Editing = null)
{
    public Guid? In(Location room) => room switch
    {
        Location.Bedroom => Bedroom,
        Location.Kitchen => Kitchen,
        Location.Studio => Studio,
        _ => null
    };

    public int Count(Guid id) => (Bedroom==id ? 1 : 0)+(Kitchen==id ? 1 : 0)+(Studio==id ? 1 : 0);

    internal bool Valid(WorldSnapshot world)
    {
        bool Original(Guid? id) => id == null || world.Catalog.Originals.Contains(id.Value);
        if (!Original(Bedroom) || !Original(Kitchen) || !Original(Studio)) return false;
        if (Editing is Location target && (!HouseEntry.IsRoom(target) || !world.Album.Open ||
            world.Route.Origin.Place != target || FromStudio)) return false;
        if (Candidate == null) return Room == null && !FromStudio;
        return world.Album is {Open:true, Pages:true} && Candidate == world.Album.Anchor &&
            (!FromStudio || world.Route.Origin.Place == Location.Studio) &&
            (Room == null || HouseEntry.IsRoom(Room.Value));
    }
}

public sealed class RoomPictures(PictureState state = default)
{
    public PictureState State { get; private set; } = state;

    public void Edit(Location? room) => State = State with { Editing=room };

    public void Begin(Guid art, bool fromStudio=false)
    {
        if (art==Guid.Empty) throw new ArgumentException("Missing drawing.",nameof(art));
        State = State with { Candidate=art, Room=null, FromStudio=fromStudio };
    }

    public void Preview(Location room, Guid art)
    {
        if (!HouseEntry.IsRoom(room) || art==Guid.Empty) throw new ArgumentException("Invalid placement.");
        State = State with { Candidate=art, Room=room };
    }

    public void Overview() => State = State with { Room=null };

    public bool Confirm()
    {
        if (State.Room is not Location room || State.Candidate is not Guid id) return false;
        Assign(room,id);
        Cancel();
        return true;
    }

    public void Cancel() => State = State with { Candidate=null, Room=null, FromStudio=false };
    public void Remove(Location room) => Assign(room,null);

    private void Assign(Location room, Guid? id) => State = room switch
    {
        Location.Bedroom => State with { Bedroom=id },
        Location.Kitchen => State with { Kitchen=id },
        Location.Studio => State with { Studio=id },
        _ => throw new ArgumentOutOfRangeException(nameof(room))
    };
}
