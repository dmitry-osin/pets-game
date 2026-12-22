using Godot;
using Pets.Rules;

namespace Pets;

public partial class Visitors : Node3D
{
    private enum Guest { Ladybug, Bee, Bird }
    private enum Phase { Waiting, Arriving, Staying, Responding, Leaving }

    private readonly RandomNumberGenerator _random = new();
    private VisitorPose[] _guests = [];
    private VisitorPose Model => _guests[(int)_guest];
    private Node3D Actor => Model.Root;
    private Phase _phase;
    private Guest _guest;
    private Guest _next;
    private float _time, _age, _stay, _wait = 8, _flightTime;
    private Vector3 _start, _end, _perch, _sunny, _pearl;
    private bool _onFlower, _takingOff;
    private MeadowCamera _camera = null!;
    private LeafActivity _activity = null!;
    private LeafTravel _travel = null!;
    private MeadowAudio _sound = null!;

    public string ActiveName => _phase == Phase.Waiting ? "" : _guest.ToString();
    public bool Responding => _phase == Phase.Responding;
    internal float VisitInterval { get; set; } = 1;

    public override void _Ready()
    {
        _guests = [new(GetNode<Node3D>("Ladybug")), new(GetNode<Node3D>("Bee")), new(GetNode<Node3D>("Bird"))];
        _camera = GetParent<LocationView>().Stage.Camera;
        _activity = GetParent<LocationView>().Stage.Pet.GetNode<LeafActivity>("Activity");
        _travel = GetParent<LocationView>().Stage.Pet.GetNode<LeafTravel>("Travel");
        _sound = GetParent<LocationView>().Stage.Audio;
        _sunny = GetNode<Node3D>("../Foliage/Flowers/Sunny").Position + Vector3.Up * 0.62f;
        _pearl = GetNode<Node3D>("../Foliage/Flowers/Pearl").Position + Vector3.Up * 0.48f;
        _perch = GetNode<Node3D>("../Scenery/WestGate").Transform * new Vector3(0.6f, 1.05f, 0);
        _random.Randomize();
#if DEBUG
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--visitor=")) Replay(arg[10..]);
#endif
    }


#if DEBUG
    // Debug runs can repeat one species with -- --visitor=bee, ladybug or bird.
    private Guest? _repeat;

    public void Replay(string name)
    {
        if (!System.Enum.TryParse<Guest>(name, true, out var kind) || !System.Enum.IsDefined(kind))
            return;
        GetNode<AudioStreamPlayer3D>("Chirp").Stop();
        Actor.Hide();
        _repeat = kind;
        Arrive(kind);
    }
#endif

    internal void RegisterTargets(WorldPicker picker)
    {
        foreach (var guest in _guests)
            picker.Add(guest.Root, TargetKind.Decoration, 0.073f);
    }

    internal bool Owns(ulong id) => id != 0 && _phase != Phase.Waiting && Actor.GetInstanceId() == id;

    internal bool TryFocus(out Vector3 point)
    {
        point = Actor.GlobalPosition + Vector3.Up * (_guest == Guest.Bird ? 0.53f : 0.14f);
        return (Responding || (_takingOff && _age < 1.1f)) && Actor.IsVisibleInTree() && _camera.IsPositionInFrustum(point)
            && _travel.Front.DistanceSquaredTo(point) <= 6.25f * 6.25f;
    }

    internal void Interact(Target visitor)
    {
        if (Owns(visitor.Id) && _phase is Phase.Staying or Phase.Arriving)
            Respond();
    }

    private void Arrive(Guest kind)
    {
        _guest = kind;
        _phase = Phase.Arriving;
        _age = _time = _flightTime = 0;
        _stay = _random.RandfRange(11, 15);
        _onFlower = _takingOff = false;
        _end = kind switch
        {
            Guest.Ladybug => new Vector3(1.48f, 0.045f, -1.32f),
            Guest.Bee => _sunny + Vector3.Up * 0.44f,
            _ => _perch
        };
        _start = kind == Guest.Bird ? new(-6.3f, 5.9f, -4.8f) : new(4.4f, 6, -2.6f);
        Actor.Position = _start;
        Actor.Show();
        Fly(1);
    }

    private void Respond()
    {
        _phase = Phase.Responding;
        _age = 0;
        _start = Actor.Position;
        _stay = Mathf.Max(_stay, 4);
        if (_guest == Guest.Ladybug)
            _end = _start.DistanceTo(_sunny) < 0.5f ? _pearl : _sunny;
        if (_guest == Guest.Bird)
        {
            _sound.PlayAt("chirp", Actor.GlobalPosition);
        }
        if (_guest == Guest.Ladybug) _sound.PlayAt("wings", Actor.GlobalPosition);
        _activity.ObserveVisitor();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        _time += dt;
        switch (_phase)
        {
            case Phase.Waiting:
                if (_age >= _wait) Arrive(_next);
                break;
            case Phase.Staying:
                Stay(dt);
                break;
            case Phase.Responding:
                React();
                break;
            default:
                CrossBorder();
                break;
        }
    }

