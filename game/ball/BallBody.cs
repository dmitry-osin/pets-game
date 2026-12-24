using Godot;
using Pets.Rules;

namespace Pets;

public partial class BallBody : CharacterBody3D
{
    // Screen centre in pixels, gesture speed in shorter viewport sides per second.
    [Signal] public delegate void ResolvedEventHandler(BallAction action, Vector2 point, Vector2 velocity);

    private const float Gravity = 16;
    private const float Friction = 2;
    private const float Ceiling = 2.85f;
    private const float MaxSpeed = 8.5f;
    private readonly BallState _state = new();
    private BallSpace _space = null!;
    private MeadowAudio _sound = null!;
    private Node3D _visual = null!;
    private MeshInstance3D _mesh = null!;
    private MeshInstance3D _shadow = null!;
    private BallAction _pending;
    private Vector3 _launchPoint, _impulse, _hand, _drop, _from;
    private float _landing, _squeeze, _impact, _distance;
    private bool _preparing, _checkCatch;

    internal event System.Action? RolledToLeaf;
    public bool IsHeld => _state.IsHeld;
    internal BallInput Control { get; private set; } = null!;
    internal bool Settled => !IsHeld && _pending == BallAction.Cancel && _landing == 0 &&
        Velocity == Vector3.Zero && GlobalPosition.Y <= Radius + 0.002f;
    internal float Front => _space.Front;
    internal float Radius { get; private set; }

    public override void _Ready()
    {
        Control = GetNode<BallInput>("Control");
        Radius = ((SphereShape3D)GetNode<CollisionShape3D>("Shape").Shape).Radius;
        _space = new(GetParent<LocationView>(), Radius);
        _sound = GetParent<LocationView>().Stage.Audio;
        _visual = GetNode<Node3D>("RedBall");
        _mesh = _visual.GetNode<MeshInstance3D>("StarBall");
        _mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _shadow = GetNode<MeshInstance3D>("../BallShadow");
        DrawBall(0);
    }

    public int Style { get; private set; }
    internal void Dress(BallId id)
    {
        Style=(int)id;
        CollectionView.Pattern(_mesh,Style);
    }

    internal MeadowPoint Capture()
    {
        // Pausing releases the hand before physics can consume the placement.
        bool placing = IsHeld || _pending == BallAction.Place || _landing > 0;
        var point = Settled ? GlobalPosition : _space.Landing(placing ? _drop : GlobalPosition);
        return new(point.X, point.Z);
    }

    internal void Restore(MeadowPoint point)
    {
        GlobalPosition = new(point.X, Radius, point.Z);
        Velocity = Vector3.Zero;
        DrawBall(0);
    }

    internal void Settle()
    {
        var ground = Capture();
        _pending = BallAction.Cancel;
        _landing = _impact = _squeeze = 0;
        _preparing = _checkCatch = false;
        Restore(ground);
    }

    internal void Catch()
    {
        _state.Catch();
        _pending = BallAction.Cancel;
        _drop = _hand = GlobalPosition;
        _landing = _impact = 0;
    }

    internal void PreparePop() => _preparing = true;

    internal void Drag(Vector3 hand, Vector3 drop)
    {
        _preparing = false;
        _hand = _space.Clamp(hand, Ceiling);
        _drop = drop;
    }

    internal void Release(BallAction action, Vector2 center, Vector2 speed)
    {
        var command = action == BallAction.Cancel ? _state.Interrupt() : _state.Release(action);
        _preparing = false;
        _squeeze = 0;
        _visual.Transform = Transform3D.Identity;
        Queue(command, ThrowVelocity(speed), _hand, _drop);
        EmitSignal(SignalName.Resolved, (int)action, center, speed);
    }

    private static Vector3 ThrowVelocity(Vector2 speed)
    {
        float power = Mathf.Min(speed.Length(), 3);
        var direction = new Vector3(speed.X, 0, speed.Y).Normalized();
        return direction * (2 + 2.15f * power) + Vector3.Up * (2.5f + power);
    }

    // Consume a single command on the physics clock. A later grab takes priority.
    public void Apply(BallAction action, Vector3 velocity) =>
        Queue(action, velocity, GlobalPosition, GlobalPosition);

    private void Queue(BallAction action, Vector3 velocity, Vector3 origin, Vector3 ground)
    {
        if (IsHeld || action == BallAction.Cancel)
            return;
        _pending = action;
        _impulse = velocity;
        _launchPoint = origin;
        _drop = ground;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (IsHeld)
        {
            Velocity = Vector3.Zero;
            GlobalPosition = _hand;
        }
        else if (!Settled)
        {
            _checkCatch = true;
            MoveFree(dt);
        }
        else if (_checkCatch && _space.WideView)
        {
            _checkCatch = false;
            Recover();
        }
        DrawBall(dt);
    }

    private void MoveFree(float dt)
    {
        if (_pending != BallAction.Cancel)
            Launch();
        if (_landing > 0)
            Lower(dt);
        else if (!Settled)
            Advance(dt);
    }

    private void Recover()
    {
        var safe = _space.Reachable(GlobalPosition);
        if (safe.IsEqualApprox(GlobalPosition))
            return;
        _from = GlobalPosition;
        _drop = safe;
        _landing = 1;
    }

