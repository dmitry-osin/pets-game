using Godot;
using Pets.Rules;

namespace Pets;

public partial class Fireflies : Node3D
{
    private sealed class Bug(Node3D root, Vector2 center)
    {
        internal readonly Node3D Root = root;
        internal readonly Node3D Left = root.GetNode<Node3D>("WingL");
        internal readonly Node3D Right = root.GetNode<Node3D>("WingR");
        internal readonly MeshInstance3D Glow = root.GetNode<MeshInstance3D>("Halo");
        internal Vector2 Center = center;
        internal Vector3 Start;
        internal float Flight, Burst;
    }

    private static readonly Vector2[] Clearings =
    [
        new(.235f, .365f), new(.595f, .285f), new(.765f, .515f),
        new(.34f, .185f), new(.81f, .225f), new(.31f, .625f)
    ];
    private static readonly StringName Brightness = "brightness";
    private WorldStage _world = null!;
    private MeadowCamera Camera => _world.Camera;
    private FireflyTrail _trail = null!;
    private LeafGaze _gaze = null!;
    private GreetingDirector _greeting = null!;
    private LeafActivity _activity = null!;
    private LeafTravel _travel = null!;
    private Bug[] _bugs = [];
    private Node3D[] _spots = [];
    private Bug? _focus;
    private int _spot = -1, _visit;
    private float _time, _watch, _nextVisit = 18;
    private bool _evening;
    private Vector2 _point;
    public bool Held { get; private set; }
    private bool _explicit;
    internal bool Engaged => _focus != null;
    public bool Watching => _explicit && Engaged;
    public int TrailCount => _trail.Count;
    public string Perch => _spot<0 ? "" : _spots[_spot].Name.ToString();
    public float Flash => _focus?.Burst ?? 0;

    public override void _Ready()
    {
        _world = GetParent<WorldStage>();
        _greeting = _world.GetNode<GreetingDirector>("Greeting");
        _activity = _world.Pet.GetNode<LeafActivity>("Activity");
        _trail = GetNode<FireflyTrail>("Trail");
        _gaze = _world.Pet.GetNode<LeafGaze>("Gaze");
        _travel = _world.Pet.GetNode<LeafTravel>("Travel");
        Node3D Part(string name) => (Node3D)_world.Pet.FindChild(name,true,false);
        _spots = [Part("Nose"),Part("SproutL"),Part("SproutR")];
        _bugs = new Bug[3];
        for (int i = 0; i < _bugs.Length; i++)
            _bugs[i] = new(GetNode<Node3D>($"Firefly{i}"), Clearings[i]);
        SetProcess(false);
    }

    internal void SetEvening(bool visible)
    {
        if (_evening == visible) return;
        _evening = visible;
        SetProcess(visible);
        if (!visible) Clear();
    }

    internal void Clear()
    {
        if (Held) _world.Pointer.Interrupt();
        Release();
        Hide();
        _trail.Clear();
        foreach (var bug in _bugs) bug.Flight = bug.Burst = 0;
    }

    internal Target? Hit(Vector2 point)
    {
        if (!Visible) return null;
        float nearest = GetViewport().GetVisibleRect().Size.Y*.04f;
        Bug? match = null;
        foreach (var bug in _bugs)
        {
            float distance = Camera.UnprojectPosition(bug.Root.GlobalPosition).DistanceTo(point);
            if (distance>=nearest) continue;
            nearest = distance;
            match = bug;
        }
        return match == null ? null : new Target(TargetKind.Object,match.Root.GetInstanceId());
    }

    internal bool Owns(ulong id)
    {
        if (Visible)
            foreach (var bug in _bugs)
                if (bug.Root.GetInstanceId()==id) return true;
        return false;
    }

    internal void Press(ulong id, Vector2 point)
    {
        if (Engaged) Release();
        if (!Visible) return;
        foreach (var bug in _bugs)
        {
            if (bug.Root.GetInstanceId()!=id) continue;
            _travel.Stop();
            _focus = bug;
            _point = point;
            _explicit = Held = true;
            bug.Flight = 0;
            break;
        }
    }

    internal void Guide(Vector2 point, bool moved, bool released)
    {
        if (!Held || _focus == null) return;
        _point = point;
        if (moved) _trail.Trace(point);
        if (!released) return;
        _trail.Finish();
        Held = false;
        _focus.Burst = 1;
        _world.Audio.PlayAt("spark",_focus.Root.GlobalPosition,.55f);
        _watch = 1.65f;
        _nextVisit = 18;
        if (moved && _travel.Resting)
        {
            for (int i=0; i<_spots.Length; i++)
                if (Camera.UnprojectPosition(_spots[i].GlobalPosition).DistanceTo(point)<GetViewport().GetVisibleRect().Size.Y*.039f)
                {
                    Land(_focus,i);
                    return;
                }
        }
        // Choose a different arc within the safe, visible part of the meadow.
        var uv = point / GetViewport().GetVisibleRect().Size;
        _focus.Center = NextClearing(uv);
        Depart(_focus);
    }

