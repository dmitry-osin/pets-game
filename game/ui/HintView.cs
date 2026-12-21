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
    private float _inviteTime = -1, _tapDelay = 12;
    public bool Inviting { get; private set; }

    private bool _canHint;
    public bool TapHint { get; private set; }

    internal void InviteTap()
    {
        EndInvitation();
        TapHint = true;
        _tapDelay = 20;
        _inviteTime = 0;
    }

    internal void InviteHome() => _inviteTime = 0;
    private Control _lens = null!;
    private Control? _clock;
    private Vector2 _target, _tip;
    private float _previewSize;
    private float _age, _pulse, _side;

    public string Stage => _state.Stage.ToString();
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
        if (_food != null) _food.PortionTaken += CompletePortion;
        _touch.Stroked += Stroke;
        if (_ball != null) _ball.RolledToLeaf += Roll;
        _pointer.Pressed += Interrupt;
    }

    public override void _ExitTree() => Unbind();

    internal void Unbind()
    {
        if (_pointer == null) return;
        EndInvitation();
        _cloud.Pressed -= Highlight;
        if (_food != null) _food.PortionTaken -= CompletePortion;
        _touch.Stroked -= Stroke;
        if (_ball != null) _ball.RolledToLeaf -= Roll;
        _pointer.Pressed -= Interrupt;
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
        if (Inviting)
        {
            bool can = _canHint;
            bool kitchen = TapHint;
            EndInvitation();
            if (can) _world.Travel.ApproachSpring(TravelSource.Hint);
            else if (kitchen && _cup?.Sink is { } sink) sink.Highlight();
            else if (kitchen) _world.House.OpenRoom(Location.Kitchen, TravelSource.Hint);
            else _world.House.OpenOverview(TravelSource.Hint);
            return;
        }
        _state.Highlight();
        _pulse = 1;
        _hand.Hide();
        QueueRedraw();
    }

    private void CompletePortion(Serving portion, Intent gesture) =>
        Complete(portion.Kind == ServingKind.Sip ? Activity.Water : Activity.Apple, gesture);

    private void Roll() => Complete(Activity.Invite, Intent.Click);
    private void Stroke()
    {
        if (_pointer.WideView)
            Complete(Activity.Belly, Intent.Drag);
    }
    private void Complete(Activity wish, Intent gesture) => _state.Acknowledge(gesture, true, wish);

    private void Interrupt(ulong id)
    {
        EndInvitation();
        _state.Acknowledge(Intent.Pending, false);
        Clear();
    }

    private void Clear()
    {
        if (!_cloud.Visible) return;
        _cloud.Hide();
        _hand.Hide();
        QueueRedraw();
    }

    private Activity Suggestion()
    {
        if (!_pointer.WideView || (_pointer.CapturedId != 0 && !_pointer.CapturingVisitor) || _pointer.Selected.Kind != TargetKind.None ||
            _food?.Busy == true || _ball?.IsHeld == true)
            return Activity.Idle;
        return _activity.Wish switch
        {
            Activity.Apple when _basket?.ApplePosition == null => Activity.Idle,
            Activity.Water when _cup is not { Visible: true, Available: true } => Activity.Idle,
            var wish => wish
        };
    }

    internal void EndInvitation()
    {
        _inviteTime = -1;
        if (_canHint) _world.Spring.ClearTrail();
        _canHint = false;
        TapHint = false;
        if (!Inviting) return;
        Inviting = false;
        _picture.Texture = _icon;
        _gaze.HomeGlance = Vector2.Zero;
        WorldPreview.Windows(_world.GetNode<Node3D>("Meadow/House/Cottage"), 0);
        Clear();
    }

    private bool HomeInvitation(float dt)
    {
        if (_inviteTime < 0) return false;
        _inviteTime += dt;
        if (_world.Map.Opened || _world.House.Opened || !_pointer.PageFree ||
            _pointer.CapturedId != 0 || _inviteTime >= 7.5f)
        {
            EndInvitation();
            return false;
        }
        if (_inviteTime < 1.65f) return true;
        var cottage = _world.GetNode<Node3D>("Meadow/House/Cottage");
        if (!Inviting)
        {
            Inviting = true;
            _age = _pulse = 0;
            if (_canHint)
            {
                _world.Spring.Can.Home.Invited();
                _world.Spring.Publish();
            }
            _picture.Texture = GD.Load<Texture2D>(_canHint ? "res://ui/can.svg" : TapHint ? "res://ui/tap.svg" : "res://ui/home.svg");
        }
        _age += dt;
        bool here = TapHint && _cup?.Sink != null;
        var direction = _gaze.Track(_canHint ? _world.Spring.GlobalPosition : here ? _cup!.Sink!.Seat : cottage.GlobalPosition + Vector3.Up*2.35f);
        float glance = 1 - Mathf.SmoothStep(1.05f,1.58f,_age%3.1f);
        _gaze.HomeGlance = new Vector2(direction.X*0.68f,0.54f)*glance;
        if (_canHint) _world.Spring.Trail(_head.GlobalPosition, _age);
        if (!here && !_canHint) WorldPreview.Windows(cottage, 1.2f + 0.4f*Mathf.Sin(3*_age));
        _side = Mathf.Clamp(Size.Y * 0.145f, 84, 236);
        PlaceCloud(_camera.UnprojectPosition(_head.GlobalPosition));
        return true;
    }

    public override void _Process(double delta)
    {
        if (_world.Travel.Current == Location.Meadow && !_world.Water.Available && !_world.Water.Returning &&
            !_world.House.Opened && !_world.Map.Opened && !Inviting && _pointer.PageFree && _pointer.CapturedId == 0)
        {
            _tapDelay -= (float)delta;
            if (_tapDelay <= 0) InviteTap();
        }
        if (!_canHint && !Inviting && _world.Spring.Can.Home.State.Invite &&
            _world.Travel.Current is Location.Pots or Location.Orchard && !_world.Travel.AtSpring &&
            _pointer.PageFree && _pointer.CapturedId == 0 && _food?.Busy != true)
        {
            _canHint = true;
            _inviteTime = 0;
        }
        if (HomeInvitation((float)delta)) return;
        var wish = Suggestion();
        bool changed = _state.Wish != wish;
        if (_state.Advance(wish, delta) == HintStage.None)
        {
            Clear();
            return;
        }

        if (changed)
        {
            _age = _pulse = 0;
            int tile = wish switch
            {
                Activity.Apple => 1,
                Activity.Water => 2,
                Activity.Invite => 3,
                Activity.Belly => 4,
                _ => 5
            };
            _icon.Region = Tile(tile);
        }
        _age += (float)delta;
        _pulse = Mathf.Max(0, _pulse - (float)delta * 3);
        _side = Mathf.Clamp(Size.Y * 0.145f, 84, 236);
        var head = _camera.UnprojectPosition(_head.GlobalPosition);
        _target = TargetPoint(head);
        PlaceCloud(head);
        _hand.Visible = _state.Stage == HintStage.Demo;
        if (_hand.Visible) Demonstrate(head);
        QueueRedraw();
    }

    private static Rect2 Tile(int index) => new(256 * index, 0, 256, 256);

    private Vector2 TargetPoint(Vector2 head) => _state.Wish switch
    {
        Activity.Apple when _basket?.ApplePosition is Vector3 fruit => _camera.UnprojectPosition(fruit),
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
            float x = _lens.Position.X < head.X ? head.X + _side * 0.36f : head.X - _side * 1.36f;
            rect.Position = new Vector2(x, anchor.Y).Clamp(margin, edge);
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
    private void Demonstrate(Vector2 head)
    {
        float t = _state.Progress;
        bool serving = _state.Wish is Activity.Apple or Activity.Water;
        float reach = Mathf.SmoothStep(0, serving ? 0.11f : 0.18f, t);
        // Leave time for the first bite (1.06 s) or sip before fading the preview.
        float slide = serving ? Mathf.SmoothStep(0.14f, 0.43f, t) : Mathf.SmoothStep(0.23f, 0.83f, t);
        var approach = new Vector2(0.16f, 0.31f) * (1 - reach);
        var point = _target;
        float scale = 1;
        if (_state.Wish == Activity.Belly)
            point.X += _side * 0.21f * Mathf.Sin(slide * Mathf.Tau);
        else if (_state.Wish == Activity.Invite)
            scale -= 0.23f * Mathf.Pow(Mathf.Sin(Mathf.Pi * slide), 4);
        else
        {
            var goal = _camera.UnprojectPosition(_mouth.GlobalPosition) + Vector2.Down * (_side * 0.045f);
            point = point.Lerp(goal, slide);
            _previewSize = _side * Mathf.Lerp(0.36f, 0.26f, slide);
            point.Y -= Mathf.Sin(slide * Mathf.Pi) * _side * 0.46f;
        }
        _tip = point + approach * _side;
        var pose = _state.Wish switch
        {
            Activity.Belly => HandView.Shape.Stroke,
            Activity.Invite => HandView.Shape.Reach,
            _ => reach < 1 ? HandView.Shape.Reach : HandView.Shape.Grip
        };
        ((AtlasTexture)_hand.Texture).Region = HandView.Tile(pose);
        HandView.Place(_hand, _tip, _side * 0.68f * scale, serving && _target.X < head.X,
            _state.Wish == Activity.Belly);
        float fade = Mathf.SmoothStep(0, 0.13f, t) * (1 - Mathf.SmoothStep(0.86f, 1, t));
        _hand.Modulate = new Color(1, 1, 1, 0.78f * fade);
    }

    public override void _Draw()
    {
        if (!_cloud.Visible || _state.Stage is HintStage.None or HintStage.Invitation) return;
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
        if (_hand.Visible && _state.Wish is Activity.Apple or Activity.Water)
            DrawTextureRect(_icon, Square(_tip, _previewSize), false, _hand.Modulate);
    }

    private static Rect2 Square(Vector2 center, float size) =>
        new(center - Vector2.One * (size * 0.5f), Vector2.One * size);
}
