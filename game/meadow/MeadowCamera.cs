using Godot;
using Pets.Rules;

namespace Pets;

public partial class MeadowCamera : Camera3D
{
    private const float ReferenceAspect = 16f / 10f;
    private const float FollowRate = 6f;
    private readonly CloseForeground _foreground = new();
    private Node3D _target = null!;
    private Vector2 _halfSize;
    private Vector3 _home;
    private float _halfFovTangent;
    private bool _interacting;
    private const float Distance = 10.7f;
    private const float CloseTangent = 0.118f;
    private LeafTravel _travel = null!;
    private LeafGaze _gaze = null!;
    private float _pageOffset;
    private Vector3 _pathOffset;

    internal void FollowPath(Vector3 head, float t, int side)
    {
        float blend = Mathf.Sin(Mathf.Pi * t);
        _pathOffset = new Vector3(head.X * 0.6f + side * 0.32f, head.Y, head.Z * 0.48f) * blend;
    }

    internal void PanPage(float amount) => _pageOffset = amount;
    private TouchZones _touch = null!;
    private Basis _homeBasis;
    private float _bank;
    private Basis WideBasis => _homeBasis.Rotated(Vector3.Right,Mathf.DegToRad(-17.5f)*_bank);
    private Vector3 _wide, _focus, _correction;
    private float _yaw, _zoom, _roll, _nuzzle;
    private float _aspectScale = 1;
    private float _farFocus, _blurAmount;
    private bool _blur = true;
    private CameraAttributesPractical _lens = null!;

    internal void SetBlur(bool enabled)
    {
        _blur = enabled;
        UpdateBlur();
    }

    private void UpdateBlur()
    {
        bool active = _blur && _zoom > 0;
        _lens.DofBlurNearEnabled = _lens.DofBlurFarEnabled = active;
        _lens.DofBlurAmount = active ? _blurAmount * Mathf.SmoothStep(0, 1, _zoom) : 0;
    }

    internal ViewMode View { get; private set; }
    internal bool Transitioning => _zoom != (View.Close ? 1 : 0);
    internal bool Available => !_interacting && _travel.Resting;
    internal bool Stroking => _touch.Stroking;

    private LocationView _place = null!;

    internal void ResetView()
    {
        if (View.Close) SetClose(false);
        _foreground.Clear();
        _interacting = false;
        if (_zoom > 0) Transform = new(WideBasis, _wide);
        _zoom = _roll = _nuzzle = 0;
        _correction = Vector3.Zero;
        UpdateLens(0);
    }

    internal void Follow(Node3D target, LocationView place)
    {
        _target = target;
        _place = place;
        _halfSize = place.Area.HalfSize;
        _travel = target.GetNode<LeafTravel>("Travel");
        _gaze = target.GetNode<LeafGaze>("Gaze");
        _touch = target.GetNode<TouchZones>("Touch");
    }

