using Godot;
using Pets.Rules;

namespace Pets;

public partial class PointerRouter : Node
{
    private readonly Gesture _gesture = new();
    private MeadowCamera _camera = null!;
    private PlayArea _area = null!;
    internal event System.Action<ulong>? Pressed;
    public event System.Action<Vector3>? GroundClicked;
    private Visitors _visitors = null!;
    internal bool CapturingVisitor { get; private set; }
    private Foliage _foliage = null!;
    private WorldPicker _picker = null!;
    private TouchZones _touch = null!;
    private LeafCarry _carry = null!;
    private Vector3 _pickup;
    private float _reach;
    private Vector3 _ground;
    private Vector2 _press;
    private Vector2 _lastPoint;
    private readonly PointerSpeed _speed = new(0);
    private BallBody _ball = null!;
    private float _scale;

    private BasketView _basket = null!;
    private FeedingView _feeding = null!;
    private CupView _cup = null!;
    private bool _holdingCup;
    private int _apple;

    public Target Selected => _cup.Choosing ? _cup.Target : _basket.Selected;
    // A confirmed selection survives. A physical drag or an offer at the mouth never resumes.
    internal MeadowChoice Choice => _cup.Choosing && _cup.Available && !_cup.Dragging && !_cup.Serving
        ? MeadowChoice.Cup : _basket.Choice;
    internal bool WideView => !_camera.View.Close && !_camera.Transitioning;

    internal bool LeafCovers(Vector3 point)
    {
        // Leave room for idle breathing and antenna movement around the catch point.
        var screen = _camera.UnprojectPosition(point);
        float margin = GetViewport().GetVisibleRect().Size.Y * 0.016f;
        bool Covered(Vector2 offset) => _picker.Pick(screen + offset * margin, default, out _).Kind == TargetKind.Leaf;
        return Covered(Vector2.Zero) || Covered(Vector2.Up) || Covered(Vector2.Down) ||
            Covered(Vector2.Left) || Covered(Vector2.Right);
    }

    private bool Choosing => _cup.Choosing || _basket.Choosing;
    public ulong CapturedId => _gesture.Owner.Id;
    public Intent CurrentIntent { get; private set; }
    public float EndSpeed => _speed.Value;

    public override void _Ready()
    {
        var meadow = GetParent<Meadow>();
        _camera = meadow.GetNode<MeadowCamera>("Camera");
        _area = meadow.GetNode<PlayArea>("PlayArea");
        var leaf = meadow.GetNode<Node3D>("Target");
        _touch = leaf.GetNode<TouchZones>("Touch");
        _carry = leaf.GetNode<LeafCarry>("Carry");
        _carry.Bind(_area, meadow.GetNode<Node3D>("LandingShadow"));
        _ball = meadow.GetNode<BallBody>("Ball");
        _picker = new WorldPicker(_camera, _area);
        _picker.Add(leaf, TargetKind.Leaf);
        _picker.Add(_ball, TargetKind.Object);
        _feeding = meadow.GetNode<FeedingView>("Feeding");
        _basket = meadow.GetNode<BasketView>("Basket");
        _picker.Add(_basket.GetNode<Node3D>("Willow"), TargetKind.Object);
        _cup = meadow.GetNode<CupView>("Cup");
        // The curved handles already include their openings in the pick boxes.
        _picker.Add(_cup.Model, TargetKind.Object, 0.024f);
        _foliage = meadow.GetNode<Foliage>("Foliage");
        _visitors = meadow.GetNode<Visitors>("Visitors");
        _visitors.RegisterTargets(_picker);
        _foliage.RegisterTargets(_picker);
        SetProcess(false);
    }

    private Target Pick(Vector2 point, out Vector3 ground)
    {
        var fruit = _camera.View.Close ? default : _basket.Pick(point);
        return _picker.Pick(point, Selected, out ground, fruit);
    }

    private bool Blocked(Target target) => !_camera.View.Allows(target.Kind) || _camera.Transitioning
        || (target.Kind == TargetKind.Leaf && _carry.Landing)
        || (target == _cup.Target && !_cup.Available);

    // Re-evaluate idle hits as objects move. A captured gesture always keeps its owner.
    internal Target Preview(Vector2 point)
    {
        if (_gesture.Active) return VisibleTarget(_gesture.Owner);
        var hit = Hover(point, out var floor);
        if (Choosing && !_feeding.Serving)
        {
            Vector3? goal = hit.Kind == TargetKind.Ground ? floor : null;
            Vector3? pet = hit.Kind == TargetKind.Leaf ? _carry.GetParent<Node3D>().GlobalPosition : null;
            if (_cup.Choosing)
                _cup.Preview(goal, pet);
            else
                _basket.Preview(goal, pet);
        }
        return hit;
    }

