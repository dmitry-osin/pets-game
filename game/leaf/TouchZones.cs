using Godot;
using Pets.Rules;

namespace Pets;

public partial class TouchZones : Node
{
    private readonly TouchState _state = new();
    private readonly TouchPose _pose = new();
    private readonly Node3D[] _segments = new Node3D[5];
    private LeafMotion _motion = null!;
    private LeafTravel _travel = null!;
    private LeafFace _face = null!;
    private Node3D _head = null!, _nose = null!, _left = null!, _right = null!;
    private Camera3D _camera = null!;
    private Zone _zone;
    private Vector2 _point;
    private int _nearest;
    private bool _stroking;
    private float _duration;
    private bool _tickled;
    private float _linger;
    private float _tapTime = 1;
    private Reaction _tap;
    private float _roll;
    private int _side;
    private float _nuzzle;
    private float _giggle;
    private float _stretch;

    internal event System.Action? Stroked;
    internal event System.Action<int>? Tickled;
    internal float Roll => _pose.Roll;
    internal bool Stroking => _stroking;
    internal Response StrokeResponse { get; private set; }
    internal bool PettingHead => _stroking && _zone == Zone.Head;
    internal Vector2 Pointer => _point;
    internal Vector3 Contact => (_zone is Zone.Head or Zone.Nose or Zone.Antenna ? _head : _segments[_nearest]).GlobalPosition;

    internal MeadowAudio Sound { get; set; } = null!;

    public override void _Ready()
    {
        _motion = GetNode<LeafMotion>("../Motion");
        _travel = GetNode<LeafTravel>("../Travel");
        _face = GetNode<LeafFace>("../Face");
        var model = GetNode("../Model");
        Node3D Part(string name) => (Node3D)model.FindChild(name, true, false);
        _head = Part("Head");
        _nose = Part("Nose");
        _left = Part("SproutL");
        _right = Part("SproutR");
        for (int i = 0; i < _segments.Length; i++)
            _segments[i] = Part($"Body{i + 1:00}");
        Part("Skeleton3D").AddChild(_pose);
        SetProcess(false);
    }

    // Project the pointer at each moving attachment's depth. Margins are in metres.
    private Vector2 Offset(Node3D part) => Offset(part, _camera, _point);

    private static Vector2 Offset(Node3D part, Camera3D camera, Vector2 cursor)
    {
        var world = part.GlobalPosition;
        var point = camera.ProjectPosition(cursor, -camera.ToLocal(world).Z);
        var delta = camera.GlobalBasis.Inverse() * (point - world);
        return new(delta.X, delta.Y);
    }

    internal void Begin(Camera3D camera, Vector2 point)
    {
        _camera = camera;
        _point = point;
        _zone = PickZone(camera, point, out _side, out _nearest);
    }

    internal Zone ContactZone => _stroking && _giggle > 0 ? Zone.Belly : _zone;

    internal Zone Preview(Camera3D camera, Vector2 point) => PickZone(camera, point, out _, out _);

    private Zone PickZone(Camera3D camera, Vector2 point, out int side, out int segment)
    {
        segment = 0;
        // Retain a generous hit target even on the first morning.
        float size = Mathf.Max(.9f,GetParent<LeafPalette>().BodySize);
        var left = Offset(_left, camera, point);
        var right = Offset(_right, camera, point);
        var head = Offset(_head, camera, point);
        side = left.LengthSquared() < right.LengthSquared() ? 1 : -1;
        var tip = side > 0 ? left : right;
        if (tip.Length() < 0.23f*size || (head.Y > 0.40f && tip.Length() < 0.42f))
            return Zone.Antenna;
        if (Offset(_nose, camera, point).Length() < 0.13f && _nose.GlobalBasis.Z.Dot(camera.GlobalBasis.Z) > 0)
            return Zone.Nose;
        if ((head / (new Vector2(0.56f, 0.47f)*size)).LengthSquared() <= 1)
            return Zone.Head;
        var body = NearestSegment(camera, point, out segment);
        if (_roll > 0.5f)
            return Zone.Belly;
        return body.Y > 0.12f ? Zone.Back : Zone.Side;
    }

    private Vector2 NearestSegment(Camera3D camera, Vector2 point, out int segment)
    {
        segment = 0;
        var nearest = Offset(_segments[0], camera, point);
        for (int i = 1; i < _segments.Length; i++)
        {
            var next = Offset(_segments[i], camera, point);
            if (next.LengthSquared() < nearest.LengthSquared())
            {
                segment = i;
                nearest = next;
            }
        }
        return nearest;
    }

    internal void UpdateContact(Intent intent, Vector2 point)
    {
        _point = point;
        if (_stroking || intent is not (Intent.Click or Intent.Drag))
            return;

        var start = _state.Apply(_zone, intent, 0);
        if (start.Kind == Response.None)
            return;

        _travel.Stop();
        SetProcess(true);
        _stroking = intent == Intent.Drag;
        _tap = _stroking ? default : start;
        _tapTime = _stroking ? 1 : 0;
        _pose.Side = _side;
        _tickled = false;
        if (start.Kind == Response.Wrinkle)
            _face.Voice.PlayCue(start.Variant == 2 ? "sneeze" : "snuffle");
        if (start.Kind == Response.Flick)
        {
            _face.Voice.PlayCue("question");
            Sound.PlayAt("antenna", (_side == 1 ? _left : _right).GlobalPosition);
        }
        // Even a drag and release dispatched in one frame gets a visible reply.
        _face.React("Smile");
    }

