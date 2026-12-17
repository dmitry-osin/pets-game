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
        var offset = Offset();
        float distance = offset?.Length() ?? float.PositiveInfinity;
        float interest = (1 - Mathf.SmoothStep(1.35f, 2.45f, distance))
            * (1 - Mathf.SmoothStep(1.2f, 2.8f, _still));
        UpdateCues(distance, interest, dt);

        var direction = offset.GetValueOrDefault();
        var aim = (new Vector2(direction.X, direction.Y) / 0.82f).LimitLength() * interest;
        float quick = 1 - Mathf.Exp(-15 * dt);
        _face.Look = _face.Look.Lerp(aim, quick);
        _face.Interest = Mathf.Lerp(_face.Interest, interest, quick);
        _pose.Feelers = _face.Look;
        _pose.Alert = _face.Interest;
        float follow = 1 - Mathf.Exp(-5 * dt);
        float lead = Mathf.SmoothStep(0.08f, 0.23f, _attending);
        _pose.Aim = _pose.Aim.Lerp(aim * lead, follow);
        _pose.Lift = Mathf.Lerp(_pose.Lift, interest * lead, follow);
        _pose.Sniff = _face.Sniff;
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
    private partial class LookPose : SkeletonModifier3D
    {
        public Vector2 Feelers;
        public float Alert;
        public Vector2 Aim;
        public float Lift;
        public float Sniff;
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
            var lift = new Vector3(0, -0.028f * Lift - 0.065f * Sniff, 0.058f * Lift + 0.014f * Sniff);
            rig.SetBonePosePosition(_skull, rig.GetBonePosePosition(_skull) + lift);
            var tilt = new Vector3(-0.15f * Aim.Y - 0.06f * Lift, 0.10f * Aim.X, 0.37f * Aim.X);
            Rotate(rig, _skull, tilt);
            var flick = new Vector3(0.2f * Alert - 0.12f * Feelers.Y, 0.3f * Feelers.X, 0);
            Rotate(rig, _left, flick + Vector3.Up * (0.12f * Alert));
            Rotate(rig, _right, flick - Vector3.Up * (0.12f * Alert));
        }

        private static void Rotate(Skeleton3D rig, int bone, Vector3 angles) =>
            rig.SetBonePoseRotation(bone, Quaternion.FromEuler(angles) * rig.GetBonePoseRotation(bone));
    }
}
