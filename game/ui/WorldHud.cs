using Godot;
using Pets.Rules;

namespace Pets;

public partial class WorldHud : CanvasLayer
{
    private readonly PageGesture _page = new();
    private readonly PageWheel _wheel = new();
    private readonly PointerSpeed _speed = new(0);
    private WorldStage _world = null!;
    private TextureButton _album = null!;
    private TextureButton _map = null!;
    private ReturnLeaf _return = null!;
    private TextureButton _home = null!;
    private TextureButton _left = null!, _right = null!;
    private Vector2 _press, _last;
    private float _width;
    private long _trip;
    private bool _steering, _carryingLeaf;
    private EdgeRing _edge = null!;
    private bool _leftAllowed = true, _rightAllowed = true;
    internal bool OverEdge => _edge.Tracking;
    internal bool HoldingInTransit => _edge.Travelling;

    internal bool Tracking => _page.Active;
    private bool Available => _world.Pointer.CanProcess() && _world.Pointer.WideView || _trip != 0;
    private bool Busy => _world.Pointer.CapturedId != 0 ||
        _steering || (_trip == 0 && !_world.Pointer.PageFree);

    public override void _Ready()
    {
        _map = GetNode<TextureButton>("Map");
        _map.Pressed += OpenMap;
        _album = GetNode<TextureButton>("Album");
        _album.Pressed += OpenAlbum;
        _return = GetNode<ReturnLeaf>("Return");
        _return.Pressed += GoBack;
        _home = GetNode<TextureButton>("Home");
        _home.Pressed += OpenHome;
        _left = GetNode<TextureButton>("Previous");
        _right = GetNode<TextureButton>("Next");
        _left.Pressed += Previous;
        _right.Pressed += Next;
        _edge = new EdgeRing { Name = "EdgeRing", Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_edge);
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

    internal void Unbind()
    {
        EndEdge();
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
        _album.Pressed -= OpenAlbum;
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
        _album.Size = _map.Size;
        _album.PivotOffset = _map.PivotOffset;
        _album.Position = new(inset+side*1.15f, inset);
        // Leave the upper-left wall clear for the bedroom and kitchen frames.
        _home.Position = inset+side*3.30f > size.X*.25f
            ? new(inset, inset+side*1.15f)
            : new(inset+side*2.30f, inset);
        _home.PivotOffset = _home.Size / 2;
        _left.Size = _right.Size = new(side, side);
        _left.PivotOffset = _right.PivotOffset = _left.Size * 0.5f;
        _left.Position = new(inset, (size.Y - side) / 2);
        _right.Position = new(size.X - side - inset, _left.Position.Y);
    }

    private Vector2 _lastRelease;
    private ulong _guardUntil;

    internal void ProtectReturn(Vector2 at)
    {
        _lastRelease = at;
        _guardUntil = Time.GetTicksMsec()+300;
    }

    private void OpenAlbum()
    {
        if (Available && !_steering && !Tracking) _world.Album.Open(null);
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

    internal bool AtLeaf(Vector2 point) => _edge.Side(point, _left, _right) != 0;

    // Keep the item visible just inside the button, even at the last screen pixel.
    internal Vector2 ItemPoint(Vector2 point)
    {
        int side = _edge.Side(point, _left, _right);
        if (side == 0) return point;
        var leaf = side < 0 ? _left : _right;
        return new(leaf.Position.X + leaf.Size.X * (.5f - side * .99f), point.Y);
    }

    internal bool TrackItem(Vector2 point, bool cup, bool can = false)
    {
        var current = _world.Travel.State.Origin;
        var kind = cup ? ItemKind.Cup : ItemKind.Fruit;
        bool Allowed(int side)
        {
            var destination = WorldRoute.Page(current, side, _world.Layout.HasGrove).Place;
            return can ? _world.Spring.Can.Portions > 0 && destination is Location.Pots or Location.Orchard
                : TransferPolicy.Resolve(kind, destination, _world.Water.Remaining) == TransferResult.Carry;
        }
        return TrackEdge(point, Allowed(-1), Allowed(1), false);
    }

    internal bool TrackLeaf(Vector2 point) => TrackEdge(point, true, true, true);

    private bool TrackEdge(Vector2 point, bool left, bool right, bool leaf)
    {
        _leftAllowed = left;
        _rightAllowed = right;
        int direction = _edge.Track(point, _left, _right, _leftAllowed, _rightAllowed);
        _world.Camera.PanPage(_edge.Preview);
        if (direction == 0) return false;

        // BeginTravel releases the old gesture synchronously. Keep the physical
        // press here until it is released or handed to the destination router.
        _carryingLeaf = leaf;
        _trip = _world.Travel.Page(direction);
        if (_trip == 0) EndEdge();
        return _trip != 0;
    }

    internal DropPolicy EndEdge()
    {
        _carryingLeaf = false;
        _leftAllowed = _rightAllowed = true;
        if (_edge.Tracking) _world.Camera.PanPage(0);
        return _edge.Release();
    }

    private void ShowStop(Location location, bool spring, bool firstVisit)
    {
        _trip = 0;
        _world.Camera.PanPage(0);
        if (!_edge.Travelling) return;
        _edge.Arrive(_left, _right);
        if (_carryingLeaf) _world.Pointer.ResumeLeaf(_edge.Point);
        else _world.Pointer.ResumeItem(_edge.Point);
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
        if (what != NotificationPaused && what != NotificationWMWindowFocusOut) return;
        if (_steering) CancelSwipe();
        if (_edge?.Travelling == true) EndEdge();
    }

    // Only the HUD remains interactive between stops. Keep the current trip until
    // this extra drag is released, even when the previous animation would finish.
    public override void _Input(InputEvent input)
    {
        if (_guardUntil != 0 && input is InputEventMouseButton press && input.IsActionPressed("primary"))
        {
            bool repeat = (press.DoubleClick || Time.GetTicksMsec() <= _guardUntil) &&
                press.Position.DistanceTo(_lastRelease) <= 7;
            _guardUntil = 0;
            if (repeat)
            {
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (_edge.Travelling)
        {
            if (input is InputEventMouseMotion motion) _edge.Point = motion.Position;
            else if (input.IsCanceled() || input.IsActionReleased("primary") ||
                input.IsActionPressed("cancel") || input.IsActionPressed("back")) EndEdge();
            else if (input is not InputEventMouse && !input.IsActionPressed("next_place") &&
                !input.IsActionPressed("previous_place")) return;
            GetViewport().SetInputAsHandled();
            return;
        }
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
            _map.ButtonPressed || _album.ButtonPressed || _return.ButtonPressed) return;
        if (input.IsActionPressed("album"))
        {
            OpenAlbum();
            GetViewport().SetInputAsHandled();
            return;
        }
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
        _album.Visible = _map.Visible;
        if (_album.Visible) Animate(_album, (float)delta);
        if (_map.Visible) Animate(_map, (float)delta);
        if (_return.Visible) Animate(_return, (float)delta);
        _home.Visible = !_world.Travel.InTransit && HouseEntry.IsRoom(_world.Travel.Current);
        if (_home.Visible) Animate(_home, (float)delta);
        if (_trip != 0) _world.Transfer.Follow(_edge.Travelling ? ItemPoint(_edge.Point) : null, (float)delta);
        if (_edge.Travelling && _world.Spring.Can.Selected)
            _world.Spring.Can.Follow(_world.Camera.ProjectPosition(ItemPoint(_edge.Point), 9.4f) - Vector3.Up*.34f);
        _left.Modulate = _leftAllowed ? Colors.White : new Color(1,1,1,.38f);
        _right.Modulate = _rightAllowed ? Colors.White : new Color(1,1,1,.38f);
        Animate(_left, (float)delta, _edge.Highlight < 0);
        Animate(_right, (float)delta, _edge.Highlight > 0);
    }

    private static void Animate(TextureButton button, float dt, bool active = false)
    {
        float scale = active ? 1.18f : button.ButtonPressed ? 0.92f : button.IsHovered() ? 1.07f : 1;
        button.Scale = button.Scale.Lerp(Vector2.One * scale, 1 - Mathf.Exp(-18 * dt));
    }
}