    private Target Hover(Vector2 point, out Vector3 floor)
    {
        floor = default;
        if (GetViewport().GuiGetHoveredControl() is BaseButton button && !button.Disabled)
            return new(TargetKind.Panel, button.GetInstanceId());
        if (GetTree().Paused) return default;
        var hit = Pick(point, out floor);
        return Blocked(hit) ? default : VisibleTarget(hit);
    }

    private Target VisibleTarget(Target hit)
    {
        if (hit.Kind == TargetKind.Object && hit.Id != _ball.GetInstanceId() &&
            hit != _cup.Target && _basket.Identify(hit) == 0)
            return default;
        return hit;
    }

    internal Zone PreviewZone(Vector2 point) =>
        _gesture.Active ? _touch.ContactZone : _touch.Preview(_camera, point);

    // Only the first press waits for the UI to decline it.
    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventMouseMotion motion && WideView && !_gesture.Active)
        {
            var hit = Pick(motion.Position, out var point);
            if (hit.Kind == TargetKind.Ground)
                _foliage.Touch(point, 0.34f);
            else if (hit.Kind == TargetKind.Decoration)
                _foliage.Brush(hit.Id);
            return;
        }
        if (input is not InputEventMouseButton mouse || !input.IsActionPressed("primary"))
            return;

        long now = (long)Time.GetTicksMsec();
        var target = Pick(mouse.Position, out _ground);
        if (Blocked(target))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (target.Kind == TargetKind.None)
            return;

        var size = GetViewport().GetVisibleRect().Size;
        _scale = 1f / Mathf.Min(size.X, size.Y);
        _press = _lastPoint = mouse.Position;
        _speed.Reset(now);
        _apple = _basket.Identify(target);
        _holdingCup = target == _cup.Target;
        CapturingVisitor = _visitors.Owns(target.Id);
        if (!CapturingVisitor && _feeding.Serving)
        {
            bool grabbedItem = target == Selected;
            _feeding.Withdraw();
            if (!grabbedItem)
                CancelChoice(target.Kind is TargetKind.Ground or TargetKind.Decoration);
        }
        Pressed?.Invoke(target.Id);
        _gesture.Begin(target, now, _camera.View);
        if (target.Id == _ball.GetInstanceId())
        {
            CancelChoice();
            _ball.Control.Press(_press);
        }
        if (target.Kind == TargetKind.Leaf)
            _touch.Begin(_camera, _press);
        CurrentIntent = Intent.Pending;
        _camera.SetInteraction(true);
        SetProcess(true);
        GetViewport().SetInputAsHandled();
    }

    // A captured release must reach its owner before GUI hit testing.
    public override void _Input(InputEvent input)
    {
        if (!_gesture.Active)
        {
            if (Choosing && (input.IsActionPressed("back") || input.IsActionPressed("cancel")))
            {
                _feeding.Withdraw();
                CancelChoice();
                GetViewport().SetInputAsHandled();
                return;
            }
            // Esc must leave the nested view before the pause menu handles it.
            if (_camera.View.Close && (input.IsActionPressed("back") || input.IsActionPressed("cancel")))
            {
                _camera.SetClose(false);
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (input is InputEventMouseButton release && input.IsActionReleased("primary") &&
            !GetViewport().GetVisibleRect().HasPoint(release.Position))
            Cancel(interrupted: true);
        else if (input.IsCanceled() || input.IsActionPressed("cancel") || input.IsActionPressed("back"))
            Cancel();
        else if (input is InputEventMouseMotion motion)
            Advance(motion.Position, false);
        else if (input is InputEventMouseButton mouse && input.IsActionReleased("primary"))
            Advance(mouse.Position, true);
        else if (!input.IsActionPressed("primary"))
            return;

        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta) => Advance(_lastPoint, false);

    public override void _Notification(int what)
    {
        if (what == NotificationPaused || what == NotificationWMWindowFocusOut)
            Cancel(interrupted: true);
    }

    private void Advance(Vector2 point, bool released)
    {
        if (_holdingCup && !_cup.Available)
        {
            // The final sip ends this press even if the child holds through refill.
            _gesture.Cancel();
            CurrentIntent = Intent.None;
            EndCapture();
            return;
        }
        long now = (long)Time.GetTicksMsec();
        var step = (point - _lastPoint) * _scale;
        _speed.Sample(now, step.X, step.Y);
        _lastPoint = point;
        var owner = _gesture.Owner;
        bool carrying = _gesture.Carrying;
        CurrentIntent = _gesture.Advance(now, _press.DistanceTo(point) * _scale, released);
        if (owner.Id == _ball.GetInstanceId())
        {
            if (released)
            {
                ReleaseBall();
                EndCapture();
            }
            else
                _ball.Control.Preview(CurrentIntent, _gesture.Moved, point);
            return;
        }

        if (_holdingCup || _apple != 0)
            MoveTreat(point, released);
        else if (carrying || _gesture.Carrying)
            Carry(point, carrying, released);
        else if (owner.Kind == TargetKind.Leaf && !(CurrentIntent == Intent.Click && Choosing))
            _touch.UpdateContact(CurrentIntent, point);
        if (!released)
            return;

        if (CurrentIntent == Intent.Click && _apple == 0 && !_holdingCup)
            ClickScene(owner);

        EndCapture();
    }

    private void ReleaseBall()
    {
        var velocity = _speed.Velocity;
        _ball.Control.Release(CurrentIntent, _gesture.Moved, _lastPoint, new(velocity.X, velocity.Y));
    }

    private void CancelChoice(bool retain = false)
    {
        if (!retain)
            _cup.Cancel();
        _basket.Cancel(retain);
    }

    private void MoveTreat(Vector2 point, bool released)
    {
        if (_holdingCup)
            _basket.Cancel();
        else if (_basket.Exists(_apple))
            _cup.Cancel();
        else
            return; // A held fruit disappeared on the last bite.

        if (_gesture.Moved)
        {
            bool near = _feeding.NearMouth(point);
            if (!near || released)
                _feeding.Withdraw();
            if (!_feeding.Serving)
            {
                if (_holdingCup)
                    _cup.Drag(point);
                else
                    _basket.Drag(_apple, point);
            }
            if (near && !released && !_carry.Landing)
                _feeding.Offer();
        }
        if (released)
            ReleaseTreat();
    }

    private void ReleaseTreat()
    {
        if (_holdingCup)
        {
            if (_cup.Dragging)
                _cup.Cancel();
            else
                _cup.Click();
            return;
        }
        if (_basket.Dragging)
            _basket.Release();
        else
            _basket.Click(_apple);
    }

    private void ClickScene(Target owner)
    {
        if (CapturingVisitor)
        {
            _visitors.Interact(owner);
            return;
        }
        if (owner.Kind == TargetKind.Leaf && Choosing)
        {
            _feeding.Offer();
            return;
        }
        if (owner.Kind == TargetKind.Decoration)
            _foliage.Click(owner.Id);
        if (owner.Kind == TargetKind.Object)
            CancelChoice();
        if (owner.Kind != TargetKind.Ground)
            return;
        if (_cup.Choosing)
            _cup.Place(_ground);
        else if (_basket.Choosing)
            _basket.Place(_ground);
        else
        {
            _foliage.Touch(_ground, 0.38f);
            GroundClicked?.Invoke(_ground);
        }
    }

    private void Carry(Vector2 point, bool alreadyHeld, bool released)
    {
        if (!alreadyHeld)
        {
            _reach = 0;
            _pickup = _carry.GetParent<Node3D>().GlobalPosition;
            _feeding.BeforeLift();
            CancelChoice();
            _carry.Lift();
        }

        // Keep a still pickup over the starting spot, then guide the landing
        // shadow under the pointer as the child moves away.
        var screen = point.Clamp(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        var floor = new Plane(_area.GlobalBasis.Y, _area.GlobalPosition);
        var hit = floor.IntersectsRay(_camera.ProjectRayOrigin(screen), _camera.ProjectRayNormal(screen));
        if (hit.HasValue)
        {
            float reach = Mathf.SmoothStep(Gesture.MoveTolerance, 0.1f, point.DistanceTo(_press) * _scale);
            _reach = Mathf.Max(_reach, reach);
            _carry.Follow(_pickup.Lerp(hit.Value, _reach));
        }
        if (released)
            _carry.Land();
    }

    private void Cancel(bool interrupted = false)
    {
        if (!_gesture.Active)
            return;

        if (_gesture.Owner.Id == _ball.GetInstanceId())
            _ball.Control.Release(Intent.None, false, _lastPoint, Vector2.Zero);
        if (_gesture.Carrying)
            _carry.Land();
        if (!CapturingVisitor)
        {
            _feeding.Withdraw();
            if (!interrupted || _cup.Dragging) _cup.Cancel(immediately: interrupted);
            _basket.Cancel(retain: interrupted);
        }
        _gesture.Cancel();
        CurrentIntent = Intent.None;
        _speed.Reset(0);
        EndCapture();
    }

    private void EndCapture()
    {
        CapturingVisitor = false;
        _touch.End();
        _camera.SetInteraction(false);
        SetProcess(false);
    }
}
