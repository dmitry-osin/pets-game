using Godot;
using Pets.Rules;
using System;

namespace Pets;

public partial class TravelDirector : Node
{
    [Signal] public delegate void StoppedEventHandler(Location location, bool spring, bool firstVisit);

    internal event Action? Changed;
    private WorldRoute _route = new();
    internal RouteSnapshot State => _route.State;
    public Location Current => State.Origin.Place;
    public Location Target => State.Target.Place;
    public bool AtSpring => State.Origin.Spring;
    public bool InTransit => State.InTransit;
    public bool CanReturn => !InTransit && !State.ReturnPath.IsEmpty;

    // Tickets are process-local and never recycled when the launcher replaces the stage.
    private static long _nextTicket;
    private long _pending;

    public long Confirm(Location target, TravelSource source) => Begin(new(target), source);
    public long ConfirmSpring(Location side, TravelSource source) => Begin(new(side, true), source);
    public long ReturnStep() => CanReturn ? Begin(State.ReturnPath[^1], TravelSource.Return) : 0;

    private long Begin(RoutePoint target, TravelSource source)
    {
        if (!IsInsideTree() || !CanProcess()) return 0;
        var world = GetParent<WorldStage>();
        bool starting = !InTransit;
        if (starting && !world.Pointer.CanProcess()) return 0;
        if (!_route.Confirm(target, source)) return 0;
        _pending = ++_nextTicket;
        if (starting) world.BeginTravel();
        Changed?.Invoke();
        return _pending;
    }

    public bool Arrive(long trip)
    {
        if (trip == 0 || trip != _pending || !IsInsideTree() || !CanProcess()) return false;
        _pending = 0;
        GetParent<WorldStage>().EndTravel();
        return StopAtTarget();
    }

    // Only a continued world resolves an interrupted trip. A pause keeps the live ticket.
    internal void Restore(RouteSnapshot saved)
    {
        _route = new(saved);
        if (InTransit) StopAtTarget();
    }

    private bool StopAtTarget()
    {
        if (!_route.Arrive(out bool firstVisit)) return false;
        EmitSignal(SignalName.Stopped, (int)Current, AtSpring, firstVisit);
        Changed?.Invoke();
        return true;
    }
}
