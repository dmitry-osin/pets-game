using Godot;

namespace Pets;

public partial class LeafGaze : Node
{
    private readonly LookPose _pose = new();
    private Node3D _nose = null!;
    private LeafFace _face = null!;
    private Vector2? _pointer;
    private Vector3? _target;
    private float _still;
    private float _attending;
    private float _near;
    private bool _sniffed;
    private Vector2 _eyeTarget;
    private float _splashTime;
    internal void Splash() => _splashTime = .56f;

    internal Vector3 Nose => _nose.GlobalPosition;
    internal Vector2? ArtAim { get; set; }
    internal Vector3? Firefly { get; set; }
    internal int Perched { get; set; } = -1;
    internal Vector3? GardenTarget { get; set; }
    internal float? FrogRise { get; set; }
    public bool WatchingGarden => GardenTarget.HasValue;
    internal Vector3? BallTarget { get; set; }
    internal Vector2? FruitAim { get; set; }
    internal Vector2? BasketAim { get; set; }
    internal float Shake { get; set; }
    internal float DrinkLift { get; set; }
    internal float Reach { get; set; }
    internal Vector2 CarryAim { get; set; }
    internal Vector2 HomeGlance { get; set; }
    internal Vector2 Curiosity { get; set; }
    internal bool AttendingPointer => _pointer.HasValue && _attending > 0;
    internal float Glance { get; set; }
    internal float PageLook { get; set; }

    public override void _Ready()
    {
        _face = GetNode<LeafFace>("../Face");
        var model = GetNode("../Model");
        _nose = (Node3D)model.FindChild("Nose", true, false);
        var skeleton = (Skeleton3D)model.FindChild("Skeleton3D", true, false);
        skeleton.AddChild(_pose);
    }

    // A world target can also be supplied by an activity without simulating input.
    public void Observe(Vector3? target)
    {
        _pointer = null;
        if (target.HasValue && (!_target.HasValue || _target.Value.DistanceTo(target.Value) > 0.01f))
            _still = 0;
        _target = target;
        if (target is null)
            ResetAttention();
    }

    // The router owns subsequent drag events, so end hover before it captures the press.
    public override void _Input(InputEvent input)
    {
        if (_pointer.HasValue && input.IsActionPressed("primary"))
            Observe(null);
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventMouseMotion motion || motion.ButtonMask != 0)
            return;

        if (!GetViewport().GetVisibleRect().HasPoint(motion.Position))
        {
            Observe(null);
            return;
        }

