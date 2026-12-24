using Godot;
using Pets.Rules;

namespace Pets;

public partial class PointerRouter : Node
{
    private readonly Gesture _gesture = new();
    internal Album Album { get; private set; } = null!;
    internal WorldMap Map { get; private set; } = null!;
    internal HouseView House { get; private set; } = null!;
    internal WorldHud? Pages { get; set; }
    private PantryPanel _panel = null!;
    internal bool PageOwner { get; private set; }
    internal bool CanChooseDestination => WideView && !_carry.Landing && _feeding?.Serving != true && _feeding?.Finishing != true;
    internal bool PageFree => CanChooseDestination && !Choosing && !Garden.Choosing && !Bed.State.Selected;
    private MeadowCamera _camera = null!;
    private PlayArea _area = null!;
    internal event System.Action<ulong>? Pressed;
    internal event System.Action<InputMethod, Vector2, Node3D>? Missed;
    internal event System.Action? Cancelled;
    internal System.Guid Interaction { get; private set; }
    public event System.Action<Vector3>? GroundClicked;
    private Visitors? _visitors;
    internal bool CapturingVisitor { get; private set; }
    private Foliage? _foliage;
    private WorldPicker _picker = null!;
    private TouchZones _touch = null!;
    private LeafCarry _carry = null!;
    private Vector3 _pickup;
    private float _reach;
    private Vector3 _ground;
    private Vector2 _press;
    private Vector2 _lastPoint;
    private readonly PointerSpeed _speed = new(0);
    private BallBody? _ball;
    private float _scale;

    private BasketView? Basket => _feeding?.Basket;
    private FeedingView? _feeding;
    private CupView? Cup => _feeding?.ActiveCup;
    private CupView? _pressedCup;
    private bool _holdingCup;
    private int _apple;
    private SpringView _spring = null!;
    internal Easel Easel => _spring.World.Easel;
    private Fireflies Flies => _spring.World.Fireflies;
    internal bool WatchingFirefly => Flies.Watching;
    private BedView Bed => _spring.World.Bed;
    private OrchardView Orchard => _spring.World.Orchard;
    private PotGarden Garden => _spring.World.Garden;
    private CanView Can => _spring.Can;

    public Target Selected => _spring?.Can is { Selected:true } can ? can.Target : Cup is { Choosing: true } cup ? cup.Target : Basket?.Selected ?? default;
    // An interrupted edge transfer restores a selection, never a mouse press.
    private bool _resumed;
    internal MeadowChoice Choice
    {
        get
        {
            if ((Cup?.Dragging == true || Basket?.Dragging == true) && Pages?.OverEdge != true)
                return MeadowChoice.None;
            return Cup is { Choosing: true, CanPick: true, Serving: false, Bedside: false }
                ? MeadowChoice.Cup : Basket?.Choice ?? MeadowChoice.None;
        }
    }

    // The nest owns the gesture while ordinary gameplay input is suspended.
    internal static bool StrokeEgg(InputEventMouse input, Camera3D lens, Node3D egg,
        EggGesture gesture, ref Vector2 origin, out bool tapped)
    {
        bool hit = WorldPicker.OnEgg(lens,egg,input.Position);
        tapped = false;
        if (input.IsActionPressed("primary"))
        {
            origin = input.Position;
            gesture.Press(hit);
        }
        else if (input.IsActionReleased("primary") || input.IsCanceled())
        {
            tapped=hit && gesture.Pressed && !input.IsCanceled();
            gesture.Cancel();
        }
        else if (input is InputEventMouseMotion motion && motion.ButtonMask.HasFlag(MouseButtonMask.Left))
        {
            var size = lens.GetViewport().GetVisibleRect().Size;
            return gesture.Move(input.Position.DistanceTo(origin)/Mathf.Min(size.X,size.Y),hit);
        }
        return false;
    }

