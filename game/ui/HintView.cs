using Godot;
using Pets.Rules;

namespace Pets;

public partial class HintView : Control
{
    private readonly HintState _state = new();
    private PointerRouter _pointer = null!;
    private LeafActivity _activity = null!;
    private TouchZones _touch = null!;
    private FeedingView? _food;
    private BasketView? _basket;
    private CupView? _cup;
    private BallBody? _ball;
    private MeadowCamera _camera = null!;
    private Node3D _head = null!, _mouth = null!;
    private TextureButton _cloud = null!;
    private TextureRect _hand = null!;
    private AtlasTexture _icon = null!;
    private TextureRect _picture = null!;
    private LeafGaze _gaze = null!;
    private WorldStage _world = null!;
    private WishKind? _shown, _bedside;
    private double _quietAfter;
    private bool _home;
    public bool TapHint => _shown == WishKind.Tap || _shown == WishKind.Water && !_world.Water.Available;
    public bool Inviting => TapHint || _shown is WishKind.Home or WishKind.Can or WishKind.Change;
    public string Prompt => (_bedside ?? _shown)?.ToString() ?? "";

    internal void Morning()
    {
        CancelAttempts();
        _example = null;
        _quietAfter = 0;
        _world.Invitations = default;
        ResetInterest();
        StopGuide();
    }

    internal void InviteTap()
    {
        _quietAfter = _world.ActiveSeconds + 1.65;
    }

    internal void InviteHome()
    {
        _home = true;
        _quietAfter = _world.ActiveSeconds + 1.65;
    }

    private Control _lens = null!;
    private Control? _clock;
    private Vector2 _target, _tip;
    private float _previewSize;
    private float _age, _pulse, _side;

    public string Stage => (_assistance==HintStage.None ? _state.Stage : _assistance).ToString();
    internal SkillMemory Memory => _state.Memory;
    private bool _appleAvailable;
    internal string SpokenHint(out InputMethod method,out bool difficulty)
    {
        difficulty=_assistance!=HintStage.None;
        method=difficulty ? Memory.Method : _state.Method;
        if(difficulty)
        {
            if(Memory.Target==HelpAction.Drink && _world.Water.Available) return "H03";
            return Memory.Target==HelpAction.Feed && _source is FruitView {Kind:FruitKind.Apple} ? "H02" : "";
        }
        if(_shown==WishKind.Can) return "H04";
        if(_shown==WishKind.Sleep) return "H09";
        if(!LocalTarget || _state.Stage is HintStage.None or HintStage.Invitation) return "";
        return _shown switch
        {
            WishKind.Food when _appleAvailable=>"H02",
            WishKind.Water when _world.Water.Available=>"H03",
            WishKind.Ball=>"H08",
            _=>""
        };
    }

    public string WishName => _state.Wish.ToString();
    public int LearnedCount => _state.LearnedCount;

    internal void Bind(LocationView place, LeafActivity activity, PointerRouter pointer)
    {
        _pointer = pointer;
        _activity = activity;
        var world = place.Stage;
        _world = world;
        _gaze = world.Pet.GetNode<LeafGaze>("Gaze");
        _food = place.Food;
        _basket = _food?.Basket;
        _cup = _food?.Cup;
        _ball = place.Ball;
        _camera = world.Camera;
        _lens = world.GetNode<Control>("Loupe/Button");
        _clock = world.GetNodeOrNull<Control>("../Pause/Clock");
        _touch = activity.GetNode<TouchZones>("../Touch");
        var model = activity.GetNode("../Model");
        _head = (Node3D)model.FindChild("Head", true, false);
        _mouth = (Node3D)model.FindChild("Mouth", true, false);
        _cloud = GetNode<TextureButton>("Cloud");
        _hand = GetNode<TextureRect>("Hand");
        _picture = _cloud.GetNode<TextureRect>("Icon");
        _icon = (AtlasTexture)_picture.Texture;
        _cloud.Pressed += Highlight;
        _touch.Stroked += Stroke;
        if (_ball != null) _ball.RolledToLeaf += Roll;
        _pointer.Pressed += Interrupt;
        _pointer.Missed += Attempt;
        _pointer.Cancelled += CancelAttempts;
        world.Travel.Departing += Depart;
        ResetInterest();
    }

    public override void _ExitTree() => Unbind();

