using Godot;

namespace Pets;

public partial class Loupe : CanvasLayer
{
    private WorldStage _world = null!;
    private MeadowCamera _camera = null!;
    private Node3D _pet = null!;
    private TextureButton _button = null!;
    private Control _minus = null!;
    private Control? _clock;
    private BasketView? _basket;
    private FeedingView? _feeding;
    private float _rest;
    private float _opacity;
    private bool _afterStroke;

    public override void _Ready()
    {
        _world = GetParent<WorldStage>();
        _camera = GetNode<MeadowCamera>("../Camera");

        _pet = GetNode<Node3D>("../Target");
        _button = GetNode<TextureButton>("Button");
        _minus = _button.GetNode<Control>("Minus");
        _clock = GetNodeOrNull<Control>("../../Pause/Clock");
        _button.Pressed += Toggle;
    }

    internal void Bind(LocationView place)
    {
        _feeding = place.Food;
        _basket = _feeding?.Basket;
        _rest = _opacity = 0;
        _afterStroke = false;
        _button.Visible = _minus.Visible = false;
        _button.Disabled = true;
    }

    public override void _ExitTree()
    {
        _button.Pressed -= Toggle;
        RequestReady();
    }

    private void Toggle() => _camera.SetClose(!_camera.View.Close);

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool close = _camera.View.Close;
        if (_camera.Stroking)
            _afterStroke = true;
        if (_world.Fireflies.Engaged || _world.Bed.Busy || !_camera.Available || _world.Garden.Choosing || _world.Spring.Can.Selected ||
            _basket?.Choosing == true || _feeding?.Busy == true)
            _rest = 0;
        else
        {
            _rest = _afterStroke ? 1 : _rest + dt;
            _afterStroke = false;
        }

        bool show = close || (!_camera.Transitioning && _rest >= 0.8f);
        _opacity = Mathf.MoveToward(_opacity, show ? 1 : 0, dt * 5);
        _button.Visible = _opacity > 0;
        _button.Modulate = new Color(1, 1, 1, _opacity);
        _button.Disabled = !show || _opacity < 0.65f || _camera.Transitioning;
        _button.MouseFilter = _button.Disabled ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
        if (show)
        {
            _minus.Visible = close;
            Place(close);
        }
    }

    private void Place(bool close)
    {
        var size = GetViewport().GetVisibleRect().Size;
        float side = Mathf.Clamp(size.Y * 0.098f, 64, 124);
        _button.Size = Vector2.One * side;
        var edge = (size - _button.Size - Vector2.One * 18).Max(Vector2.One * 14);
        if (close)
        {
            _button.Position = edge;
            return;
        }

        var center = _camera.UnprojectPosition(_pet.GlobalPosition + Vector3.Up);
        var point = center + new Vector2(side * 1.24f, -side * 1.58f);
        var candidate = new Rect2(point.Clamp(Vector2.One * 14, edge).Round(), _button.Size);
        if (point.X > edge.X || (_clock != null && _clock.GetGlobalRect().Intersects(candidate)))
            point.X = center.X - side * 2.24f;
        if (_feeding?.Cup.Sink?.Covers(new Rect2(point, _button.Size)) == true)
            point.Y = center.Y + side*.3f;
        if (_world.Travel.AtSpring || _world.Garden.Covers(new Rect2(point, _button.Size)) || _world.Orchard.Covers(new Rect2(point, _button.Size)))
        {
            point.Y = center.Y + side*1.04f;
            var can = _world.Spring.Can;
            if (can.Visible && new Rect2(point, _button.Size).Grow(side*.74f).HasPoint(
                    _camera.UnprojectPosition(can.GlobalPosition + Vector3.Up*.36f)))
                point.X = center.X - side*2.24f;
        }
        _button.Position = point.Clamp(Vector2.One * 14, edge).Round();
    }
}