    public override void _EnterTree()
    {
        if (_halfFovTangent == 0)
        {
            _home = _wide = Position;
            _homeBasis = Basis;
            _lens = (CameraAttributesPractical)Attributes;
            _farFocus = _lens.DofBlurFarDistance;
            _blurAmount = _lens.DofBlurAmount;
            _halfFovTangent = Mathf.Tan(Mathf.DegToRad(Fov / 2));
        }
        GetViewport().SizeChanged += FitView;
        FitView();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= FitView;

    internal void FrameGreeting(Vector3 offset, float zoom, float low = 0)
    {
        Position = _home + offset - Vector3.Up * (3.15f * low);
        Basis = _homeBasis.Rotated(Vector3.Right, Mathf.DegToRad(15f) * low);
        UpdateLens(zoom);
    }

    public void SetInteraction(bool active) => _interacting = active;

    internal void RestoreClose()
    {
        // Bone attachments still show the imported rest pose until the first skeleton update.
        SetClose(true, restoring: true);
        // Enter the saved framing before the first frame, without replaying the zoom.
        Compose(1);
    }

    public void SetClose(bool close) => SetClose(close, restoring: false);

    private void SetClose(bool close, bool restoring)
    {
        if (View.Close == close || (close && (!Available || Transitioning)))
            return;

        View = new(close);
        float angle = _travel.FramePet(close);
        if (!close)
            return;

        _wide = Position;
        _yaw = angle;
        var front = (Node3D)_target.FindChild("Body01", true, false);
        var tail = (Node3D)_target.FindChild("Body05", true, false);
        var center = front.GlobalPosition.Lerp(tail.GlobalPosition, 0.40f);
        if (restoring)
            center = _travel.Front.Lerp(_travel.Tail, 0.40f) with { Y = center.Y };
        _focus = GetParent<Node3D>().ToLocal(center) with { Y = _target.Position.Y + 0.91f };
        _foreground.Select(_place, center, _yaw);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (HOffset != 0 || _pageOffset != 0)
        {
            HOffset = Mathf.Lerp(HOffset, _pageOffset, 1 - Mathf.Exp(-21 * dt));
            if (_pageOffset == 0 && Mathf.Abs(HOffset) < 0.001f) HOffset = 0;
            _gaze.PageLook = Mathf.Clamp(HOffset * 0.85f, -0.75f, 0.75f);
        }
        if (View.Close || _zoom > 0)
        {
            if (!Transitioning)
                _foreground.FadeMoving(1);
            Compose(dt);
            return;
        }
        if (_interacting)
            return;

        var point = _target.Position;
        var offset = new Vector3(Edge(point.X / _halfSize.X) * 0.22f, 0,
            Edge(point.Z / _halfSize.Y) * 0.16f);
        // Raise the view at the spring so the pet does not hide the water.
        float goal = _place.Area.AtBank && !_place.Stage.Travel.InTransit ? 1 : 0;
        float weight = 1-Mathf.Exp(-FollowRate*dt);
        if (_bank!=goal)
        {
            _bank = Mathf.Lerp(_bank,goal,weight);
            if (Mathf.Abs(_bank-goal)<.001f) _bank = goal;
            Basis = WideBasis;
        }
        // Give the upper frames headroom without changing the lens or the easel view.
        offset += new Vector3(0,.96f,-.48f) * _place.Stage.Layout.InteriorBlend;
        Position = Position.Lerp(_home + offset + _pathOffset + new Vector3(0,2.45f,-3.55f)*goal, weight);
    }

    private void Compose(float dt)
    {
        bool moving = Transitioning;
        _zoom = Mathf.MoveToward(_zoom, View.Close ? 1 : 0, dt / 0.82f);
        float blend = Mathf.SmoothStep(0, 1, _zoom);
        float ease = 1 - Mathf.Exp(-9 * dt);
        float roll = Mathf.Lerp(_roll, _touch.Roll, ease);
        float nuzzle = Mathf.Lerp(_nuzzle, _touch.PettingHead ? 1 - roll : 0, ease);
        float pitch = Mathf.Lerp(0.13f, 0.56f, roll);
        var closeBasis = Basis.FromEuler(new Vector3(-pitch, _yaw, 0));
        var orientation = WideBasis.Slerp(closeBasis, blend);

        // Orbit the framing centre instead of cutting through the pet on a reverse angle.
        float distance = _wide.DistanceTo(_focus);
        var start = _wide - WideBasis.Z * distance;
        var pivot = start.Lerp(_focus - Vector3.Up * (0.16f * roll), blend);
        var origin = pivot + orientation.Z * Mathf.Lerp(distance, Distance - 0.46f * nuzzle, blend);
        var next = new Transform3D(orientation, origin);
        if (_interacting && View.Close)
        {
            if (!PinContact(next))
                return;
        }
        else
            _correction = _correction.Lerp(Vector3.Zero, ease);

        _roll = roll;
        _nuzzle = nuzzle;
        next.Origin += _correction * blend;
        Transform = next;
        if (moving)
        {
            _foreground.Fade(blend);
            UpdateLens(blend);
        }
    }

    // Preserve the pixel under the hand at the touched part's depth. Defer a
    // change that would need a large correction until the child releases.
    private bool PinContact(Transform3D next)
    {
        float depth = -ToLocal(_touch.Contact).Z;
        var contact = GetParent<Node3D>().ToLocal(ProjectPosition(_touch.Pointer, depth));
        var ray = Basis.Inverse() * (contact - Position);
        float nextDepth = (next.Origin - contact).Dot(next.Basis.Z);
        var shift = contact - next * (ray * (nextDepth / depth));
        if (shift.LengthSquared() > 0.32f * 0.32f)
            return false;
        _correction = shift;
        return true;
    }

    private static float Edge(float value) =>
        Mathf.Sign(value) * Mathf.SmoothStep(0.55f, 1, Mathf.Abs(value));

    private void FitView()
    {
        var size = GetViewport().GetVisibleRect().Size;
        if (size.X <= 0 || size.Y <= 0)
            return;

        _aspectScale = Mathf.Max(1, ReferenceAspect * size.Y / size.X);
        UpdateLens(Mathf.SmoothStep(0, 1, _zoom));
    }

    private void UpdateLens(float blend)
    {
        float tangent = Mathf.Lerp(_halfFovTangent, CloseTangent, blend);
        Fov = Mathf.RadToDeg(2 * Mathf.Atan(tangent * _aspectScale));
        _lens.DofBlurFarDistance = Mathf.Lerp(_farFocus, Distance + 1.25f, blend);
        UpdateBlur();
    }
}