    internal void ResumeLeaf(Vector2 point)
    {
        if (_gesture.Active) return;
        _press = _lastPoint = point;
        long now = (long)Time.GetTicksMsec();
        _speed.Reset(now);
        _gesture.ResumeCarry(_spring.World.Pet.GetInstanceId(), now);
        CurrentIntent = Intent.Held;
        _camera.SetInteraction(true);
        _pickup = _spring.World.Pet.GlobalPosition;
        _reach = 1;
        _carry.Lift(resumed: true);
        SetProcess(true);
    }

    internal void ResumeItem(Vector2 point, bool fromPanel = false)
    {
        var owner = Selected;
        if (owner.Kind != TargetKind.Object || _gesture.Active) return;
        _holdingCup = owner == Cup?.Target;
        _pressedCup = _holdingCup ? Cup : null;
        _apple = Basket?.Identify(owner) ?? 0;
        _press = _lastPoint = point;
        long now = (long)Time.GetTicksMsec();
        _speed.Reset(now);
        Interaction = System.Guid.NewGuid();
        _gesture.ResumeDrag(owner, now);
        _resumed = !fromPanel;
        CurrentIntent = Intent.Drag;
        _camera.SetInteraction(true);
        SetProcess(true);
    }
    internal bool WideView => !Easel.Opened && !_panel.Visible && !_camera.View.Close && !_camera.Transitioning;

    internal void DragFromPanel(Vector2 point)
    {
        ResumeItem(point, fromPanel: true);
        if (_apple != 0 && _gesture.Active) Basket!.Drag(_apple, point);
    }

    internal bool LeafCovers(Vector3 point)
    {
        // Leave room for idle breathing and antenna movement around the catch point.
        var screen = _camera.UnprojectPosition(point);
        float margin = GetViewport().GetVisibleRect().Size.Y * 0.016f;
        bool Covered(Vector2 offset) => _picker.Pick(screen + offset * margin, default, out _).Kind == TargetKind.Leaf;
        return Covered(Vector2.Zero) || Covered(Vector2.Up) || Covered(Vector2.Down) ||
            Covered(Vector2.Left) || Covered(Vector2.Right);
    }

    private bool Choosing => Can.Selected || Cup?.Choosing == true || Basket?.Choosing == true;
    public ulong CapturedId => _gesture.Owner.Id;
    public Intent CurrentIntent { get; private set; }
    public float EndSpeed => _speed.Value;

    internal void Bind(LocationView place)
    {
        var world = place.Stage;
        _spring = world.Spring;
        Map = world.Map;
        Album = world.Album;
        _panel = world.PantryPanel;
        House = world.House;
        _camera = world.Camera;
        _area = place.Area;
        _touch = world.Pet.GetNode<TouchZones>("Touch");
        _touch.Sound = world.Audio;
        _carry = world.Pet.GetNode<LeafCarry>("Carry");
        _carry.Bind(_area, world.GetNode<Node3D>("LandingShadow"), world.Audio);
        _picker = new WorldPicker(_camera, _area);
        _picker.Add(world.Pet, TargetKind.Leaf);
        _ball = place.Ball;
        if (_ball != null) _picker.Add(_ball, TargetKind.Object);
        _feeding = place.Food;
        if (_feeding != null)
        {
            _picker.Add(_feeding.Basket.GetNode<Node3D>("Willow"), TargetKind.Object);
            _picker.Add(_feeding.Cup.Model, TargetKind.Object, 0.024f);
            if (_feeding.BedCup != null) _picker.Add(_feeding.BedCup.Model, TargetKind.Object, .04f);
        }
        _foliage = place.Plants;
        _visitors = place.Guests;
        _visitors?.RegisterTargets(_picker);
        _foliage?.RegisterTargets(_picker);
        SetProcess(false);
    }

    internal void ClearForTray()
    {
        _feeding?.Withdraw();
        CancelChoice();
    }

    internal void Interrupt()
    {
        Garden.Cancel();
        Cancel(interrupted: true);
        _carry.Interrupt();
        _feeding?.BeforeLift();
        CancelChoice();
        CurrentIntent = Intent.None;
        _holdingCup = false;
        _apple = 0;
    }

