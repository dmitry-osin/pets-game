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
    private Vector3 _ground;
    private Vector2 _press;
    private Vector2 _lastPoint;
    private PointerSpeed _speed;
    private float _scale;

    public Target Selected { get; set; }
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
        var ball = meadow.GetNode<Node3D>("Ball");
        _picker = new WorldPicker(_camera, _area);
        _picker.Add(leaf, TargetKind.Leaf);
        _picker.Add(ball, TargetKind.Object);
        _picker.Add(_area.GetNode<Node3D>("Obstacles/Basket"), TargetKind.Object);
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
        var target = _picker.Pick(mouse.Position, Selected, out _ground);
        if (target.Kind == TargetKind.None)
            return;

        var size = GetViewport().GetVisibleRect().Size;
        _scale = 1f / Mathf.Min(size.X, size.Y);
        _press = _lastPoint = mouse.Position;
        _speed = new PointerSpeed(now);
        _gesture.Begin(target, now);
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
            return;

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
            Cancel();
    }

    private void Advance(Vector2 point, bool released)
    {
        long now = (long)Time.GetTicksMsec();
        _speed.Sample(now, _lastPoint.DistanceTo(point) * _scale);
        _lastPoint = point;
        var owner = _gesture.Owner;
        CurrentIntent = _gesture.Advance(now, _press.DistanceTo(point) * _scale, released);
        if (owner.Kind == TargetKind.Leaf)
            _touch.UpdateContact(CurrentIntent, point);
        if (!released)
            return;

        if (owner.Kind == TargetKind.Ground && CurrentIntent == Intent.Click)
            GroundClicked?.Invoke(_ground);

        EndCapture();
    }

    private void Cancel()
    {
        if (!_gesture.Active)
            return;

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
