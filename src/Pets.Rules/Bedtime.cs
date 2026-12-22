namespace Pets.Rules;

public enum BedResult { None, NeedTable, SleepRequested }

public readonly record struct BedState(bool LampOn = false, bool InBed = false, bool Selected = false, bool Covered = false, TrayState Tray = default)
{
    internal bool Valid(WorldSnapshot world) =>
        Tray.Valid(this) && (!InBed || world.Mode == MeadowMode.Explore && !world.Route.InTransit &&
            world.Route.Origin.Place == Location.Bedroom) &&
        (!Selected || InBed && !Covered && world.Choice == MeadowChoice.None) &&
        (!Covered || InBed && world.Ate && world.Drank);
}

public sealed class Bedtime(BedState saved = default)
{
    public BedState State { get; private set; } = saved;

    public void Enter() => State = State with { InBed = true };
    public void Leave() => State = new(State.LampOn);
    public void ToggleLight() => State = State with { LampOn = !State.LampOn };
    public void Evening() => State = State with { LampOn = true };
    public void Morning() => State = default;

    public void Select()
    {
        if (State.InBed && !State.Covered) State = State with { Selected = !State.Selected };
    }

    public void Cancel() => State = State with { Selected = false };

    public BedResult Release(bool onPet, bool fed, bool drank)
    {
        if (onPet) return Cover(fed, drank);
        Cancel();
        return BedResult.None;
    }

    public BedResult Cover(bool fed, bool drank)
    {
        if (!State.InBed || State.Covered) return BedResult.None;
        Cancel();
        if (!fed || !drank) return BedResult.NeedTable;
        State = State with { Covered = true };
        return BedResult.SleepRequested;
    }
}