    private PictureFrame? Frame => HouseEntry.IsRoom(_spring.World.Travel.Current)
        ? _spring.World.Active.GetNodeOrNull<PictureFrame>("Frame") : null;

    private Target Pick(Vector2 point, out Vector3 ground)
    {
        var fruit = _camera.View.Close ? default : Basket?.Pick(point) ?? default;
        var hit = _picker.Pick(point, Selected, out ground, fruit);
        if (WideView && !Choosing && hit.Kind is not (TargetKind.Leaf or TargetKind.Object) &&
            Flies.Hit(point) is { } fly) return fly;
        if (PageFree && hit.Kind is not (TargetKind.Leaf or TargetKind.Object) &&
            Frame is { } frame && frame.Hit(_camera,point)) return frame.Target;
        if (PageFree && hit.Kind is not (TargetKind.Leaf or TargetKind.Object) && Easel.Hit(point))
            return Easel.Target;
        if (WideView && hit.Kind is not (TargetKind.Object or TargetKind.Leaf) &&
            Orchard.Hit(point) && !Can.Hit(point)) return Orchard.Target;
        if (WideView && Garden.Hit(point) &&
            (Garden.Choosing || Can.Selected || hit.Kind is not (TargetKind.Object or TargetKind.Leaf))) return Garden.Target;
        if (WideView && _spring.Pick(point) is { } garden &&
            (garden == Can.Target || Can.Selected && _spring.AtDock(point) || hit.Kind is not (TargetKind.Object or TargetKind.Leaf))) return garden;
        if (WideView && hit.Kind != TargetKind.Leaf && hit != Cup?.Target &&
            Cup?.Sink?.Pick(point) is { } sink) return sink;
        if (WideView && hit.Kind is not (TargetKind.Object or TargetKind.Leaf) &&
            Bed.Pick(point) is { } bedroom) return bedroom;
        if (CanChooseDestination && hit.Kind is TargetKind.None or TargetKind.Ground
            && House.Pick(point) is { } passage)
            return passage;
        return hit;
    }

    private bool Blocked(Target target) => !_camera.View.Allows(target.Kind) || _camera.Transitioning
        || (target.Kind == TargetKind.Leaf && _carry.Landing)
        || (_feeding?.Cup is { CanPick: false } cup && target == cup.Target)
        || (_feeding?.BedCup is { CanPick: false } extra && target == extra.Target);

