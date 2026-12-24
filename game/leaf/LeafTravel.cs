using Godot;
using Pets.Rules;

namespace Pets;

public partial class LeafTravel : Node
{
    [Signal] public delegate void ArrivedEventHandler();

    private const float Speed = 0.68f;
    private const float Acceleration = 2.4f;
    private readonly TrailPose _trail = new();
    private Node3D _pet = null!;
    private TouchZones _touch = null!;
    private LeafMotion _motion = null!;
    private LeafGaze _gaze = null!;
    private PlayArea _area = null!;
    private Vector3 _routeBall;
    private BallBody? _ball;
    private Destination _marker = null!;
    private Vector3[] _path = [];
    private int _next;
    private Vector3? _routeCup;
    private float _speed;
    private float _survey;
    private bool _close;
    internal enum RouteKind { Directed, Ball, Wander }
    private RouteKind _route;
    internal bool Wandering => _route == RouteKind.Wander;
    internal bool Playing => _route == RouteKind.Ball;
    internal Vector3 Front => _trail.Front;
    internal Vector3 Tail => _trail.Tail;
    internal TrailSnapshot? Capture() => _trail.Capture();

    internal void Restore(TrailSnapshot? trail)
    {
        if (trail is not { } pose) return;
        _trail.Restore(pose);
        SetPhysicsProcess(true);
    }

    internal void WatchPoint(Vector3? point)
    {
        _trail.PlayTarget = point;
        SetPhysicsProcess(true);
    }

    internal bool Resting => !_trail.Suspended && _path.Length == 0;
    internal bool Walking => !_trail.Suspended && _path.Length > 0;

    internal float FramePet(bool close)
    {
        _close = close;
        Stop();
        _gaze.Observe(null);
        SetPhysicsProcess(true);
        return _trail.FramePet(close);
    }

    public override void _Ready()
    {
        _pet = GetParent<Node3D>();
        _touch = _pet.GetNode<TouchZones>("Touch");
        _motion = _pet.GetNode<LeafMotion>("Motion");
        _gaze = _pet.GetNode<LeafGaze>("Gaze");
        var rig = (Skeleton3D)_pet.GetNode("Model").FindChild("Skeleton3D", true, false);
        _trail.Pet = (LeafPalette)_pet;
        rig.AddChild(_trail);
        SetPhysicsProcess(false);
    }

    internal void Bind(PlayArea area, BallBody? ball, Destination marker)
    {
        _area = area;
        _ball = ball;
        _marker = marker;
    }

    internal void BeginCrossing()
    {
        Stop();
        _gaze.Observe(null);
        SetPhysicsProcess(false);
    }

    internal bool FaceCrossing(Vector3 tangent, WorldLayout layout, float dt, float speed)
    {
        if (!_touch.ReadyToWalk()) return false;
        float turn = _trail.TurnAlong(tangent, dt);
        _motion.SetPace(Mathf.Clamp(0.65f + speed * 0.04f, 0.65f, 1.45f), -turn);
        if (Mathf.Abs(turn) < 0.36f) return true;
        _trail.Guide(Front, Vector3.Zero, layout, _pet, dt);
        return false;
    }

    internal void Cross(Vector3 position, Vector3 shift, WorldLayout layout, float dt)
    {
        _motion.FollowPassage(layout.PoseAt(position));
        _trail.Guide(position, shift, layout, _pet, dt);
    }

    internal void EndCrossing()
    {
        _motion.FollowPassage("");
        Stop();
        SetPhysicsProcess(true);
    }

    internal void EnterSurface()
    {
        var pose = _trail.LandingFor(_area, BallPosition, walking: true);
        _pet.GlobalPosition = _area.NearestFree(_pet.GlobalPosition, pose);
        _trail.Replant();
        _gaze.Observe(null);
    }

    internal Vector3? BallPosition => _ball?.GlobalPosition;
    internal bool BallSettled => _ball?.Settled == true;
    internal PlayArea.Landing Footprint() => _trail.LandingFor(_area, BallPosition);

