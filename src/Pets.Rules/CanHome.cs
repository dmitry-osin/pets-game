using System;

namespace Pets.Rules;

public enum GardenSite { Outside, Pots, Orchard, Spring }

// Outside is the unissued state. Once issued, a can left behind belongs to the spring.
public readonly record struct CanPlacement(GardenSite Site, int Portions, bool Docked = false,
    bool Introduced = false, bool Invite = false, MeadowPoint? Position = null, bool Selected = false)
{
    internal bool Valid() => Site == GardenSite.Outside ? this == default :
        Enum.IsDefined(Site) && Portions is >= 0 and <= WaterFill.Capacity &&
        (Site == GardenSite.Spring || Portions > 0 && !Docked) &&
        (!Invite || !Introduced && Portions == 0) &&
        (Position is not { } p || !Docked && p.Inside(.5f));
}

public sealed class CanHome
{
    private GardenSite _here;
    public CanPlacement State { get; private set; }
    public bool AtBankFromSide => State.Site == GardenSite.Spring && _here is GardenSite.Pots or GardenSite.Orchard;

    public static GardenSite SiteOf(RoutePoint point) => point.Spring ? GardenSite.Spring : point.Place switch
    {
        Location.Pots => GardenSite.Pots,
        Location.Orchard => GardenSite.Orchard,
        _ => GardenSite.Outside
    };

    public void Restore(CanPlacement state, RoutePoint origin)
    {
        if (!state.Valid()) throw new ArgumentException("Invalid can placement.", nameof(state));
        State = state;
        _here = SiteOf(origin);
    }

    public CanPlacement Visit(GardenSite site, bool stopped)
    {
        if (!stopped) return State;
        if (State.Site == GardenSite.Outside)
        {
            if (site != GardenSite.Outside) State = new(site, WaterFill.Capacity);
        }
        else if (site != _here)
        {
            if (site == GardenSite.Outside)
                State = State with { Site = GardenSite.Spring, Docked = false, Selected = false, Position = null };
            else if (_here == State.Site && State.Portions > 0)
                State = State with { Site = site, Docked = false, Position = null };
            else if (site != GardenSite.Spring)
                State = State with { Selected = false };
        }
        _here = site;
        return State;
    }

    public void Dock(bool docked)
    {
        if (_here != GardenSite.Spring || State.Site != _here) return;
        State = State with { Docked = docked, Position = null, Selected = false };
    }

    public void Select(bool selected) => State = State with { Selected = selected && State.Site == _here && _here != GardenSite.Outside };

    public bool BringToPots(MeadowPoint position)
    {
        if (_here != GardenSite.Pots || State.Portions == 0 || !position.Inside(.5f)) return false;
        State = State with { Site = _here, Position = position, Docked = false, Selected = false };
        return true;
    }

    public void Place(MeadowPoint position)
    {
        if (State.Site != _here || _here == GardenSite.Outside || !position.Inside(.5f)) return;
        State = State with { Docked = false, Position = position, Selected = false };
    }

    public void Fill(int portions)
    {
        if (!State.Docked || _here != GardenSite.Spring || portions <= State.Portions || portions > WaterFill.Capacity) return;
        State = State with { Portions = portions, Invite = false };
    }

    public bool Spend()
    {
        if (_here != State.Site || _here is not (GardenSite.Pots or GardenSite.Orchard) || State.Portions == 0) return false;
        State = State.Portions == 1
            ? new(GardenSite.Spring, 0, Introduced:State.Introduced, Invite:!State.Introduced)
            : State with { Portions = State.Portions - 1 };
        return true;
    }

    public void Invited()
    {
        if (State.Invite) State = State with { Invite = false, Introduced = true };
    }
}
