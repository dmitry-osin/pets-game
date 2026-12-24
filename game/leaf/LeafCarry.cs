using Godot;

namespace Pets;

public partial class LeafCarry : Node
{
    private enum Phase { Grounded, Held, Landing }

    private const float Height = 1.55f;
    private static readonly StringName Weight = "parameters/Suspend/blend_amount";
    private readonly System.Collections.Generic.List<(MeshInstance3D Part, GeometryInstance3D.ShadowCastingSetting Mode)> _shadows = [];
    private Node3D _pet = null!, _model = null!, _shadow = null!;
    private LeafMotion _motion = null!;
    private LeafFace _face = null!;
    private LeafTravel _travel = null!;
    private LeafGaze _gaze = null!;
    private TouchZones _touch = null!;
    private PlayArea _area = null!;
    private PlayArea.Landing _footprint;
    private Phase _phase;
    private Vector3 _target, _landing;
    private Vector3? _ballAtLift;
    private MeadowAudio _sound = null!;
    private float _lift, _originHeight;
    private BedView? _bed;
    private Vector2 _tilt, _angularSpeed;

    internal bool Landing => _phase == Phase.Landing;
    internal Vector3 RestPosition => _phase == Phase.Grounded ? _pet.GlobalPosition
        : _area.NearestFree(_target, _travel.Footprint());

    public override void _Ready()
    {
        _pet = GetParent<Node3D>();
        _model = _pet.GetNode<Node3D>("Model");
        foreach (MeshInstance3D part in _model.FindChildren("*", "MeshInstance3D", true, false))
            _shadows.Add((part, part.CastShadow));
        _motion = _pet.GetNode<LeafMotion>("Motion");
        _face = _pet.GetNode<LeafFace>("Face");
        _travel = _pet.GetNode<LeafTravel>("Travel");
        _gaze = _pet.GetNode<LeafGaze>("Gaze");
        _touch = _pet.GetNode<TouchZones>("Touch");
        SetPhysicsProcess(false);
    }

    internal void Bind(PlayArea area, Node3D shadow, MeadowAudio sound)
    {
        _area = area;
        _shadow = shadow;
        _sound = sound;
    }

    internal void Lift(bool resumed = false)
    {
        _originHeight = _pet.GlobalPosition.Y - _area.GlobalPosition.Y;
        _footprint = _travel.Lift();
        _ballAtLift = _travel.BallPosition;
        _phase = Phase.Held;
        if (!resumed)
        {
            _face.React("Surprise");
            _face.Voice.PlayCue("surprise");
        }
        _gaze.Observe(null);
        // Replace the offset sun shadow with a single landing cue.
        foreach (var (part, _) in _shadows)
            part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _shadow.Show();
        SetPhysicsProcess(true);
        Follow(_pet.GlobalPosition);
    }

    internal void Follow(Vector3 point)
    {
        if (_phase != Phase.Held || !point.IsFinite())
            return;

        var local = _area.ToLocal(point);
        var limit = _area.HalfSize - Vector2.One * 0.55f;
        var aim = new Vector2(local.X, local.Z).Clamp(-limit, limit);
        _target = _area.ToGlobal(new Vector3(aim.X, 0, aim.Y));
        // Project from the visible pet, not a ray far beyond the meadow.
        _landing = _area.NearestFree(_target, _footprint);
        _shadow.GlobalPosition = _landing + Vector3.Up * 0.015f;
    }

    private void RefreshLanding()
    {
        if (_travel.BallPosition is not { } ball || _ballAtLift is { } at && at.IsEqualApprox(ball))
            return;
        _ballAtLift = _travel.BallPosition;
        _footprint = _travel.Footprint();
        _landing = _area.NearestFree(_target, _footprint);
        _shadow.GlobalPosition = _landing + Vector3.Up * 0.015f;
        if (_phase == Phase.Landing)
            _target = _landing;
    }

    internal void Land(BedView? bed = null)
    {
        if (_phase != Phase.Held)
            return;
        RefreshLanding();
        _bed = bed;
        if (bed != null) _landing = bed.Nest;
        _phase = Phase.Landing;
        _target = _landing;
    }

    internal void Interrupt()
    {
        if (_phase != Phase.Grounded) Finish(false);
    }

    public override void _Notification(int what)
    {
        if (_phase != Phase.Grounded && (what == NotificationPaused || what == NotificationWMWindowFocusOut))
            Finish(false);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_touch.ReadyToWalk())
            return;

        float dt = (float)delta;
        if (_travel.BallSettled)
            RefreshLanding();
        var ground = _pet.GlobalPosition with { Y = _area.GlobalPosition.Y };
        var target = _target with { Y = ground.Y };
        bool aligned = ground.DistanceTo(target) < 0.005f;
        bool descending = _phase == Phase.Landing && aligned;
        _lift = Mathf.MoveToward(_lift, descending ? 0 : 1, dt / (descending ? 0.38f : 0.32f));
        float baseHeight = descending ? _landing.Y - ground.Y : _originHeight;
        float rise = Mathf.SmoothStep(0, 1, _lift);
        float height = Mathf.Lerp(baseHeight, Height, rise);

        // Stay clear of the tallest prop before moving sideways. Never use
        // release speed as momentum, even if the last input spans the screen.
        var next = ground;
        if (height >= 1.39f)
        {
            float step = Mathf.Min(17 * dt, ground.DistanceTo(target) * (1 - Mathf.Exp(-21 * dt)));
            next = ground.MoveToward(target, step);
        }
        if (descending)
            next = target;
        if (_lift >= 1) _originHeight = 0;
        if (_bed != null) _travel.Relax(dt*5);

        _pet.GlobalPosition = next + Vector3.Up * height;
        float weight = Mathf.SmoothStep(0, .85f, Height * rise);
        _motion.Set(Weight, weight);
        Sway(next - ground, dt, weight);
        if (descending && _lift == 0)
            Finish(true);
    }

    private void Sway(Vector3 step, float dt, float weight)
    {
        var direction = new Vector2(step.X, step.Z) / Mathf.Max(dt, 0.001f);
        var desired = (direction * 0.025f).LimitLength(0.16f);
        _angularSpeed += ((desired - _tilt) * 150 - _angularSpeed * 15) * dt;
        _tilt = (_tilt + _angularSpeed * dt).LimitLength(0.19f);
        _model.Rotation = new Vector3(_tilt.Y, 0, -_tilt.X) * weight;
        _gaze.CarryAim = new Vector2(_tilt.X, -_tilt.Y) * (weight * 4.5f);
    }

    private void Finish(bool animate)
    {
        RefreshLanding();
        _phase = Phase.Grounded;
        SetPhysicsProcess(false);
        _pet.GlobalPosition = _landing;
        _lift = 0;
        _tilt = _angularSpeed = _gaze.CarryAim = Vector2.Zero;
        _model.Rotation = Vector3.Zero;
        _motion.Set(Weight, 0f);
        _shadow.Hide();
        foreach (var (part, mode) in _shadows)
            part.CastShadow = mode;
        _travel.Land(animate);
        if (_bed != null)
        {
            var bed = _bed;
            _bed = null;
            bed.Settle();
            return;
        }
        if (animate)
        {
            _motion.PlayReaction("Settle");
            _sound.PlayAt("land", _landing);
        }
    }
}
