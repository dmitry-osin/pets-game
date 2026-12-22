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
    private SceneResidency Residency => _world.Layout.Residency;
    private WorldStage _world = null!;
    private LeafTravel _leaf = null!;
    private int _goal, _leg, _side;
    private Vector3[] _points = [];
    private Vector3 _front;
    private int _next;
    private float _start, _length, _covered, _speed;
    internal bool Steering { get; set; }
    public bool Moving { get; private set; }
    public float Progress => _length > 0 ? Mathf.Min(1, _covered / _length) : 0;

    public override void _Ready()
    {
        _world = GetParent<WorldStage>();
        _leaf = _world.GetNode<LeafTravel>("Target/Travel");
        SetPhysicsProcess(false);
    }

    // Keep an unwrapped destination. Six quick steps still mean one complete
    // circuit even when the final address is the place we started from.
    private bool _bankLeg;

    internal bool FollowSpring { get; set; }
    internal Location? SuggestedExit { get; set; }

    internal void TakePath(Location side)
    {
        int direction = side==Location.Pots ? -1 : 1;
        if (SuggestedExit!=side) { Page(direction); return; }
        var target = new RoutePoint(side);
        var source = CanReturn && State.ReturnPath[^1]==target ? TravelSource.Return : TravelSource.Hint;
        if (Begin(target,source,guided:true)!=0) StartBank(direction,direction<0 ? 4 : 5);
    }
    internal event Action<TravelSource>? Departing;

    internal void Guide(RoutePoint target)
    {
        if (target==State.Origin || InTransit) return;
        if (target.Spring && Current==target.Place) ApproachSpring(TravelSource.Hint);
        else if (HouseEntry.IsRoom(target.Place)) _world.House.OpenRoom(target.Place,TravelSource.Hint);
        else _world.Map.Guide(target);
    }

    internal void ApproachSpring(TravelSource source)
    {
        if (InTransit || AtSpring || Current is not (Location.Pots or Location.Orchard)) return;
        if (ConfirmSpring(Current, source) == 0) return;
        int direction = Current == Location.Pots ? 1 : -1;
        StartBank(direction, direction > 0 ? 5 : 4);
    }

    private void StartBank(int direction, int leg)
    {
        Moving = _bankLeg = true;
        _speed = 0;
        _front = _leaf.Front + _world.Layout.Origin;
        _leaf.BeginCrossing();
        _goal = leg;
        Plan(leg, direction);
        SetPhysicsProcess(true);
    }

    public long Page(int direction)
    {
        if (_world.Layout.Direct || direction is not (-1 or 1)) return 0;
        if (_bankLeg) return 0;
        if (AtSpring && !InTransit)
        {
            long exit = Confirm(direction < 0 ? Location.Pots : Location.Orchard, TravelSource.Manual);
            if (exit != 0) StartBank(direction, direction < 0 ? 4 : 5);
            return exit;
        }
        long ticket = Confirm(WorldRoute.Step(Target, direction), TravelSource.Manual);
        if (ticket == 0) return 0;
        if (!Moving)
        {
            Start(direction, 1);
        }
        else
        {
            _goal += direction;
            if ((_goal - _leg) * _side < 0)
            {
                _speed = 0;
                Plan(_leg - _side, -_side);
            }
        }
        return ticket;
    }

    public long Shortcut()
    {
        if (InTransit || Current is not (Location.Meadow or Location.Kitchen)) return 0;
        bool leaving = Current == Location.Kitchen;
        long ticket = Confirm(leaving ? Location.Meadow : Location.Kitchen, TravelSource.Manual);
        if (ticket == 0) return 0;
        _world.Layout.Direct = true;
        Start(leaving ? -1 : 1, 2);
        return ticket;
    }

    private void Start(int direction, int steps)
    {
        Moving = true;
        _speed = 0;
        _front = _leaf.Front + _world.Layout.Origin;
        _goal = Mathf.RoundToInt(_world.Layout.Origin.X / WorldLayout.Pitch) + direction * steps;
        _leaf.BeginCrossing();
        Plan(_goal, direction);
        SetPhysicsProcess(true);
    }

    private void Plan(int leg, int side)
    {
        _leg = leg;
        _side = side;
        _points = _world.Layout.Leg(_front, leg, side);
        if (State.Target.Spring)
        {
            var path = Array.FindAll(_points, p => (p.X-WorldLayout.BankX)*side < 0);
            _points = [.. path, new Vector3(WorldLayout.BankX - .87f, 0, .66f)];
        }
        _next = 0;
        _start = _world.Layout.Origin.X;
        _covered = _length = 0;
        var last = _front;
        foreach (var point in _points)
        {
            _length += last.DistanceTo(point);
            last = point;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Moving || Steering) return;
        float dt = (float)delta;
        var layout = _world.Layout;
        while (_next < _points.Length && _front.DistanceSquaredTo(_points[_next]) < 0.000001f) _next++;
        if (_next == _points.Length && _leg != _goal) Plan(_leg + _side, _side);
        if (_next == _points.Length)
        {
            Arrive(Residency.Ticket);
            return;
        }

        // Anticipate the next chord on a bend. A reversal still turns in place.
        var tangent = _points[_next] - _front;
        float lookAhead = _speed * dt + 0.24f;
        if (_next + 1 < _points.Length && tangent.Length() < lookAhead)
            tangent += _points[_next].DirectionTo(_points[_next + 1]) * (lookAhead - tangent.Length());
        if (!_leaf.FaceCrossing(tangent, layout, dt, _speed)) return;
        float acceleration = 45;
        float cruise = _goal == _leg && !layout.Direct ? 14 : 23;
        float remaining = _length - _covered;
        float limit = _leg != _goal ? cruise : Mathf.Min(cruise, Mathf.Sqrt(acceleration * 2 * Mathf.Max(0, remaining)));
        _speed = Mathf.MoveToward(_speed, limit, acceleration * dt);
        float budget = Mathf.Max(0.06f, _speed) * dt;
        while (budget > 0 && _next < _points.Length)
        {
            var point = _points[_next];
            float distance = _front.DistanceTo(point);
            _front = _front.MoveToward(point, budget);
            _covered += Mathf.Min(distance, budget);
            budget -= distance;
            if (budget >= 0) _next++;
        }
        var before = layout.Origin;
        float t = _next == _points.Length ? 1 : Progress;
        layout.Frame(Mathf.Lerp(_start, State.Target.Spring ? WorldLayout.BankX : _leg * WorldLayout.Pitch, t));
        var supported = _front with { Y = layout.Floor(_front.X) };
        _leaf.Cross(supported - layout.Origin, before - layout.Origin, layout, dt);
        _world.Camera.FollowPath(supported - layout.Origin, t, _side);
    }

    public long Confirm(Location target, TravelSource source) => Begin(new(target), source);
    public long ConfirmSpring(Location side, TravelSource source) => Begin(new(side, true), source);
    public long ReturnStep() => CanReturn ? Begin(State.ReturnPath[^1], TravelSource.Return) : 0;

    private long Begin(RoutePoint target, TravelSource source, bool guided=false)
    {
        if (!IsInsideTree() || !CanProcess()) return 0;
        var world = GetParent<WorldStage>();
        bool starting = !InTransit;
        if (starting && !world.Pointer.CanProcess()) return 0;
        if (!_route.Confirm(target, source)) return 0;
        FollowSpring = false;
        SuggestedExit = null;
        if (!guided) Departing?.Invoke(source);
        if (starting) world.Active.Food?.Basket.PrepareTransfer();
        long trip = ++_nextTicket;
        Residency.Prepare(target.Place,trip);
        world.Transfer.Confirm(trip, world.Pointer.Choice);
        if (starting) world.BeginTravel();
        Changed?.Invoke();
        return trip;
    }

    public bool Arrive(long trip)
    {
        if (!IsInsideTree() || !CanProcess() || !Residency.Accept(Target,trip)) return false;
        var world = GetParent<WorldStage>();
        if (Moving)
        {
            SetPhysicsProcess(false);
            _leaf.EndCrossing();
            world.Camera.FollowPath(Vector3.Zero, 1, 0);
        }
        world.EndTravel(Target);
        world.Transfer.Commit(trip);
        Moving = _bankLeg = false;
        return StopAtTarget();
    }

    // Only a continued world resolves an interrupted trip. A pause keeps the live ticket.
    internal void Restore(RouteSnapshot saved, MeadowChoice transfer)
    {
        _route = new(saved);
        if (Target != Location.Meadow || InTransit)
        {
            var world = GetParent<WorldStage>();
            long ticket = ++_nextTicket;
            if (InTransit) world.Transfer.Confirm(ticket, transfer);
            world.BeginTravel(restoring: true);
            world.EndTravel(Target);
            if (InTransit) world.Transfer.Commit(ticket);
        }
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