        if (!_pointer.HasValue || _pointer.Value.DistanceSquaredTo(motion.Position) >= 1)
        {
            _target = null;
            _pointer = motion.Position;
            _still = 0;
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseExit || what == NotificationWMWindowFocusOut || what == NotificationPaused)
            Observe(null);
    }

    private Vector3? Offset()
    {
        if (!_pointer.HasValue && !_target.HasValue)
            return null;

        var camera = GetViewport().GetCamera3D();
        var nose = _nose.GlobalPosition;
        if (_pointer is Vector2 mouse && camera != null && !camera.IsPositionBehind(nose))
        {
            // Compare at the depth of the nose so the response scales with the view.
            var point = camera.ProjectPosition(mouse, -camera.ToLocal(nose).Z);
            var view = camera.GlobalBasis.Inverse() * (point - nose);
            return new Vector3(view.X, view.Y, 0);
        }
        if (_target is not Vector3 target)
            return null;

        var local = GetParent<Node3D>().GlobalBasis.Inverse() * (target - nose);
        return local.Z < -0.75f ? null : local;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _still += dt;
        // Discard hover during the jump so it cannot pull the eyes back after landing.
        if (FrogRise.HasValue) _pointer = null;
        var offset = Offset();
        float distance = offset?.Length() ?? float.PositiveInfinity;
        float interest = (1 - Mathf.SmoothStep(1.35f, 2.45f, distance))
            * (1 - Mathf.SmoothStep(1.2f, 2.8f, _still));
        if (BasketAim.HasValue || FruitAim.HasValue || BallTarget.HasValue || Firefly.HasValue || ArtAim.HasValue)
            interest = 1;
        else
            UpdateCues(distance, interest, dt);

        // A route glance is a local direction, not a nearby object to sniff.
        // Leave the pointer in control until its attention fades.
        var aim = FruitAim ?? (BallTarget is Vector3 ball ? Track(ball) : AimAt(offset.GetValueOrDefault()) * interest);
        if (BasketAim is Vector2 basket)
        {
            float side = GetViewport().GetCamera3D().GlobalBasis.X.Dot(_nose.GlobalBasis.X.Normalized());
            aim = new Vector2(basket.X * side, basket.Y);
        }
        if (CarryAim != Vector2.Zero)
        {
            var right = GetViewport().GetCamera3D().GlobalBasis.X;
            aim += new Vector2(CarryAim.X * right.Dot(_nose.GlobalBasis.X.Normalized()), CarryAim.Y);
        }
        if (BasketAim == null && FruitAim == null && BallTarget == null)
        {
            var glance = GardenTarget is Vector3 plant ? Track(plant) : Curiosity;
            // From the near bank the same jump subtends a smaller vertical angle.
            if (FrogRise is float arc && glance.Y > 0)
                glance.Y = Mathf.Max(glance.Y, .9f * arc);
            aim += (HomeGlance != Vector2.Zero ? HomeGlance : glance) * (1 - interest);
        }
        aim.X += Glance * (1 - interest);
        if (PageLook != 0)
        {
            float side = GetViewport().GetCamera3D().GlobalBasis.X.Dot(_nose.GlobalBasis.X.Normalized());
            aim = new Vector2(PageLook * side, Mathf.Abs(PageLook) * 0.28f);
        }
        if (Firefly is Vector3 bug)
        {
            aim = Perched switch
            {
                0 => new(0, -.35f),
                1 => new(.5f, .95f),
                2 => new(-.5f, .95f),
                _ => Track(bug)
            };
        }
        if (ArtAim is Vector2 art) aim = art;
        float quick = 1 - Mathf.Exp(-15 * dt);
        _face.Converge = Mathf.Lerp(_face.Converge, Perched == 0 ? .9f : 0, quick);
        float wiggle = .18f * Mathf.Sin(22 * _still);
        _pose.Wiggle = new(Perched == 1 ? wiggle : 0, Perched == 2 ? wiggle : 0);
        _eyeTarget = _eyeTarget.MoveToward(aim, 7 * dt);
        _face.Look = _face.Look.Lerp(_eyeTarget, quick);
        _face.Interest = Mathf.Lerp(_face.Interest, interest, quick);
        _pose.Feelers = _face.Look + Vector2.Right * (_face.TartShake * 3);
        _splashTime = Mathf.Max(0, _splashTime - dt);
        float twitch = Mathf.Sin(29 * _splashTime) * _splashTime;
        _pose.Alert = _face.Interest + 1.8f * twitch;
        float follow = 1 - Mathf.Exp(-5 * dt);
        float lead = Firefly.HasValue || ArtAim.HasValue ? 1 : Mathf.SmoothStep(0.08f, 0.23f, _attending);
        var headAim = aim * Mathf.Lerp(1, lead, interest);
        headAim.Y += 1.5f * (FrogRise ?? 0);
        _pose.Aim = _pose.Aim.Lerp(headAim, follow);
        _pose.Lift = Mathf.Lerp(_pose.Lift, interest * lead, follow);
        _pose.Sniff = _face.Sniff;
        _pose.Shake = Shake + _face.TartShake;
        _pose.DrinkLift = Mathf.Lerp(_pose.DrinkLift, DrinkLift, quick);
        _pose.Reach = Mathf.Lerp(_pose.Reach, Reach, quick);
    }

    internal Vector2 Track(Vector3 point)
    {
        var offset = point - _nose.GlobalPosition;
        float side = offset.Dot(_nose.GlobalBasis.X.Normalized());
        float depth = Mathf.Max(0.65f, offset.Length() * 0.58f);
        return new Vector2(side, offset.Y).LimitLength(depth) / depth;
    }

    private Vector2 AimAt(Vector3 direction)
    {
        if (direction.IsZeroApprox())
            return Vector2.Zero;

        var aim = (new Vector2(direction.X, direction.Y) / 0.82f).LimitLength();
        // Screen right becomes the pet's left when it faces away.
        var right = _pointer.HasValue ? GetViewport().GetCamera3D()?.GlobalBasis.X
            : GetParent<Node3D>().GlobalBasis.X;
        if (right.HasValue)
            aim.X *= right.Value.Dot(_nose.GlobalBasis.X.Normalized());
        return aim;
    }

    private void ResetAttention()
    {
        _attending = _near = 0;
        _sniffed = false;
    }

    private void UpdateCues(float distance, float interest, float dt)
    {
        if (interest <= 0.05f)
        {
            ResetAttention();
            return;
        }

        if (_attending == 0)
            _face.React("Surprise");
        _attending += dt;
        if (distance > 0.42f)
            _sniffed = false;
        _near = distance < 0.25f ? _near + dt : 0;
        if (!_sniffed && _near >= 0.28f)
        {
            _sniffed = true;
            _face.React("Sniff");
            _face.React("Smile");
        }
    }

    // Applied after locomotion. Godot restores the base pose between evaluations.
    internal partial class LookPose : SkeletonModifier3D
    {
        public Vector2 Feelers, Wiggle;
        public float Alert;
        public Vector2 Aim;
        public float Lift;
        public float Sniff, Reach, DrinkLift, Shake;
        private int _skull;
        private int _left;
        private int _right;

        public override void _Ready()
        {
            var skeleton = GetSkeleton();
            _skull = skeleton.FindBone("Skull");
            _left = skeleton.FindBone("AntennaL");
            _right = skeleton.FindBone("AntennaR");
        }

        public override void _ProcessModificationWithDelta(double delta)
        {
            var rig = GetSkeleton();
            // The imported rig uses local +Z up and -Y forward.
            var lift = new Vector3(0, -0.028f * Lift - 0.065f * Sniff - 0.092f * Reach, 0.058f * Lift + 0.014f * Sniff - 0.034f * Reach);
            lift.Z += 0.145f * DrinkLift;
            rig.SetBonePosePosition(_skull, rig.GetBonePosePosition(_skull) + lift);
            var tilt = new Vector3(-0.13f * DrinkLift - 0.15f * Aim.Y - 0.06f * Lift, 0.10f * Aim.X, 0.37f * Aim.X + Shake);
            Rotate(rig, _skull, tilt);
            var flick = new Vector3(0.2f * Alert - 0.12f * Feelers.Y, 0.3f * Feelers.X, 0);
            Rotate(rig, _left, flick + Vector3.Back * Wiggle.X + Vector3.Up * (0.12f * Alert));
            Rotate(rig, _right, flick + Vector3.Back * Wiggle.Y - Vector3.Up * (0.12f * Alert));
        }

        private static void Rotate(Skeleton3D rig, int bone, Vector3 angles) =>
            rig.SetBonePoseRotation(bone, Quaternion.FromEuler(angles) * rig.GetBonePoseRotation(bone));
    }
}
