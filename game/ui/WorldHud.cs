using Godot;
using Pets.Rules;

namespace Pets;

public partial class WorldHud : CanvasLayer
{
    private readonly PageGesture _page = new();
    private readonly PageWheel _wheel = new();
    private readonly PointerSpeed _speed = new(0);
    private WorldStage _world = null!;
    private TextureButton _left = null!, _right = null!;
    private Vector2 _press, _last;
    private float _width;
    private long _trip;
    private float _elapsed, _from, _direction;
    private bool _steering;

    internal bool Tracking => _page.Active;
    private bool Available => _world.Pointer.CanProcess() && _world.Pointer.WideView || _trip != 0;
    private bool Busy => _world.Pointer.CapturedId != 0 ||
        _steering || (_trip == 0 && !_world.Pointer.PageFree);

    public override void _Ready()
    {
        _left = GetNode<TextureButton>("Previous");
        _right = GetNode<TextureButton>("Next");
        _left.Pressed += Previous;
        _right.Pressed += Next;
        GetViewport().SizeChanged += Layout;
        Layout();
    }

    internal void Bind(WorldStage world)
    {
        _world = world;
        world.Pointer.Pages = this;
        world.TreeExiting += Unbind;
        world.Travel.Stopped += ShowStop;
        if (world.Travel.Current != Location.Meadow) world.ShowStandIn(world.Travel.Current);
    }

    private void Unbind()
    {
        _world.TreeExiting -= Unbind;
        _world.Travel.Stopped -= ShowStop;
        _world.Pointer.Pages = null;
        _trip = 0;
        CancelSwipe();
        Hide();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Layout;
        _left.Pressed -= Previous;
        _right.Pressed -= Next;
        RequestReady();
    }

    private void Layout()
    {
        var size = GetViewport().GetVisibleRect().Size;
        float side = Mathf.Clamp(size.Y * 0.114f, 68, 148);
        float inset = Mathf.Max(14, size.X * 0.016f);
        _left.Size = _right.Size = new(side, side);
        _left.PivotOffset = _right.PivotOffset = _left.Size * 0.5f;
        _left.Position = new(inset, (size.Y - side) / 2);
        _right.Position = new(size.X - side - inset, _left.Position.Y);
    }

    private void Previous() => Step(-1);
    private void Next() => Step(1);

    internal void Step(int direction)
    {
        if (direction == 0 || !Available || Busy) return;
        var travel = _world.Travel;
        var target = WorldRoute.Step(travel.Target, direction);
        long trip = travel.Confirm(target, TravelSource.Manual);
        if (trip == 0) return;
        _trip = trip;
        _from = _world.Camera.HOffset;
        _direction = direction;
        _elapsed = 0;
    }

    private void ShowStop(Location location, bool spring, bool firstVisit)
    {
        _trip = 0;
        _world.Camera.PanPage(0);
        _world.ShowStandIn(location);
    }

    internal void BeginSwipe(TargetKind owner, Vector2 point, bool free)
    {
        _page.Begin(owner, free);
        if (!Tracking) return;
        _width = GetViewport().GetVisibleRect().Size.X;
        _press = _last = point;
        _speed.Reset((long)Time.GetTicksMsec());
    }

    internal int Drag(Vector2 point, bool released)
    {
        float dx = (point.X - _press.X) / _width;
        _page.CheckAxis(dx, (point.Y - _press.Y) / _width);
        _speed.Sample((long)Time.GetTicksMsec(), (point.X - _last.X) / _width);
        _last = point;
        var intent = _page.Update(dx, _speed.Velocity.X, released);
        _world.Camera.PanPage(intent.Preview * 1.15f);
        return intent.Direction;
    }

    internal void CancelSwipe()
    {
        _steering = false;
        _page.Cancel();
        _world.Camera.PanPage(0);
    }

    public override void _Notification(int what)
    {
        if (_steering && (what == NotificationPaused || what == NotificationWMWindowFocusOut)) CancelSwipe();
    }

    // Only the HUD remains interactive between stops. Keep the current trip until
    // this extra drag is released, even when the previous animation would finish.
    public override void _Input(InputEvent input)
    {
        if (!_steering) return;
        if (input.IsCanceled() || input.IsActionPressed("cancel") || input.IsActionPressed("back"))
            CancelSwipe();
        else if (input is InputEventMouseMotion motion)
            Drag(motion.Position, false);
        else if (input is InputEventMouseButton mouse && input.IsActionReleased("primary"))
        {
            int direction = GetViewport().GetVisibleRect().HasPoint(mouse.Position) ? Drag(mouse.Position, true) : 0;
            CancelSwipe();
            Step(direction);
        }
        else if (!input.IsActionPressed("primary")) return;
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!Available || _left.ButtonPressed || _right.ButtonPressed) return;
        if (_trip != 0 && input is InputEventMouseButton mouse && input.IsActionPressed("primary"))
        {
            BeginSwipe(TargetKind.Background, mouse.Position, true);
            _steering = true;
        }
        else if (input.IsActionPressed("wheel_next") || input.IsActionPressed("wheel_previous"))
            Step(_wheel.Step(input.IsActionPressed("wheel_next") ? 1 : -1, Time.GetTicksMsec(), Busy));
        else if (input.IsActionPressed("next_place")) Next();
        else if (input.IsActionPressed("previous_place")) Previous();
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        Visible = Available;
        if (!Visible) return;
        Animate(_left, (float)delta);
        Animate(_right, (float)delta);
        if (_trip == 0 || _steering) return;
        _elapsed += (float)delta;
        float t = Mathf.Min(1, _elapsed / 0.54f);
        float pan = Mathf.Lerp(_from, _direction * 1.85f, Mathf.SmoothStep(0, 0.6f, t));
        _world.Camera.PanPage(pan * (1 - Mathf.SmoothStep(0.6f, 1, t)));
        if (t >= 1) _world.Travel.Arrive(_trip);
    }

    private static void Animate(TextureButton button, float dt)
    {
        float scale = button.ButtonPressed ? 0.92f : button.IsHovered() ? 1.07f : 1;
        button.Scale = button.Scale.Lerp(Vector2.One * scale, 1 - Mathf.Exp(-18 * dt));
    }
}
