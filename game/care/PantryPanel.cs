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
    private bool _pressed, _outside;
    private float _elapsed;
    private int _side;

    public Vector2 ApplePoint => _fruit.GlobalPosition + _fruit.Center * _fruit.Scale;
    public string AppleCount => _fruit.Count;
    internal bool Hovering { get; private set; }

    public override void _Ready()
    {
        _world = GetParent<WorldStage>();
        _gaze = _world.Pet.GetNode<LeafGaze>("Gaze");
        _head = (Node3D)_world.Pet.FindChild("Head", true, false);
        _touch = GetNode<Control>("Touch");
        _fruit = GetNode<PantryTray>("Touch/Fruit");
        _berries = GetNode<PantryTray>("Touch/Berries");
        var apple = GetNode<SubViewport>("Apple");
        foreach (Node3D bite in apple.GetNode("Model").FindChildren("Bite*", "Node3D", false, false))
            bite.Hide();
        _fruit.Icon = apple.GetTexture();
        _berries.Berries = true;
        _touch.GuiInput += Handle;
        _touch.Resized += Layout;
        SetProcess(false);
    }

    public override void _ExitTree()
    {
        _touch.GuiInput -= Handle;
        _touch.Resized -= Layout;
        RequestReady();
    }

    internal void Open()
    {
        var stock = _world.Stock.Count(FruitKind.Apple);
        _fruit.Fill(PileView.For(stock), PileView.Label(stock));
        GetNode<SubViewport>("Apple").RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        _elapsed = 0;
        _pressed = _outside = Hovering = false;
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
        _pressed = _outside = Hovering = false;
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
            _pressed = _outside = false;
    }

    private void Handle(InputEvent input)
    {
        if (!Visible || input is not InputEventMouse mouse) return;
        var point = mouse.Position;
        var offset = point - _world.Camera.UnprojectPosition(_head.GlobalPosition);
        _gaze.BasketAim = (offset * new Vector2(1,-1) / (_touch.Size.Y * .44f)).LimitLength();
        bool hit = _fruit.Hit(point);
        if (hit && !Hovering) _world.Pet.GetNode<LeafFace>("Face").React("Smile");
        Hovering = hit;
        _fruit.Lift(hit);
        if (input.IsActionPressed("primary"))
        {
            _press = point;
            _pressed = hit;
            _outside = !_fruit.Contains(point) && !_berries.Contains(point);
        }
        else if (_pressed && point.DistanceTo(_press) > _touch.Size.Y * Gesture.MoveTolerance &&
                 input is InputEventMouseMotion)
        {
            Choose(FruitKind.Apple);
            _world.Pointer.DragFromPanel(point);
        }
        else if (input.IsActionReleased("primary"))
        {
            if (_pressed && hit) Choose(FruitKind.Apple);
            else if (_outside) Close();
            _pressed = _outside = false;
        }
    }

    internal void Choose(FruitKind kind)
    {
        Close();
        _world.Active.Food!.Basket.SelectFromPile(kind);
    }
}