    private void Stay(float dt)
    {
        _flightTime += dt;
        switch (_guest)
        {
            case Guest.Ladybug:
                if (!_onFlower)
                {
                    float t = Mathf.SmoothStep(0, 9, _flightTime);
                    Actor.Position = _end + new Vector3(t, 0.009f * Mathf.Sin(_time * 17), t * 1.18f);
                }
                Model.Crawl(_time, 0, _onFlower || _flightTime > 9 ? 0 : 1);
                break;
            case Guest.Bee:
                float phase = _flightTime * 0.86f;
                Actor.Position = _sunny.Lerp(_pearl, 0.5f - 0.5f * Mathf.Cos(phase))
                    + Vector3.Up * (0.44f + 0.38f * Mathf.Abs(Mathf.Sin(phase)) + 0.075f * Mathf.Sin(_flightTime * 6));
                Model.Hover(_time, Mathf.Sin(phase));
                break;
            case Guest.Bird:
                Model.Perch(_time, 0);
                var offset = _travel.Front - Actor.GlobalPosition;
                if (new Vector2(offset.X, offset.Z).LengthSquared() < 2.45f * 2.45f)
                {
                    Respond();
                    return;
                }
                break;
        }
        if ((_stay -= dt) <= 0) Depart();
    }

    private void React()
    {
        if (_guest == Guest.Bird)
        {
            Model.Perch(_time, Mathf.SmoothStep(0.24f, 0.47f, _age));
            if (_age >= 0.47f)
            {
                _takingOff = true;
                Depart();
            }
            return;
        }
        float t = Mathf.SmoothStep(0, 2.24f, _age);
        if (_guest == Guest.Bee)
        {
            float angle = t * Mathf.Tau;
            var home = _flightTime == 0 ? _end : _start;
            Actor.Position = _start.Lerp(home, t) + new Vector3(0.91f * Mathf.Sin(angle), 0.57f * (1 - Mathf.Cos(angle)),
                0.44f * Mathf.Sin(2 * angle));
            float bend = Mathf.SmoothStep(0, 0.32f, _age) * (1 - Mathf.SmoothStep(1.92f, 2.24f, _age));
            Model.Hover(_time, Mathf.Lerp(Mathf.Sin(_flightTime * 0.86f), Mathf.Cos(angle), bend));
        }
        else
        {
            float open = Mathf.SmoothStep(0, 0.31f, _age) * (1 - Mathf.SmoothStep(1.95f, 2.24f, _age));
            float arc = Mathf.SmoothStep(0.23f, 2, _age);
            Actor.Position = _start.Lerp(_end, arc) + Vector3.Up * (1.42f * Mathf.Sin(arc * Mathf.Pi));
            Model.Crawl(_time, open, 0);
            _onFlower = true;
        }
        if (t >= 1) _phase = Phase.Staying;
    }

    private void Depart()
    {
        _start = Actor.Position;
        _end = _start + new Vector3(_guest == Guest.Bird ? 4 : -3, 6, -1);
        _age = 0;
        _phase = Phase.Leaving;
        if (_guest == Guest.Bird) _sound.PlayAt("flutter", Actor.GlobalPosition);
    }

    private void Fly(float lift)
    {
        switch (_guest)
        {
            case Guest.Bird: Model.Perch(_time, lift); break;
            case Guest.Ladybug: Model.Crawl(_time, lift, 0); break;
            case Guest.Bee: Model.Hover(_time, 0); break;
        }
    }

    private void CrossBorder()
    {
        bool leaving = _phase == Phase.Leaving;
        float t = Mathf.SmoothStep(0, 1.85f, _age);
        Actor.Position = _start.Lerp(_end, t) + Vector3.Up * (0.34f * Mathf.Sin(t * Mathf.Pi));
        float flap = leaving ? Mathf.SmoothStep(0, 0.2f, _age) : 1 - Mathf.SmoothStep(1.51f, 1.85f, _age);
        Fly(_takingOff ? 1 : flap);
        if (t < 1) return;
        _age = 0;
        if (!leaving)
        {
            _phase = Phase.Staying;
            return;
        }
        _takingOff = false;
        Actor.Hide();
        _phase = Phase.Waiting;
        _next = (Guest)(((int)_guest + 1) % _guests.Length);
        _wait = _random.RandfRange(13, 21) * VisitInterval;
#if DEBUG
        if (_repeat.HasValue)
        {
            _next = _repeat.Value;
            _wait = 2;
        }
#endif
    }
}