    internal void Unbind()
    {
        if (_pointer == null) return;
        EndInvitation();
        _cloud.Pressed -= Highlight;
        _touch.Stroked -= Stroke;
        if (_ball != null) _ball.RolledToLeaf -= Roll;
        _pointer.Pressed -= Interrupt;
        _pointer.Missed -= Attempt;
        _pointer.Cancelled -= CancelAttempts;
        CancelAttempts();
        _example = null;
        _world.Travel.Departing -= Depart;
        _pointer = null!;
        _state.Advance(Activity.Idle, 0);
        Clear();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPaused) Hide();
        if (what == NotificationUnpaused) Show();
    }

    private void Highlight()
    {
        if (_bedside != null)
        {
            _bedside = null;
            Clear();
            _world.Bed.ShowTable();
            return;
        }
        if (_shown is { } offered && Invitation.IsActivity(offered))
        {
            if (offered is not (WishKind.Ball or WishKind.Belly) ||
                Invitation.Destination(offered,_world.Travel.State.Origin)!=_world.Travel.State.Origin)
            {
                AcceptActivity(offered);
                return;
            }
            _accepted = true;
            _world.Invitations = _world.Invitations.Played(offered,_world.ActiveSeconds);
        }
        switch (_shown)
        {
            case WishKind.Change:
                EndInvitation();
                if (_world.Travel.Current != Location.Grove) _world.Map.Guide(new(Location.Grove));
                return;
            case WishKind.Can:
                EndInvitation();
                _world.Travel.ApproachSpring(TravelSource.Hint);
                return;
            case WishKind.Sleep:
                EndInvitation();
                _world.Bed.Guide();
                return;
            case WishKind.Home:
                EndInvitation();
                _world.House.OpenOverview(TravelSource.Hint);
                return;
            case WishKind.Tap:
            case WishKind.Water when !_world.Water.Available:
                EndInvitation();
                if (_cup?.Sink is { } sink) sink.Highlight();
                else _world.House.OpenRoom(Location.Kitchen, TravelSource.Hint);
                return;
            case WishKind.Water:
                _cup?.BringNear();
                break;
            case WishKind.Food:
                GuideFood();
                return;
        }
        _state.Highlight();
        _pulse = 1;
        _hand.Hide();
        QueueRedraw();
    }

    internal void CompletePortion(Serving portion, Intent gesture) =>
        Complete(portion.Kind == ServingKind.Sip ? Activity.Water : Activity.Apple, gesture);

    private void Roll() => Complete(Activity.Invite, Intent.Click);
    private void Stroke()
    {
        if (_pointer.WideView)
            Complete(Activity.Belly, Intent.Drag);
    }
    private void Complete(Activity wish, Intent gesture)
    {
        bool serving = wish is Activity.Apple or Activity.Water;
        var id = serving ? _food!.Interaction : _pointer.Interaction;
        var method = gesture==Intent.Drag ? InputMethod.Drag : InputMethod.Click;
        bool shown = _example==(wish,method) && _world.ActiveSeconds<=_exampleUntil;
        _state.Acknowledge(gesture,true,wish,id,shown);
        if (serving) _completed = id;
        _example = null;
        CancelAttempts();
    }

    private void Interrupt(ulong id)
    {
        HideAssistance();
        if (Guiding && !Related(id)) StopGuide();
        else if (Guiding) _guideUntil = _world.ActiveSeconds+15;
        Played(id);
        ResetInterest();
        EndInvitation();
        _quietAfter = _world.ActiveSeconds + 1.65;
    }

    private void Clear()
    {
        if (!_cloud.Visible && !_hand.Visible) return;
        _cloud.Hide();
        _hand.Hide();
        QueueRedraw();
    }

    internal void EndInvitation()
    {
        if (_bedside != null)
        {
            _bedside = null;
            Clear();
        }
        _home = false;
        // Restoring a different room detaches the initial meadow before it ever displays a request.
        if (_shown != null) _world.Prompts.Dismiss(_world.ActiveSeconds);
        EndDisplay();
    }

    private void EndDisplay()
    {
        if (_shown == null) return;
        if (_shown == WishKind.Can) _world.Spring.ClearTrail();
        if (Invitation.IsActivity(_shown.Value) && !_accepted)
            _world.Invitations = _world.Invitations.Ignored(_shown.Value,_world.ActiveSeconds);
        _activity.Considering = false;
        _shown = null;
        _picture.Texture = _icon;
        _gaze.HomeGlance = Vector2.Zero;
        _world.Light.Invite(0);
        _activity.EndRequest();
        _state.Advance(Activity.Idle, 0);
        Clear();
    }

    private WishKind? Optional()
    {
        if (_world.Readiness.Pending && !_world.Bed.State.InBed && !_world.Bed.State.Tray.Open &&
            !_world.Album.Opened && !_world.Map.Opened && !_world.House.Choosing) return WishKind.Change;
        if (_home) return WishKind.Home;
        if (_world.Spring.Can.Home.State.Invite && !_world.Travel.AtSpring &&
            _world.Travel.Current is Location.Pots or Location.Orchard) return WishKind.Can;
        // An empty cup is also the pending invitation after a restart in any room.
        if (!_world.Water.Available && !_world.Water.Returning &&
            _world.Prompts.CanSuggestTap(_world.ActiveSeconds)) return WishKind.Tap;
        return Suggest();
    }

    private bool Busy(WishKind? offer)
    {
        if (_world.Fireflies.Engaged || _world.Bed.Busy || !_pointer.PageFree || _pointer.CapturedId != 0 || _food?.Busy == true || _ball?.IsHeld == true ||
            _world.Water.Returning || _cup?.Sink?.Running == true || _world.Spring.Running ||
            _world.Travel.InTransit || _world.Orchard.Shaking || _world.Spring.Life.Watching)
            return true;
        if (_world.Prompts.Showing is { } showing) return showing switch
        {
            WishKind.Ball => _ball?.IsHeld == true,
            WishKind.Tap => _world.Water.Available,
            _ => false
        };
        if (_world.ActiveSeconds < _quietAfter || Guiding) return true;
        if (_activity.Quiet) return false;
        return offer is not (WishKind.Ball or WishKind.Belly) || _world.Prompts.Pending(_world.ActiveSeconds) != null;
    }

    private void ShowInvitation()
    {
        if (_shown == WishKind.Change)
        {
            PlaceCloud(_camera.UnprojectPosition(_head.GlobalPosition));
            if (_world.Readiness.Pending && _cloud.IsVisibleInTree())
                _world.ChangeOffered?.Invoke();
            return;
        }
        bool can = _shown == WishKind.Can;
        bool here = TapHint && _cup?.Sink != null;
        var cottage = _world.GetNode<Node3D>("Meadow/House/Cottage");
        var direction = _gaze.Track(can ? _world.Spring.GlobalPosition : here ? _cup!.Sink!.Seat : cottage.GlobalPosition + Vector3.Up*2.35f);
        float glance = 1 - Mathf.SmoothStep(1.05f,1.58f,_age%3.1f);
        _gaze.HomeGlance = new Vector2(direction.X*0.68f,0.54f)*glance;
        if (can) _world.Spring.Trail(_head.GlobalPosition, _age);
        if (!here && !can) _world.Light.Invite(1.2f + 0.4f*Mathf.Sin(3*_age));
        PlaceCloud(_camera.UnprojectPosition(_head.GlobalPosition));
    }

    private void BeginDisplay(WishKind kind, Activity wish)
    {
        _shown = kind;
        _accepted = false;
        _interest = null;
        _age = _pulse = 0;
        if (kind==WishKind.Change)
        {
            _picture.Texture = GD.Load<Texture2D>("res://ui/cocoon.svg");
            return;
        }
        if (kind>=WishKind.Flowers)
        {
            _activity.Considering = true;
            _picture.Texture = new AtlasTexture { Atlas=_activities,Region=Tile((int)kind-(int)WishKind.Flowers) };
            _world.Pet.GetNode<LeafFace>("Face").Voice.PlayCue("invite");
            return;
        }
        if (kind==WishKind.Ball)
        {
            _activity.Considering = true;
            if (_ball==null) { _icon.Region = Tile(3); return; }
        }
        if (Inviting)
        {
            if (kind == WishKind.Can)
            {
                _world.Spring.Can.Home.Invited();
                _world.Spring.Publish();
            }
            _home = false;
            _picture.Texture = GD.Load<Texture2D>(kind == WishKind.Can ? "res://ui/can.svg" : TapHint ? "res://ui/tap.svg" : "res://ui/home.svg");
            return;
        }
        _activity.Request(wish);
        int tile = wish switch
        {
            Activity.Apple => 1,
            Activity.Water => 2,
            Activity.Invite => 3,
            Activity.Belly => 4,
            _ => 5
        };
        _icon.Region = Tile(tile);
        if (kind == WishKind.Food)
        {
            var path = FoodPath.Find(_world.Snapshot());
            FruitKind? fruit = path.Length>0 ? path[^1].Kind : null;
            _appleAvailable=fruit==FruitKind.Apple;
            _mealPoint = path.Length==1 ? _basket?.Locate(path[0]) : null;
            _picture.Texture = fruit switch
            {
                null => GD.Load<Texture2D>("res://ui/map.svg"),
                FruitKind.Apple => _icon,
                _ => _world.PantryPanel.Picture(fruit.Value)
            };
        }
    }

    public override void _Process(double delta)
    {
        var need = _world.Bed.Need;
        if (need != null && _pointer.CapturedId == 0 && !_world.Bed.State.Selected)
        {
            if (_shown != null) EndInvitation();
            if (_bedside != need)
            {
                _bedside = need;
                _age = _pulse = 0;
                _picture.Texture = _icon;
                _icon.Region = Tile(need == WishKind.Water ? 2 : 1);
            }
            _age += (float)delta;
            _side = Mathf.Clamp(Size.Y * .145f,84,236);
            PlaceCloud(_camera.UnprojectPosition(_head.GlobalPosition));
            return;
        }
        if (_bedside != null) EndInvitation();
        GuideFrame();
        if (Assist()) return;
        var offer = Optional();
        var queue = _world.Prompts;
        // A station can summon the shared cup even when it is in another room.
        // Defer care before opening a reminder on a floor without a station.
        var current = queue.Next(_world.ActiveSeconds, Busy(offer), offer, canServe: _food != null);
        if (_shown != current) EndDisplay();
        if (current is not { } kind) return;
        var wish = ActivityChoice.ForPrompt(kind,_ball!=null);
        if (_shown == null) BeginDisplay(kind, wish);
        _age += (float)delta;
        _pulse = Mathf.Max(0, _pulse - (float)delta * 3);
        _side = Mathf.Clamp(Size.Y * 0.145f, 84, 236);
        if (Inviting)
        {
            ShowInvitation();
            return;
        }
        if (kind>=WishKind.Flowers || kind==WishKind.Ball && _ball==null)
        {
            Look(kind,_age%3);
            PlaceCloud(_camera.UnprojectPosition(_head.GlobalPosition));
            return;
        }
        if (kind==WishKind.Ball) Look(kind,_age%3);
        _state.Advance(wish, delta, queued: true);
        var head = _camera.UnprojectPosition(_head.GlobalPosition);
        _target = TargetPoint(head);
        PlaceCloud(head);
        _hand.Visible = _cloud.Visible && LocalTarget && _state.Stage == HintStage.Demo;
        if (_hand.Visible) ShowExample(wish,_state.Method,_state.Progress,head);
        QueueRedraw();
    }

    private Vector3? _mealPoint;
    private bool LocalTarget => _shown switch
    {
        WishKind.Food => _mealPoint.HasValue,
        WishKind.Water => _cup is { Visible: true, Available: true },
        _ => true
    };

    private static Rect2 Tile(int index) => new(256 * index, 0, 256, 256);

    private Vector2 TargetPoint(Vector2 head) => _state.Wish switch
    {
        Activity.Apple when _mealPoint is Vector3 fruit => _camera.UnprojectPosition(fruit),
        Activity.Water when _cup != null => _camera.UnprojectPosition(_cup.Model.GlobalPosition),
        Activity.Invite when _ball != null => _camera.UnprojectPosition(_ball.GlobalPosition),
        Activity.Belly => head + Vector2.Up * (_side * 0.22f),
        _ => head
    };

    private void PlaceCloud(Vector2 head)
    {
        var margin = Vector2.One * 10;
        var size = Vector2.One * _side;
        var anchor = head - new Vector2(Inviting ? 1.23f : 0.5f, 1.59f) * _side;
        anchor.Y += Mathf.Sin(_age * 3) * _side * 0.025f;
        var edge = (Size - size - margin).Max(margin);
        var rect = new Rect2(anchor.Clamp(margin, edge), size);
        if (Overlaps(rect))
        {
            // The lens can sit directly above the head during a roll.
            var lens = _lens.GetGlobalRect();
            float left = Mathf.Min(head.X - _side * 1.36f, lens.Position.X - _side - margin.X);
            float right = Mathf.Max(head.X + _side * .36f, lens.End.X + margin.X);
            bool preferLeft = lens.GetCenter().X >= head.X;
            rect.Position = new Vector2(preferLeft ? left : right, anchor.Y).Clamp(margin, edge);
            if (Overlaps(rect))
                rect.Position = new Vector2(preferLeft ? right : left, anchor.Y).Clamp(margin, edge);
        }
        if (_cup?.Sink?.Covers(rect) == true)
        {
            rect.Position = new Vector2(head.X - 1.65f*_side, head.Y - .3f*_side).Clamp(margin, edge);
            if (_cup.Sink.Covers(rect) || Overlaps(rect))
                rect.Position = new Vector2(head.X + .8f*_side, head.Y - .3f*_side).Clamp(margin, edge);
            if (_cup.Sink.Covers(rect) || Overlaps(rect)) { Clear(); return; }
        }
        _cloud.Size = size;
        _cloud.PivotOffset = size * 0.5f;
        _cloud.Position = rect.Position.Round();
        float appear = Mathf.SmoothStep(0, 0.22f, _age);
        _cloud.Scale = Vector2.One * (0.84f + 0.16f * appear - 0.09f * _pulse);
        _cloud.Modulate = new Color(1, 1, 1, Mathf.Max(0.15f, appear));
        _cloud.Show();
    }

    private bool Overlaps(Rect2 rect) =>
        (_lens.Visible && _lens.GetGlobalRect().Intersects(rect)) ||
        (_clock != null && _clock.GetGlobalRect().Intersects(rect));

    // The glove and the small preview are canvas graphics. They never own a gesture.
    private void ShowExample(Activity wish, InputMethod method, float t, Vector2 head)
    {
        _example = (wish,method);
        _exampleUntil = _world.ActiveSeconds+12;
        bool serving = wish is Activity.Apple or Activity.Water;
        if (serving && method==InputMethod.Click)
        {
            HandView.ShowClicks(_hand,_target,head,_side,t);
            return;
        }
        float reach = Mathf.SmoothStep(0, serving ? 0.11f : 0.18f, t);
        // Leave time for the first bite (1.06 s) or sip before fading the preview.
        float slide = serving ? Mathf.SmoothStep(0.14f, 0.43f, t) : Mathf.SmoothStep(0.23f, 0.83f, t);
        var approach = new Vector2(0.16f, 0.31f) * (1 - reach);
        var point = _target;
        float scale = 1;
        if (wish == Activity.Belly)
            point.X += _side * 0.21f * Mathf.Sin(slide * Mathf.Tau);
        else if (wish == Activity.Invite)
            scale -= 0.23f * Mathf.Pow(Mathf.Sin(Mathf.Pi * slide), 4);
        else
        {
            var goal = _camera.UnprojectPosition(_mouth.GlobalPosition) + Vector2.Down * (_side * 0.045f);
            point = point.Lerp(goal, slide);
            _previewSize = _side * Mathf.Lerp(0.36f, 0.26f, slide);
            float lift = Mathf.Min(_side*.46f,_target.DistanceTo(goal)*.19f);
            point.Y -= Mathf.Sin(slide * Mathf.Pi) * lift;
        }
        _tip = point + approach * _side;
        var pose = wish switch
        {
            Activity.Belly => HandView.Shape.Stroke,
            Activity.Invite => HandView.Shape.Reach,
            _ => reach < 1 ? HandView.Shape.Reach : HandView.Shape.Grip
        };
        ((AtlasTexture)_hand.Texture).Region = HandView.Tile(pose);
        HandView.Place(_hand, _tip, _side * 0.68f * scale, serving && _target.X < head.X,
            wish == Activity.Belly);
        float fade = Mathf.SmoothStep(0, 0.13f, t) * (1 - Mathf.SmoothStep(0.86f, 1, t));
        _hand.Modulate = new Color(1, 1, 1, 0.78f * fade);
    }

    public override void _Draw()
    {
        DrawGuide();
        if (_assistance!=HintStage.None) { DrawAssistance(); return; }
        if (!_cloud.Visible || !LocalTarget || _state.Stage is HintStage.None or HintStage.Invitation) return;
        float radius = _side * (_state.Wish switch
        {
            Activity.Apple => 0.24f,
            Activity.Water => 0.33f,
            Activity.Belly or Activity.Rest => 0.47f,
            _ => 0.39f
        });
        for (int i = 0; i < 7; ++i)
        {
            float angle = Mathf.Tau * i / 7 + _age * 0.58f;
            float wave = (1 + Mathf.Sin(_age * 6 + 2.5f * i)) * 0.5f;
            var center = _target + Vector2.FromAngle(angle) * radius * (1 + wave * 0.16f + _pulse * 0.22f);
            float width = _side * (0.064f + 0.11f * wave + 0.04f * _pulse);
            DrawCircle(center, width * 0.62f, new Color(1, 0.71f, 0.14f, 0.22f));
            DrawTextureRectRegion(_icon.Atlas, Square(center, width), Tile(7));
        }
        if (_hand.Visible && _state.Method==InputMethod.Drag && _state.Wish is Activity.Apple or Activity.Water)
            DrawTextureRect(_picture.Texture, Square(_tip, _previewSize), false, _hand.Modulate);
    }

    private static Rect2 Square(Vector2 center, float size) =>
        new(center - Vector2.One * (size * 0.5f), Vector2.One * size);
}
