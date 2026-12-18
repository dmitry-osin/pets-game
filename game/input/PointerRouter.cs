using Godot;
using Pets.Rules;

namespace Pets;

public partial class PointerRouter : Node
{
    private readonly Gesture _gesture = new();
    private MeadowCamera _camera = null!;
    private PlayArea _area = null!;
    public event System.Action<Vector3>? GroundClicked;
    private WorldPicker _picker = null!;
    private TouchZones _touch = null!;
    private LeafCarry _carry = null!;
    private Vector3 _pickup;
    private float _reach;
    private Vector3 _ground;
    private Vector2 _press;
    private Vector2 _lastPoint;
    private PointerSpeed _speed;
    private float _scale;

    private BasketView _basket = null!;
    private FeedingView _feeding = null!;
    private int _apple;

    public Target Selected => _basket.Selected;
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
        var ball = meadow.GetNode<Node3D>("Ball");
        _picker = new WorldPicker(_camera, _area);
        _picker.Add(leaf, TargetKind.Leaf);
        _picker.Add(ball, TargetKind.Object);
        _feeding = meadow.GetNode<FeedingView>("Feeding");
        _basket = meadow.GetNode<BasketView>("Basket");
        _picker.Add(_basket.GetNode<Node3D>("Willow"), TargetKind.Object);
        _picker.Add(_area.GetNode<Node3D>("Obstacles/Cup"), TargetKind.Object);
        _picker.Add(_area.GetNode<Node3D>("Obstacles/Bush"), TargetKind.Decoration);
        SetProcess(false);
    }

    // Only the first press waits for the UI to decline it.
    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventMouseButton mouse || !input.IsActionPressed("primary"))
            return;

        long now = (long)Time.GetTicksMsec();
        var fruit = _camera.View.Close ? default : _basket.Pick(mouse.Position);
        var target = _picker.Pick(mouse.Position, Selected, out _ground, fruit);
        if (!_camera.View.Allows(target.Kind) || _camera.Transitioning || (target.Kind == TargetKind.Leaf && _carry.Landing))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (target.Kind == TargetKind.None)
            return;

        var size = GetViewport().GetVisibleRect().Size;
        _scale = 1f / Mathf.Min(size.X, size.Y);
        _press = _lastPoint = mouse.Position;
        _speed = new PointerSpeed(now);
        _apple = _basket.Identify(target);
        if (_basket.Serving)
        {
            bool grabbedFruit = target == Selected;
            _feeding.Withdraw();
            if (!grabbedFruit)
                _basket.Cancel(retain: target.Kind is TargetKind.Ground or TargetKind.Decoration);
        }
        _gesture.Begin(target, now, _camera.View);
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
            if (_basket.Choosing && !_basket.Serving && input is InputEventMouseMotion hover)
            {
                var hit = _picker.Pick(hover.Position, Selected, out var floor, _basket.Pick(hover.Position));
                _basket.Preview(hit.Kind == TargetKind.Ground ? floor : null);
            }
            if (_basket.Choosing && (input.IsActionPressed("back") || input.IsActionPressed("cancel")))
            {
                _feeding.Withdraw();
                _basket.Cancel();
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

        if (input.IsCanceled() || input.IsActionPressed("cancel") || input.IsActionPressed("back"))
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
        long now = (long)Time.GetTicksMsec();
        _speed.Sample(now, _lastPoint.DistanceTo(point) * _scale);
        _lastPoint = point;
        var owner = _gesture.Owner;
        bool carrying = _gesture.Carrying;
        CurrentIntent = _gesture.Advance(now, _press.DistanceTo(point) * _scale, released);
        if (_apple != 0)
            MoveFruit(point, released);
        else if (carrying || _gesture.Carrying)
            Carry(point, carrying, released);
        else if (owner.Kind == TargetKind.Leaf && !(CurrentIntent == Intent.Click && _basket.Choosing))
            _touch.UpdateContact(CurrentIntent, point);
        if (!released)
            return;

        if (CurrentIntent == Intent.Click && _apple == 0)
            ClickScene(owner);

        EndCapture();
    }

    private void MoveFruit(Vector2 point, bool released)
    {
        // A held fruit may have disappeared on the last bite before release.
        if (!_basket.Exists(_apple))
            return;
        if (_gesture.Moved)
        {
            bool near = _feeding.NearMouth(point);
            if (!near || released)
                _feeding.Withdraw();
            if (!_basket.Serving)
                _basket.Drag(_apple, point);
            if (near && !released && !_carry.Landing)
                _feeding.Offer();
        }
        if (!released)
            return;
        if (_basket.Dragging)
            _basket.Release();
        else
            _basket.Click(_apple);
    }

    private void ClickScene(Target owner)
    {
        if (owner.Kind == TargetKind.Leaf && _basket.Choosing)
        {
            _feeding.Offer();
            return;
        }
        if (owner.Kind == TargetKind.Object)
            _basket.Cancel();
        if (owner.Kind != TargetKind.Ground)
            return;
        if (_basket.Choosing)
            _basket.Place(_ground);
        else
            GroundClicked?.Invoke(_ground);
    }

    private void Carry(Vector2 point, bool alreadyHeld, bool released)
    {
        if (!alreadyHeld)
        {
            _reach = 0;
            _pickup = _carry.GetParent<Node3D>().GlobalPosition;
            _feeding.BeforeLift();
            _basket.Cancel();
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

        if (_gesture.Carrying)
            _carry.Land();
        _feeding.Withdraw();
        if (_basket.Choosing)
            _basket.Cancel(retain: interrupted);
        _gesture.Cancel();
        CurrentIntent = Intent.None;
        _speed = default;
        EndCapture();
    }

    private void EndCapture()
    {
        _touch.End();
        _camera.SetInteraction(false);
        SetProcess(false);
    }
}