    internal PlayArea.Landing Lift()
    {
        Stop();
        _trail.Suspended = true;
        return Footprint();
    }

    internal void Climb(Vector3 front, Vector3 tangent, float dt, System.Func<Vector3,float> height)
        => _trail.Climb(front, tangent, _pet, dt, height);

    internal void Relax(float weight, float headRelease = 0) => _trail.Relax(weight, headRelease);

    internal void ReturnFromSeat(TrailSnapshot? pose)
    {
        // Nothing on this floor moved while the paper owned the pointer.
        Relax(1);
        _trail.Replant();
        Restore(pose);
        _gaze.Observe(null);
        Land(false);
    }

    internal void Land(bool lookAround)
    {
        _trail.Suspended = false;
        _survey = lookAround ? 1.35f : 0;
        SetPhysicsProcess(true);
    }

    public void GoTo(Vector3 point) => GoTo(point, RouteKind.Directed);

    internal void GoTo(Vector3 point, RouteKind route)
    {
        if (_close || _trail.Suspended)
            return;

        var path = _area.Route(_trail.Front, point, BallPosition);
        if (path.Length == 0)
            return;

        _routeBall = BallPosition ?? default;
        _routeCup = _area.DroppedCup;
        _path = path;
        _next = 0;
        _survey = 0;
        _route = route;
        if (route != RouteKind.Directed)
            _marker.Hide();
        else
            _marker.ShowAt(path[^1]);
        _gaze.Observe(null);
        SetPhysicsProcess(true);
    }

    internal void FaceTreat(bool active)
    {
        if (active)
            Stop();
        _trail.FaceTreat(active);
        SetPhysicsProcess(true);
    }

    public void Stop()
    {
        _route = RouteKind.Directed;
        _path = [];
        _speed = 0;
        _marker.Hide();
        _motion.SetPace(0, 0);
        _gaze.Glance = 0;
        _survey = 0;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_path.Length == 0)
        {
            LookAround(dt);
            return;
        }

        if (!_touch.ReadyToWalk())
            return;

        if (_routeCup != _area.DroppedCup || (_ball is { Settled: true } && !_routeBall.IsEqualApprox(_ball.GlobalPosition)))
            GoTo(_path[^1], _route);
        var front = _trail.Front;
        var point = _path[_next];
        var direction = front.DirectionTo(point);
        float distance = front.DistanceTo(point);
        float turn = _trail.Steer(direction, dt);
        _gaze.Glance = Mathf.Clamp(turn, -0.44f, 0.44f);
        float pace = _route switch
        {
            RouteKind.Ball => 0.92f,
            RouteKind.Wander => 0.43f,
            _ => Speed
        };
        float limit = pace * (1 - Mathf.SmoothStep(0.30f, 1.15f, Mathf.Abs(turn)));
        if (_next == _path.Length - 1)
            limit = Mathf.Min(limit, Mathf.Sqrt(2 * Acceleration * distance));

        _speed = Mathf.Min(limit, _speed + Acceleration * dt);
        _motion.SetPace(Mathf.Max(_speed, 0.52f * Mathf.Min(1, Mathf.Abs(turn))), -turn);
        _trail.Follow(front.MoveToward(point, _speed * dt), _area, _pet, dt);
        if (distance > _speed * dt)
            return;
        _next++;
        if (_next < _path.Length)
            return;

        bool directed = _route == RouteKind.Directed;
        Stop();
        if (!directed)
            return;
        _survey = 1.35f;
        EmitSignal(SignalName.Arrived);
    }

    private void LookAround(float dt)
    {
        _trail.FaceViewer(dt);
        if (_survey > 0)
        {
            _survey = Mathf.Max(0, _survey - dt);
            float side = Mathf.Sin(_survey * Mathf.Tau / 1.35f);
            _gaze.Glance = side * 0.40f;
        }
        if (_survey == 0 && !_trail.PlayTarget.HasValue && _trail.Resting)
            SetPhysicsProcess(false);
    }
}