    internal void OfferBelly(float seconds)
    {
        _linger = seconds;
        _face.React("Smile");
        SetProcess(true);
    }

    internal void EndOffer() => _linger = 0;

    internal bool ReadyToWalk()
    {
        _linger = 0;
        return _roll == 0;
    }

    internal void End()
    {
        _state.End();
        _stroking = false;
        StrokeResponse = Response.None;
        _duration = 0;
    }

    private Reaction Stroke(float dt)
    {
        if (!_stroking)
            return default;

        var body = NearestSegment(_camera, _point, out _nearest);
        var head = Offset(_head);
        if (body.Length() > 0.62f && head.Length() > 0.76f)
            return default;

        bool firstContact = _duration == 0;
        _duration += dt;
        // In the rolled pose the head and first belly segment overlap on screen.
        // Keep a forehead stroke until the pointer actually crosses onto the belly.
        bool overHead = _zone == Zone.Head && head.LengthSquared() < body.LengthSquared();
        var zone = !overHead && _roll > 0.72f && body.Length() < 0.52f ? Zone.Belly : _zone;
        var reaction = _state.Apply(zone, Intent.Drag, (long)(_duration * 1000));
        if (firstContact && reaction.Kind is Response.Nuzzle or Response.Stretch)
        {
            Stroked?.Invoke();
            _face.Voice.PlayCue("purr");
        }
        if (!_tickled && reaction.Kind == Response.Tickle)
        {
            _tickled = true;
            Tickled?.Invoke(reaction.Variant);
            _face.Voice.PlayCue("laugh");
        }
        _pose.Variation = reaction.Variant - 1;
        _pose.Lean = Mathf.Lerp(_pose.Lean, Mathf.Clamp(head.X, -0.5f, 0.5f), 1 - Mathf.Exp(-8 * dt));
        return reaction;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var stroke = Stroke(dt);
        StrokeResponse = stroke.Kind;
        _linger = stroke.Roll ? 1.1f : Mathf.Max(0, _linger - dt);
        _roll = Mathf.MoveToward(_roll, _linger > 0 ? 1 : 0, dt / 0.72f);
        _pose.Roll = Mathf.SmoothStep(0, 1, _roll);

        float Blend(float current, Response kind) =>
            Mathf.MoveToward(current, stroke.Kind == kind ? stroke.Strength : 0, 4 * dt);

        _nuzzle = Blend(_nuzzle, Response.Nuzzle);
        _giggle = Blend(_giggle, Response.Tickle);
        _stretch = Blend(_stretch, Response.Stretch);
        _pose.Stretch = _stretch;
        _pose.Nuzzle = _nuzzle;
        _pose.Giggle = _giggle;
        _motion.BlendTouch(_nuzzle, _giggle);
        AnimateFace(dt);
        if (!_stroking && _tapTime >= 1 && _roll == 0 && _nuzzle + _giggle + _stretch == 0)
            SetProcess(false);
    }

    private void AnimateFace(float dt)
    {
        _tapTime = Mathf.Min(1, _tapTime + dt);
        float envelope = Mathf.SmoothStep(0, 0.13f, _tapTime) * (1 - Mathf.SmoothStep(0.26f, 0.58f, _tapTime));
        bool nose = _tap.Kind == Response.Wrinkle;
        bool tip = _tap.Kind == Response.Flick;
        float sneeze = nose && _tap.Variant == 2 && _tapTime is > 0.32f and < 0.56f
            ? Mathf.Sin(Mathf.Pi * (_tapTime - 0.32f) / 0.24f) : 0;
        _pose.Sneeze = sneeze;
        float oscillation = Mathf.Sin((15 + _tap.Variant * 1.5f) * _tapTime);
        _pose.Spring = tip ? oscillation * Mathf.Exp(-3.6f * _tapTime) * (1 - _tapTime) : 0;
        _pose.Tilt = tip ? envelope : 0;
        _face.TipLook = new Vector2(0.6f * _pose.Side, 1) * _pose.Tilt;
        _face.Wrinkle = nose ? envelope * (1 - 0.1f * _tap.Variant) : 0;
        _face.Contentment = Mathf.Max(_nuzzle, _stretch * 0.65f);
        float laugh = (1 + Mathf.Sin(_pose.Phase * 3)) / 2;
        _face.Laugh = _giggle * (0.72f + 0.28f * laugh);
        float blink = nose ? Mathf.SmoothStep(0.32f, 0.43f, _tapTime) * (1 - Mathf.SmoothStep(0.44f, 0.57f, _tapTime)) : 0;
        float joy = Mathf.SmoothStep(0.16f, 0.62f, _giggle) * Mathf.SmoothStep(0.1f, 0.42f, laugh);
        _face.Squint = Mathf.Max(joy, Mathf.Max(sneeze, blink));
    }
}