    private Vector2 NextClearing(Vector2 from)
    {
        // Keep the three flight paths apart, even after repeated clicks.
        Vector2 next = default;
        float best = -1;
        foreach (var center in Clearings)
        {
            float score = from.DistanceSquaredTo(center);
            foreach (var bug in _bugs)
                if (bug != _focus && bug.Center.DistanceSquaredTo(center) < .04f) score = -1;
            if (score <= best) continue;
            best = score;
            next = center;
        }
        return next;
    }

    private static void Depart(Bug bug)
    {
        bug.Start = bug.Root.GlobalPosition;
        bug.Flight = 1;
    }

    private void Land(Bug bug, int spot)
    {
        _spot = spot;
        _focus = bug;
        _watch = 1.65f;
        _nextVisit = 21;
        bug.Start = bug.Root.GlobalPosition;
        bug.Flight = 1;
    }

    internal void Release()
    {
        if (_focus != null && (Held || _spot>=0)) Depart(_focus);
        _trail.Finish();
        Held = false;
        _spot = -1;
        _watch = 0;
        _explicit = false;
        _focus = null;
        _gaze.Firefly = null;
        _gaze.Perched = -1;
    }

    public override void _Process(double delta)
    {
        if (_world.Active is not Meadow || _world.Travel.Moving || !_world.Pointer.WideView ||
            !_world.Pointer.CanProcess() || _greeting.Visible)
        {
            if (Visible) Clear();
            return;
        }
        if (!Visible) Show();
        float dt = (float)delta;
        _time += dt;
        if (!Held && _watch>0 && (_watch-=dt)<=0) Release();
        // A passing visitor must neither interrupt a rest animation nor postpone a request.
        bool available = _activity.Quiet && _activity.CurrentOccupation == Occupation.Normal &&
            _world.Prompts.Showing == null && _world.Prompts.Pending(_world.ActiveSeconds) == null &&
            _world.Pointer.PageFree && _world.Pointer.CapturedId == 0;
        if (Engaged && !Watching && !available) Release();
        if (!Engaged && available && (_nextVisit -= dt) <= 0)
        {
            Land(_bugs[_visit%3],_visit%3);
            _visit++;
        }
        var size = GetViewport().GetVisibleRect().Size;
        for (int i=0; i<_bugs.Length; i++) Fly(_bugs[i],i,dt,size);
        if (_focus == null) return;
        // Follow the insect in the child's view even when its flight is in front of the pet.
        var screen = Camera.UnprojectPosition(_focus.Root.GlobalPosition);
        _gaze.Firefly = Camera.ProjectPosition(screen, -Camera.ToLocal(_gaze.Nose).Z);
        _gaze.Perched = _focus.Flight<.14f ? _spot : -1;
    }

    private void Fly(Bug bug, int i, float dt, Vector2 size)
    {
        float t = _time + i*2.35f;
        bool guided = bug == _focus && Held;
        bool landing = bug == _focus && _spot>=0;
        var drift = new Vector2(.068f*Mathf.Sin(.8f*t),.046f*Mathf.Sin(1.67f*t)+.014f*Mathf.Cos(3*t));
        var target = Camera.ProjectPosition(guided ? _point : (bug.Center+drift)*size,10.05f+.3f*Mathf.Sin(t));
        if (landing)
            target = _spots[_spot].GlobalPosition + Vector3.Up*.105f + Camera.GlobalBasis.Z*.09f;
        if (bug.Flight>0)
        {
            bug.Flight = Mathf.Max(0,bug.Flight-dt*(landing ? 3.2f : 1.3f));
            float u = Mathf.SmoothStep(0,1,1-bug.Flight);
            target = bug.Start.Lerp(target,u) + Vector3.Up*((landing ? .18f : .65f)*4*u*(1-u));
        }
        bug.Root.GlobalPosition = target;
        bug.Burst = Mathf.Max(0,bug.Burst-dt*2.4f);
        float rest = landing ? 1-bug.Flight : 0;
        float pulse = .5f+.5f*Mathf.Sin(3.6f*t);
        var scale = Vector3.One*(1+.14f*bug.Burst-.27f*rest);
        bug.Root.GlobalBasis = Camera.GlobalBasis.Scaled(scale) *
            Basis.FromEuler(new Vector3(0,.66f*Mathf.Sin(.9f*t),.14f*Mathf.Sin(3*t)));
        float flutter = .48f*Mathf.Sin(39*t)*(1-.9f*rest);
        bug.Left.Rotation = new(0,0,flutter);
        bug.Right.Rotation = new(0,0,-flutter);
        bug.Glow.GlobalBasis = Camera.GlobalBasis.Scaled(Vector3.One*(.91f+.19f*pulse+.65f*bug.Burst-.52f*rest));
        bug.Glow.Position = new(.1f,0,-.045f);
        bug.Glow.SetInstanceShaderParameter(Brightness, .74f+.54f*pulse+bug.Burst);
    }
}
