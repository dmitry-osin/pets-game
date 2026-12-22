using Godot;
using Pets.Rules;

namespace Pets;

public partial class PantryPanel : CanvasLayer
{
    private WorldStage _world = null!;
    private LeafGaze _gaze = null!;
    private Node3D _head = null!;
    private PantryTray _fruit = null!, _berries = null!;
    private Control _touch = null!;
    private Vector2 _press;
    private bool _outside;
    private FruitKind? _pressed, _hover;
    private readonly Texture2D[] _icons = new Texture2D[FruitLibrary.Kinds.Length];
    private float _elapsed;
    private int _side;

    public Vector2 ApplePoint => _fruit.Point(FruitKind.Apple) ?? _fruit.GlobalPosition + _fruit.Center * _fruit.Scale;
    public string AppleCount => _fruit.Label(FruitKind.Apple);
    internal bool Hovering => _hover.HasValue;

    internal Texture2D Picture(FruitKind kind)
    {
        GetNode<SubViewport>("Icons").RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        return _icons[(int)kind];
    }

    public Vector2 Point(int index) => _fruit.Point((FruitKind)index) ?? _berries.Point((FruitKind)index) ?? Vector2.Zero;

    public override void _Ready()
    {
        _world = GetParent<WorldStage>();
        _gaze = _world.Pet.GetNode<LeafGaze>("Gaze");
        _head = (Node3D)_world.Pet.FindChild("Head", true, false);
        _touch = GetNode<Control>("Touch");
        _fruit = GetNode<PantryTray>("Touch/Fruit");
        _berries = GetNode<PantryTray>("Touch/Berries");
        if (_icons[0] == null) PrepareIcons();
        _berries.Berries = true;
        _touch.GuiInput += Handle;
        _touch.Resized += Layout;
        SetProcess(false);
    }

    private void PrepareIcons()
    {
        var stage = GetNode<SubViewport>("Icons");
        // Render a single transparent sheet once. Every repeated fruit shares its tile.
        var atlas = stage.GetTexture();
        foreach (var kind in FruitLibrary.Kinds)
        {
            int i = (int)kind;
            int x = i % 4, y = i / 4;
            var model = FruitLibrary.Create(kind);
            model.Position = new((x - 1.5f)*.6f, (1.5f - y)*.6f - .035f, 0);
            model.RotationDegrees = new(12, -12, -5);
            stage.AddChild(model);
            _icons[i] = new AtlasTexture { Atlas = atlas, Region = new(x*256,y*256,256,256), FilterClip = true };
        }
        _fruit.Icons = _berries.Icons = _icons;
    }

    public override void _ExitTree()
    {
        _touch.GuiInput -= Handle;
        _touch.Resized -= Layout;
        RequestReady();
    }

    internal void Open()
    {
        _world.Soundscape.Interface("kitchen/basket");
        _fruit.Fill(_world.Stock);
        _berries.Fill(_world.Stock);
        GetNode<SubViewport>("Icons").RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        _elapsed = 0;
        _pressed = _hover = null;
        _outside = false;
        _world.GetNode<Loupe>("Loupe").Hide();
        // Choose a side once. The targets must not drift when Leaf looks around.
        float face = _world.Camera.UnprojectPosition(_head.GlobalPosition).X / _touch.Size.X;
        _side = face < .405f ? 1 : face > .595f ? -1 : 0;
        Show();
        Layout();
        SetProcess(true);
    }

    private void Layout()
    {
        if (!Visible) return;
        var size = _touch.Size;
        float scale = Mathf.Min(size.X * (_side == 0 ? .365f : .245f), size.Y * .62f) / PantryTray.Width;
        var center = size * new Vector2(.5f + _side * .215f, .545f);
        float progress = Mathf.Ease(Mathf.Min(1, _elapsed / .34f), .28f);
        float spacing = Mathf.Lerp(.25f, _side == 0 ? .82f : .55f, progress);
        var apart = Vector2.Right * spacing * PantryTray.Width * scale;
        _fruit.Scale = _berries.Scale = Vector2.One * scale;
        _fruit.Position = center - apart - _fruit.Center * scale;
        _berries.Position = center + apart - _berries.Center * scale;
        _touch.Modulate = new Color(1, 1, 1, Mathf.Min(1, _elapsed * 7));
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        Layout();
        if (_elapsed >= .34f) SetProcess(false);
    }

    private void Close()
    {
        _gaze.BasketAim = null;
        _world.GetNode<Loupe>("Loupe").Show();
        _pressed = _hover = null;
        _outside = false;
        Hide();
        SetProcess(false);
    }

    public override void _Input(InputEvent input)
    {
        if (!Visible) return;
        if (input.IsActionPressed("cancel") || input.IsActionPressed("back"))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPaused || what == NotificationWMWindowFocusOut)
        {
            _pressed = null;
            _outside = false;
        }
    }

    private void Handle(InputEvent input)
    {
        if (!Visible || input is not InputEventMouse mouse) return;
        var point = mouse.Position;
        var offset = point - _world.Camera.UnprojectPosition(_head.GlobalPosition);
        _gaze.BasketAim = (offset * new Vector2(1,-1) / (_touch.Size.Y * .44f)).LimitLength();
        var hit = _fruit.Hit(point) ?? _berries.Hit(point);
        if (hit != _hover && hit == FruitKind.Apple) _world.Pet.GetNode<LeafFace>("Face").React("Smile");
        _hover = hit;
        _fruit.Lift(hit);
        _berries.Lift(hit);
        if (input.IsActionPressed("primary"))
        {
            _press = point;
            _pressed = hit;
            _outside = !_fruit.Contains(point) && !_berries.Contains(point);
        }
        else if (_pressed is { } held && point.DistanceTo(_press) > _touch.Size.Y * Gesture.MoveTolerance &&
                 input is InputEventMouseMotion)
        {
            Choose(held);
            _world.Pointer.DragFromPanel(point);
        }
        else if (input.IsActionReleased("primary"))
        {
            if (_pressed is { } picked && hit == picked) Choose(picked);
            else if (_outside) Close();
            _pressed = null;
            _outside = false;
        }
    }

    internal void Choose(FruitKind kind)
    {
        Close();
        _world.Soundscape.Interface("kitchen/basket");
        _world.Active.Food!.Basket.SelectFromPile(kind);
    }
}
