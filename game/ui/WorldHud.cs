using Godot;
using Pets.Rules;

namespace Pets;

public partial class WorldHud : CanvasLayer
{
    private readonly PageGesture _page = new();
    private readonly PageWheel _wheel = new();
    private readonly PointerSpeed _speed = new(0);
    private WorldStage _world = null!;
    private TextureButton _map = null!;
    private ReturnLeaf _return = null!;
    private TextureButton _home = null!;
    private TextureButton _left = null!, _right = null!;
    private Vector2 _press, _last;
    private float _width;
    private long _trip;
    private bool _steering;

    internal bool Tracking => _page.Active;
    private bool Available => _world.Pointer.CanProcess() && _world.Pointer.WideView || _trip != 0;
    private bool Busy => _world.Pointer.CapturedId != 0 ||
        _steering || (_trip == 0 && !_world.Pointer.PageFree);

    public override void _Ready()
    {
        _map = GetNode<TextureButton>("Map");
        _map.Pressed += OpenMap;
        _return = GetNode<ReturnLeaf>("Return");
        _return.Pressed += GoBack;
        _home = GetNode<TextureButton>("Home");
        _home.Pressed += OpenHome;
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
    }

    private void Unbind()
    {
        _world.TreeExiting -= Unbind;
        _world.Travel.Stopped -= ShowStop;
        _world.Pointer.Pages = null;
        Hide();
        _return.Refresh(_world);
        _trip = 0;
        CancelSwipe();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Layout;
        _map.Pressed -= OpenMap;
        _return.Pressed -= GoBack;
        _home.Pressed -= OpenHome;
        _left.Pressed -= Previous;
        _right.Pressed -= Next;
        RequestReady();
    }

    private void Layout()
    {
        var size = GetViewport().GetVisibleRect().Size;
        float side = Mathf.Clamp(size.Y * 0.114f, 68, 148);
        float inset = Mathf.Max(14, size.X * 0.016f);
        _home.Size = Vector2.One * side;
        _map.Size = _home.Size;
        _map.Position = new Vector2(inset, inset);
        _map.PivotOffset = _map.Size/2;
        _return.Size = new(side*1.8f,side);
        _return.Position = new(inset,size.Y-inset-side);
        _return.PivotOffset = _return.Size/2;
        _home.Position = new Vector2(inset+side*1.15f, inset);
        _home.PivotOffset = _home.Size / 2;
        _left.Size = _right.Size = new(side, side);
        _left.PivotOffset = _right.PivotOffset = _left.Size * 0.5f;
        _left.Position = new(inset, (size.Y - side) / 2);
        _right.Position = new(size.X - side - inset, _left.Position.Y);
    }

    private void OpenMap()
    {
        if (Available && !_steering && !Tracking) _world.Map.Open();
    }

    private void GoBack()
    {
        if (Available && _world.Pointer.CapturedId == 0 && !Tracking) _world.Map.Return();
    }

    private void OpenHome()
    {
        if (Available && !_steering && !Tracking) _world.House.OpenHome();
    }

    private void Previous() => Step(-1);
    private void Next() => Step(1);

    internal void Step(int direction)
    {
        if (direction == 0 || !Available || _steering || _world.Pointer.CapturedId != 0 ||
            (_trip == 0 && !_world.Pointer.CanChooseDestination)) return;
        long trip = _world.Travel.Page(direction);
        if (trip != 0) _trip = trip;
    }

    private void ShowStop(Location location, bool spring, bool firstVisit)
    {
        _trip = 0;
        _world.Camera.PanPage(0);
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
        _world.Travel.Steering = false;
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
        if (input.IsActionPressed("back") && Available && !Busy && !Tracking && _world.Travel.CanReturn)
        {
            GoBack();
            GetViewport().SetInputAsHandled();
            return;
        }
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
        if (!Available || _left.ButtonPressed || _right.ButtonPressed || _home.ButtonPressed ||
            _map.ButtonPressed || _return.ButtonPressed) return;
        if (input.IsActionPressed("world_map"))
        {
            OpenMap();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_trip != 0 && input is InputEventMouseButton mouse && input.IsActionPressed("primary"))
        {
            BeginSwipe(TargetKind.Background, mouse.Position, true);
            _steering = true;
            _world.Travel.Steering = true;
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
        _return.Refresh(_world);
        if (!Visible) return;
        _map.Visible = !_world.Travel.InTransit;
        if (_map.Visible) Animate(_map, (float)delta);
        if (_return.Visible) Animate(_return, (float)delta);
        _home.Visible = !_world.Travel.InTransit && HouseEntry.IsRoom(_world.Travel.Current);
        if (_home.Visible) Animate(_home, (float)delta);
        Animate(_left, (float)delta);
        Animate(_right, (float)delta);
    }

    private static void Animate(TextureButton button, float dt)
    {
        float scale = button.ButtonPressed ? 0.92f : button.IsHovered() ? 1.07f : 1;
        button.Scale = button.Scale.Lerp(Vector2.One * scale, 1 - Mathf.Exp(-18 * dt));
    }
}