    // Re-evaluate idle hits as objects move. A captured gesture always keeps its owner.
    internal Target Preview(Vector2 point)
    {
        if (Easel.Opened && !GetTree().Paused)
            return new(TargetKind.Panel, Easel.GetInstanceId());
        if (_panel.Visible && !GetTree().Paused)
            return _panel.Hovering ? new(TargetKind.Object, _panel.GetInstanceId()) : default;
        // The basket opens with a click. Its fixed body cannot follow the hand.
        if (_gesture.Active && _gesture.Moved && Basket?.IsBowl(_gesture.Owner)==true) return default;
        if (_gesture.Active) return VisibleTarget(_gesture.Owner);
        var hit = Hover(point, out var floor);
        if (!Can.Selected && Choosing && _feeding is { Serving: false })
        {
            Vector3? goal = hit.Kind == TargetKind.Ground ? floor : null;
            Vector3? pet = hit.Kind == TargetKind.Leaf && Cup is not { Choosing: true, Available: false } ? _carry.GetParent<Node3D>().GlobalPosition : null;
            if (_feeding.ActiveCup.Choosing)
                _feeding.ActiveCup.Preview(_feeding.ActiveCup.Bedside ? null : goal, pet);
            else
                _feeding.Basket.Preview(goal, pet);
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
        if (hit.Kind == TargetKind.Object && !Flies.Owns(hit.Id) && hit.Id != _ball?.GetInstanceId() && hit != Can.Target &&
            hit != _feeding?.Cup.Target && hit != _feeding?.BedCup?.Target && Basket?.IsBowl(hit) != true && (Basket?.Identify(hit) ?? 0) == 0)
            return default;
        return hit;
    }

    internal Zone PreviewZone(Vector2 point) =>
        _gesture.Active ? _touch.ContactZone : _touch.Preview(_camera, point);

    // Only the first press waits for the UI to decline it.
    public override void _UnhandledInput(InputEvent input)
    {
        if (Easel.Opened) return;
        if (input is InputEventMouseMotion motion && WideView && !_gesture.Active)
        {
            Garden.Hover(motion.Position);
            var hit = Pick(motion.Position, out var point);
            if (hit.Kind == TargetKind.Ground)
                _foliage?.Touch(point, 0.34f);
            else if (hit.Kind == TargetKind.Decoration)
                _foliage?.Brush(hit.Id);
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
        {
            if (Pages == null || !PageFree) return;
            target = _picker.Background;
        }
        Bed.StopApproach();
        if (Bed.State.Selected && target.Kind != TargetKind.Leaf && !Bed.Owns(target)) Bed.Cancel();
        if (!Bed.Owns(target) && !Flies.Owns(target.Id)) Pages?.BeginSwipe(target.Kind, mouse.Position, PageFree);
        PageOwner = Pages?.Tracking == true;

        var size = GetViewport().GetVisibleRect().Size;
        _scale = 1f / Mathf.Min(size.X, size.Y);
        _press = _lastPoint = mouse.Position;
        _speed.Reset(now);
        _apple = Basket?.Identify(target) ?? 0;
        if (_apple!=0) Basket!.HoldFlight(_apple,true);
        _pressedCup = target == _feeding?.BedCup?.Target ? _feeding.BedCup
            : target == _feeding?.Cup.Target ? _feeding.Cup : null;
        _holdingCup = _pressedCup != null;
        if (_spring.PondGesture(target.Id)) _spring.Life.Press(_press);
        else if (target == Orchard.Target) Orchard.Begin(_press);
        else if (target == Garden.Target)
        {
            Garden.Begin(_press);
        }
        else if (Can.Selected && target != Can.Target && !_spring.Owns(target.Id) && target.Kind != TargetKind.Ground)
            Can.Select(false);
        CapturingVisitor = _visitors?.Owns(target.Id) == true;
        if (!CapturingVisitor && _feeding?.Serving == true)
        {
            bool grabbedItem = target == Selected;
            _feeding?.Withdraw();
            if (!grabbedItem)
                CancelChoice(target.Kind is TargetKind.Ground or TargetKind.Decoration);
        }
        if (Bed.Owns(target) || _holdingCup && Cup != _pressedCup) CancelChoice();
        if (target == Garden.Target && !Garden.HoldingPot || target == Orchard.Target && !Can.Selected && !Orchard.Shaking)
            CancelChoice();
        Interaction = System.Guid.NewGuid();
        if (!PageOwner) Pressed?.Invoke(target.Id);
        Flies.Press(target.Id, mouse.Position);
        _gesture.Begin(target, now, _camera.View);
        if (target.Id == _ball?.GetInstanceId())
        {
            CancelChoice();
            _ball.Control.Press(_press);
        }
        if (target.Kind == TargetKind.Leaf && !Bed.State.Selected)
            _touch.Begin(_camera, _press);
        CurrentIntent = Intent.Pending;
        _camera.SetInteraction(true);
        SetProcess(true);
        GetViewport().SetInputAsHandled();
    }

    // A captured release must reach its owner before GUI hit testing.
    public override void _Input(InputEvent input)
    {
        if (Easel.Opened)
        {
            if (Easel.Handle(input)) GetViewport().SetInputAsHandled();
            return;
        }
        if (!_gesture.Active)
        {
            if (Bed.State.Selected && (input.IsActionPressed("back") || input.IsActionPressed("cancel")))
            {
                Bed.Cancel();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (Garden.Choosing && (input.IsActionPressed("back") || input.IsActionPressed("cancel")))
            {
                Garden.Cancel();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (Choosing && (input.IsActionPressed("back") || input.IsActionPressed("cancel")))
            {
                Cancelled?.Invoke();
                _feeding?.Withdraw();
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
        {
            bool scenery = _gesture.Owner.Kind == TargetKind.Background;
            Advance(mouse.Position, true);
            // A plain click outside the floor still falls through to unhandled input.
            if (scenery && CurrentIntent == Intent.Click) return;
        }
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
        if (_holdingCup && _pressedCup?.CanPick != true)
        {
            // The final sip ends this press even if the child holds through the return.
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
        if (owner.Kind == TargetKind.Decoration && !released && step.LengthSquared() > 0 &&
            Cup?.Sink is { Running: true } sink && sink.AtDock(point))
            sink.Splash();
        bool carrying = _gesture.Carrying;
        if(released && WideView && owner.Kind==TargetKind.Leaf && !Choosing && !Bed.Busy && _gesture.ShortLift(now))
            _spring.World.MissedLesson?.Invoke("H07");
        CurrentIntent = _gesture.Advance(now, _press.DistanceTo(point) * _scale, released);
        if (Flies.Held)
        {
            Flies.Guide(point, _gesture.Moved, released);
            if (released) EndCapture();
            return;
        }
        if (Pages?.Tracking == true)
        {
            int direction = Pages.Drag(point, released);
            if (direction != 0)
            {
                EndCapture();
                Pages.Step(direction);
                return;
            }
        }
        if (owner.Id == _ball?.GetInstanceId())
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

        if (Bed.Owns(owner))
        {
            Bed.Handle(owner, point, _gesture.Moved, released,
                released && _picker.Pick(point, default, out _).Kind == TargetKind.Leaf);
            if (released) EndCapture();
            return;
        }
        if (Bed.State.Selected && owner.Kind == TargetKind.Leaf)
        {
            if (released)
            {
                Bed.Cover(CurrentIntent == Intent.Click && _picker.Pick(point, default, out _).Kind == TargetKind.Leaf);
                EndCapture();
            }
            return;
        }
        if (_spring.PondGesture(owner.Id))
        {
            _spring.Life.Play(point,_gesture.Moved,released);
            if (released) EndCapture();
            return;
        }
        if ((owner == Garden.Target || owner == Orchard.Target) && _apple == 0)
        {
            bool picked = owner == Orchard.Target ? Orchard.Handle(point,_gesture.Moved,released)
                : Garden.Handle(point,_gesture.Moved,released);
            if (!picked || !_gesture.Moved)
            {
                if (released) EndCapture();
                return;
            }
            _apple = Basket!.Identify(Basket.Selected);
        }

        if (owner == Can.Target)
        {
            MoveCan(point, released);
            if (!released && Can.Portions == 0 && !_spring.World.Travel.AtSpring)
            {
                _gesture.Cancel();
                CurrentIntent = Intent.None;
                EndCapture();
            }
            else if (released) EndCapture();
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
        {
            if (Frame is { } frame && owner == frame.Target)
            {
                EndCapture();
                if (frame.Hit(_camera,point)) Album.OpenFrame(_spring.World.Travel.Current);
                return;
            }
            if (owner == Easel.Target)
            {
                EndCapture();
                if (Easel.Hit(point)) Easel.Open();
                return;
            }
            if (_spring.Owns(owner.Id))
            {
                EndCapture();
                if (_spring.Pick(point)?.Id == owner.Id) _spring.Click(owner.Id);
                return;
            }
            if (owner.Kind == TargetKind.Decoration && House.Owns(owner.Id))
            {
                EndCapture();
                if (House.Pick(point)?.Id == owner.Id) House.Enter(owner.Id);
                return;
            }
            ClickScene(owner);
        }

        EndCapture();
    }

    private void ReleaseBall()
    {
        var velocity = _speed.Velocity;
        _ball?.Control.Release(CurrentIntent, _gesture.Moved, _lastPoint, new(velocity.X, velocity.Y));
    }

    private void CancelChoice(bool retain = false)
    {
        if (!retain)
        {
            Cup?.Cancel();
            if (Can.Visible && Can.Selected && !_spring.World.Travel.InTransit) Can.Select(false);
        }
        Basket?.Cancel(retain);
    }

    private void MoveCan(Vector2 point, bool released)
    {
        if (Can.Portions == 0 && !_spring.World.Travel.AtSpring) return;
        Cup?.Cancel();
        Basket?.Cancel();
        if (!_gesture.Moved)
        {
            if (released) Can.Select(!Can.Selected);
            return;
        }
        bool edge = Pages?.AtLeaf(point) == true;
        Can.Drag(edge ? Pages!.ItemPoint(point) : point);
        if (Garden.DragCan(point,released) || Orchard.DragCan(point,released,_picker))
        {
            Pages?.EndEdge();
            return;
        }
        if (Pages?.TrackItem(point, false, can:true) == true)
        {
            if (released) Pages.EndEdge();
            return;
        }
        if (!released) return;
        if (Pages?.EndEdge() == DropPolicy.Origin || edge) Can.Select(false);
        else Can.Drop(point);
    }

    private bool LocalOnly => _pressedCup?.Bedside == true || Basket?.Magic == true;

    private void MoveTreat(Vector2 point, bool released)
    {
        if (_feeding == null) return;
        if (_holdingCup)
            _feeding.Basket.Cancel();
        else if (_feeding.Basket.Exists(_apple))
            _feeding.ActiveCup.Cancel();
        else
            return; // A held fruit disappeared on the last bite.

        if (_gesture.Moved)
        {
            if (released && !_holdingCup && _feeding.Basket.HasLooseSelection &&
                _feeding.Basket.IsBowl(_picker.Pick(point, default, out _)))
            {
                _feeding.Withdraw();
                _feeding.Basket.ReturnSelection();
                return;
            }
            if (_resumed && point.DistanceTo(_press) * _scale > Gesture.MoveTolerance) _resumed = false;
            bool edge = !LocalOnly && Pages?.AtLeaf(point) == true;
            bool dock = !edge && !_resumed && _holdingCup && Cup?.Sink?.AtDock(point) == true;
            bool near = !edge && !_resumed && !dock && _feeding.NearMouth(point);
            if (!near || released)
                _feeding.Withdraw();
            if (!_feeding.Serving)
            {
                if (_holdingCup)
                    _pressedCup!.Drag(point, edge && !released);
                else
                    _feeding.Basket.Drag(_apple, point, edge && !released);
                if (edge)
                {
                    var model = _holdingCup ? _pressedCup!.Model : _feeding.Basket.Chosen;
                    model.GlobalPosition = _camera.ProjectPosition(Pages!.ItemPoint(point), 9.4f);
                }
            }
            if (!LocalOnly && !near && !dock && Pages?.TrackItem(point, _holdingCup) == true)
            {
                if (released) Pages.EndEdge();
                return;
            }
            if (near || dock) Pages?.EndEdge();
            if (released && !edge && !dock && !_resumed && !LocalOnly)
                CheckAttempt(InputMethod.Drag,point);
            if (dock && released)
            {
                _feeding.Cup.Dock();
                return;
            }
            if (near && !released && !_carry.Landing)
                _feeding.Offer();
        }
        if (released)
            ReleaseTreat();
    }

    private void CheckAttempt(InputMethod method, Vector2 point)
    {
        if (Cup is { Choosing: true, Available: true, Bedside: false } cup)
            Missed?.Invoke(method,point,cup.Model);
        else if (Basket is { Choosing: true, Magic: false } basket)
            Missed?.Invoke(method,point,basket.Chosen);
    }

    private void ReleaseTreat()
    {
        if (_feeding == null) return;
        bool gentle = Pages?.EndEdge() == DropPolicy.Origin;
        if (_holdingCup)
        {
            var cup = _pressedCup!;
            if (cup.Dragging && gentle && !cup.Bedside)
                cup.LowerAtEdge();
            else if (cup.Dragging)
                cup.Release();
            else
            {
                if (cup.Choosing) Cancelled?.Invoke();
                cup.Click();
            }
            return;
        }
        if (_feeding.Basket.Dragging)
            _feeding.Basket.Release(gentle);
        else
        {
            if (_feeding.Basket.Choosing && _feeding.Basket.Identify(Selected)==_apple) Cancelled?.Invoke();
            _feeding.Basket.Click(_apple);
        }
    }

    private void ClickScene(Target owner)
    {
        if (CapturingVisitor)
        {
            _visitors?.Interact(owner);
            return;
        }
        if (owner.Kind == TargetKind.Leaf && Choosing)
        {
            _feeding?.Offer();
            return;
        }
        if (owner.Kind == TargetKind.Decoration && Cup?.Sink?.Click(owner.Id) != true)
            _foliage?.Click(owner.Id);
        if (Basket?.IsBowl(owner) == true)
        {
            if (Basket.ReturnSelection()) return;
            CancelChoice();
            _panel.Open();
            return;
        }
        if (owner.Kind == TargetKind.Object)
            CancelChoice();
        if (owner.Kind != TargetKind.Ground)
            return;
        if (PageOwner) Pressed?.Invoke(owner.Id);
        if (Bed.Occupied)
        {
            ClearForTray();
            Bed.Leave();
            GroundClicked?.Invoke(_ground);
        }
        else if (Can.Selected)
            Can.Place(_ground);
        else if (Cup is { Choosing: true, Bedside: false } cup)
        {
            CheckAttempt(InputMethod.Click,_press);
            cup.Place(_ground);
        }
        else if (Basket is { Choosing: true } basket)
        {
            CheckAttempt(InputMethod.Click,_press);
            basket.Place(_ground);
        }
        else
        {
            _foliage?.Touch(_ground, 0.38f);
            Bed.Leave();
            GroundClicked?.Invoke(_ground);
        }
    }

    private void Carry(Vector2 point, bool alreadyHeld, bool released)
    {
        if (!alreadyHeld)
        {
            _reach = 0;
            _pickup = _carry.GetParent<Node3D>().GlobalPosition;
            _feeding?.BeforeLift();
            CancelChoice();
            _carry.Lift();
            _spring.World.Learned?.Invoke("H07",InputMethod.Drag);
            Bed.Leave(lift: true);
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
        if (!released && WideView && _spring.World.Layout.HasGrove && Pages?.TrackLeaf(point) == true) return;
        Bed.Highlight = Bed.OnBed(point);
        if (!released) return;
        _carry.Land(Bed.Highlight ? Bed : null);
        Bed.Highlight = false;
    }

    private void Cancel(bool interrupted = false)
    {
        if (!_gesture.Active)
            return;

        Cancelled?.Invoke();
        if (Flies.Held) Flies.Release();
        Bed.Cancel();
        Garden.Cancel();
        Orchard.Cancel();
        if (Can.Dragging) Can.Select(_spring.World.Travel.InTransit);
        if (_gesture.Owner.Id == _ball?.GetInstanceId())
            _ball.Control.Release(Intent.None, false, _lastPoint, Vector2.Zero);
        if (_gesture.Carrying)
            _carry.Land();
        if (!CapturingVisitor)
        {
            _feeding?.Withdraw();
            bool keepCup = interrupted && Pages?.OverEdge == true && Cup?.Dragging == true;
            if (!interrupted || Cup?.Dragging == true) Cup?.Cancel(immediately: interrupted);
            if (keepCup) Cup!.Click();
            Basket?.Cancel(retain: interrupted);
        }
        _gesture.Cancel();
        CurrentIntent = Intent.None;
        _speed.Reset(0);
        EndCapture();
    }

    private void EndCapture()
    {
        if (_apple!=0) Basket?.HoldFlight(_apple,false);
        _resumed = false;
        _pressedCup = null;
        if (Pages?.HoldingInTransit == false) Pages.EndEdge();
        Pages?.CancelSwipe();
        PageOwner = false;
        CapturingVisitor = false;
        _touch.End();
        _camera.SetInteraction(false);
        SetProcess(false);
    }
}