    private void Launch()
    {
        _landing = 0;
        switch (_pending)
        {
            case BallAction.Place:
                _from = _launchPoint;
                _drop = _space.Landing(_drop);
                _landing = 1;
                Velocity = Vector3.Zero;
                break;
            case BallAction.RollToLeaf:
                // Stop on the camera side of the face so the next press can catch the ball.
                var goal = _space.Landing(_space.Head + Vector3.Back * 1.28f);
                var offset = (goal - GlobalPosition) * new Vector3(1, 0, 1);
                float distance = offset.Length();
                Velocity = offset.Normalized() * Mathf.Sqrt(2 * Friction * distance);
                if (distance > 0) RolledToLeaf?.Invoke();
                break;
            case BallAction.Pop:
                Velocity = Vector3.Up * 7.6f;
                break;
            case BallAction.Throw:
                GlobalPosition = _launchPoint;
                Velocity = _impulse.LimitLength(MaxSpeed);
                break;
        }
        _pending = BallAction.Cancel;
    }

    private void Lower(float dt)
    {
        _landing = Mathf.Max(0, _landing - dt / 0.20f);
        GlobalPosition = _drop.Lerp(_from, Mathf.SmoothStep(0, 1, _landing));
        if (_landing == 0) _sound.PlayAt("land", GlobalPosition, .6f);
    }

    private void Advance(float dt)
    {
        var start = GlobalPosition;
        bool rolling = start.Y <= Radius + 0.002f && Velocity.Y == 0;
        Velocity = rolling ? Velocity.MoveToward(Vector3.Zero, Friction * dt) : Velocity + Vector3.Down * (Gravity * dt);
        var hit = MoveAndCollide(Velocity * dt, false, 0.001f);
        if (hit != null)
            Bounce(hit.GetNormal());
        GlobalPosition = _space.Clamp(GlobalPosition, Ceiling);
        if (GlobalPosition.Y >= Ceiling && Velocity.Y > 0)
            Velocity = Velocity with { Y = 0 };
        if (GlobalPosition.Y < Radius + 0.04f)
            ClearGrass();

        var travel = (GlobalPosition - start) * new Vector3(1, 0, 1);
        if (!travel.IsZeroApprox())
        {
            _distance += travel.Length();
            var turn = new Quaternion(Vector3.Up.Cross(travel.Normalized()), travel.Length() / Radius);
            _mesh.Quaternion = (turn * _mesh.Quaternion).Normalized();
        }
    }

    private void Bounce(Vector3 normal)
    {
        float impact = -Velocity.Dot(normal);
        if (impact <= 0)
            return;
        if (normal.Y > 0.98f && impact < 0.85f)
        {
            // A flat prop top is not a permanent resting place.
            GlobalPosition = _space.Landing(GlobalPosition);
            Velocity = Velocity with { Y = 0 };
            return;
        }
        if (impact >= .85f)
            _sound.PlayAt(normal.Y > .6f ? "bounce" : "impact", GlobalPosition, Mathf.Clamp(impact / 6, .24f, 1));
        Velocity += normal * (impact * 1.53f);
        if (normal.Y > 0.6f)
            _impact = Mathf.Min(1, impact / 6);
    }

    private void ClearGrass()
    {
        var safe = _space.Landing(GlobalPosition, rolling: true) with { Y = GlobalPosition.Y };
        var correction = safe - GlobalPosition;
        if (correction.LengthSquared() < 0.000001f)
            return;
        GlobalPosition = safe;
        Bounce(correction.Normalized());
    }

    private void DrawBall(float dt)
    {
        _squeeze = Mathf.MoveToward(_squeeze, _preparing ? 1 : 0, dt / 0.14f);
        _impact = Mathf.Max(0, _impact - dt / 0.13f);
        float squeeze = Mathf.SmoothStep(0, 1, _squeeze);
        float stretch = Mathf.Clamp(Velocity.Y / 7, 0, 1);
        float height = 1 - 0.16f * squeeze - 0.21f * _impact + 0.1f * stretch;
        float width = 1 / Mathf.Sqrt(height);
        float bump = Mathf.Abs(Mathf.Sin(_distance * 6)) * Mathf.Min(1, Velocity.Length() / 3);
        float lift = Velocity.Y == 0 ? 0.025f * bump : Radius * (height - 1);
        _visual.Scale = new(width, height, width);
        _visual.Position = Vector3.Up * (0.18f * squeeze + lift);
        var position = GlobalPosition;
        float air = Mathf.Clamp((position.Y - Radius) / (Ceiling - Radius), 0, 1);
        _shadow.GlobalPosition = position with { Y = 0.012f };
        _shadow.Scale = new Vector3(0.63f, 1, 1) * (1 + 0.38f * air);
        _shadow.Transparency = Mathf.Max(_mesh.Transparency, 0.52f * air);
    }

    internal void Fade(float amount)
    {
        _mesh.Transparency = amount;
        if (amount > 0)
            _shadow.Transparency = Mathf.Max(_shadow.Transparency, amount);
    }
}
