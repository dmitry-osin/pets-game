using Godot;
using Pets.Rules;

namespace Pets;

public partial class HandView : CanvasLayer
{
    internal enum Shape { Relax, Point, Stroke, Tickle, Reach, Grip, Support }
    [Export] public Texture2D Sheet { get; set; } = null!;

    private PointerRouter _router = null!;
    private Camera3D _camera = null!;
    private Node3D _head = null!;
    private TextureRect? _example;
    private float _still;
    private TextureRect _glove = null!, _previous = null!;
    private readonly AtlasTexture[] _frames = new AtlasTexture[7];
    private Vector2 _point;
    private Shape _shape;
    private bool _focused, _inside;
    private float _blend = 1, _beat;

    private readonly Control _tool = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    public string Pose => !_tool.Visible ? _shape.ToString() :
        _router.Easel.Tool.Ink == Ink.Sponge ? "Sponge" : "Brush";

    private void PaintCursor()
    {
        if (_router == null || !_router.IsInsideTree() || !_router.Easel.Opened) return;
        var easel = _router.Easel;
        PaintPalette.Cursor(_tool, _point, easel.Tool, easel.PaperRect().Size.X / CanvasView.Width,
            GetViewport().GetVisibleRect().Size.Y * .075f);
    }

    internal void Bind(WorldStage world)
    {
        _tool.Hide();
        _glove.Show();
        _router = world.Pointer;
        _example = world.GetNode<TextureRect>("Wish/View/Hand");
        _camera = world.Camera;
        _head = (Node3D)world.Pet.GetNode("Model").FindChild("Head", true, false);
        _shape = Shape.Relax;
        _beat = 0;
        _blend = 1;
        _previous.Hide();
        _glove.Texture = _frames[0];
        _glove.Rotation = 0;
        _glove.Modulate = Colors.White;
    }

    internal void Unbind()
    {
        _tool.Hide();
        _glove.Show();
        _example = null;
        _router = null!;
        _camera = null!;
        _head = null!;
    }

    public override void _Ready()
    {
        if (_tool.GetParent() == null)
        {
            AddChild(_tool);
            _tool.Hide();
            _tool.Draw += PaintCursor;
        }
        _glove = GetNode<TextureRect>("Glove");
        _previous = GetNode<TextureRect>("Previous");
        for (int i = 0; i < _frames.Length; i++)
            _frames[i] = new AtlasTexture { Atlas = Sheet, Region = Tile((Shape)i) };

        var window = GetWindow();
        window.FocusEntered += Focus;
        window.FocusExited += Blur;
        window.MouseEntered += Enter;
        window.MouseExited += Leave;
        _focused = window.HasFocus() || DisplayServer.GetName() == "headless";
        Enter();
    }

    public override void _ExitTree()
    {
        var window = GetWindow();
        window.FocusEntered -= Focus;
        window.FocusExited -= Blur;
        window.MouseEntered -= Enter;
        window.MouseExited -= Leave;
        Leave();
        RequestReady();
    }

    private void Focus()
    {
        _focused = true;
        Enter();
    }

    private void Blur()
    {
        _focused = false;
        Leave();
    }

    private void Enter() => Locate(GetViewport().GetMousePosition());
    private void Leave()
    {
        _inside = false;
        Hide();
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    private void Locate(Vector2 point)
    {
        _point = point;
        bool inside = _focused && GetViewport().GetVisibleRect().HasPoint(point);
        if (!inside)
        {
            Leave();
            return;
        }
        if (_inside) return;
        _inside = true;
        Show();
        Input.MouseMode = Input.MouseModeEnum.Hidden;
    }

    public override void _Input(InputEvent input)
    {
        if (input is not InputEventMouse mouse) return;
        if (mouse.Position!=_point || input is InputEventMouseButton) _still = 0;
        Locate(mouse.Position);
    }

    // Only the router knows which object owns a press, even over a button.
    internal void ShowGesture(Intent intent, Target target)
    {
        var next = target.Kind switch
        {
            TargetKind.Ground or TargetKind.Decoration or TargetKind.Panel => Shape.Point,
            TargetKind.Object when intent is Intent.Drag or Intent.Held => Shape.Grip,
            TargetKind.Object => Shape.Reach,
            TargetKind.Leaf when intent == Intent.Held => Shape.Support,
            TargetKind.Leaf when _router.Selected.Kind != TargetKind.None && intent != Intent.Drag => Shape.Point,
            TargetKind.Leaf => TouchShape(intent),
            _ => Shape.Relax
        };
        if (next == _shape) return;
        _previous.Texture = _glove.Texture;
        _shape = next;
        _glove.Texture = _frames[(int)next];
        _blend = 0;
    }

    private Shape TouchShape(Intent intent) => _router.PreviewZone(_point) switch
    {
        Zone.Nose or Zone.Antenna when intent != Intent.Drag => Shape.Point,
        Zone.Belly or Zone.Side => Shape.Tickle,
        _ => Shape.Stroke
    };

    internal static Rect2 Tile(Shape shape) => new(256 * (int)shape, 0, 256, 256);

    internal static void ShowClicks(TextureRect glove, Vector2 from, Vector2 to, float side, float t)
    {
        var point = from.Lerp(to,Mathf.SmoothStep(.31f,.65f,t));
        float press = Mathf.Max(0,1-Mathf.Min(Mathf.Abs(t-.19f),Mathf.Abs(t-.78f))/.1f);
        ((AtlasTexture)glove.Texture).Region = Tile(Shape.Point);
        Place(glove,point,side*(.68f-.1f*press),to.X>from.X,false);
        float fade = Mathf.SmoothStep(0,.1f,t)*(1-Mathf.SmoothStep(.88f,1,t));
        glove.Modulate = new Color(1,1,1,.78f*fade);
    }

    internal static void Place(TextureRect glove, Vector2 point, float side, bool left, bool up)
    {
        glove.Size = Vector2.One * side;
        glove.FlipH = left;
        glove.FlipV = up;
        glove.PivotOffset = new Vector2(left ? 0.85f : 0.15f, up ? 0.85f : 0.15f) * side;
        glove.Position = point - glove.PivotOffset;
    }

    // Keep the cuff on its side during a stroke and around the moving face centre.
    private static bool Mirror(float point, float extent, float side, bool near, float offset, bool stroke, bool previous)
    {
        if (point < side) return false;
        if (point > extent - side) return true;
        if (stroke) return previous;
        if (!near) return false;
        return Mathf.Abs(offset) < side * 0.13f ? previous : offset < 0;
    }

    public override void _Process(double delta)
    {
        if (!_inside || _router is null || !_router.IsInsideTree()) return;
        bool painting = !GetTree().Paused && _router.Easel.CursorAt(_point);
        _tool.Visible = painting;
        _glove.Visible = !painting;
        if (painting)
        {
            _previous.Hide();
            _tool.QueueRedraw();
            return;
        }
        var intent = _router.CapturedId == 0 ? Intent.None : _router.CurrentIntent;
        var target = _router.CanProcess() || GetTree().Paused ? _router.Preview(_point) : default;
        if (!GetTree().Paused && _router.House.Choosing && _router.House.OverRoom(_point))
            target = new(TargetKind.Panel, _router.House.GetInstanceId());
        if (!GetTree().Paused && _router.Map is { Opened: true } atlas && atlas.Hit(_point) >= 0)
            target = new(TargetKind.Panel, atlas.GetInstanceId());
        if (!GetTree().Paused && _router.Album.Interactive(_point))
            target = new(TargetKind.Panel, _router.Album.GetInstanceId());
        if (_router.Pages?.HoldingInTransit == true)
            ShowGesture(Intent.Drag, new(TargetKind.Object, 0));
        else ShowGesture(intent, target);

        var size = GetViewport().GetVisibleRect().Size;
        float side = Mathf.Clamp(size.Y * 0.078f, 50, 124);
        var face = _camera.UnprojectPosition(_head.GlobalPosition);
        var offset = _point - face;
        bool near = !_router.Album.Opened && target.Kind != TargetKind.Panel && !GetTree().Paused && offset.LengthSquared() < side * side * 2.25f;
        bool stroke = intent == Intent.Drag && _shape is Shape.Stroke or Shape.Tickle;
        bool left = Mirror(_point.X, size.X, side, near, offset.X, stroke, _glove.FlipH);
        bool up = Mirror(_point.Y, size.Y, side, near, offset.Y, stroke, _glove.FlipV);
        Place(_glove, _point, side, left, up);

        _beat += (float)delta;
        _glove.Rotation = stroke ? 0.105f * Mathf.Sin(_beat * (_shape == Shape.Tickle ? 23 : 10)) : 0;
        _blend = Mathf.Min(1, _blend + (float)delta * 12);
        float opacity = near ? FaceOpacity(face, side) : 1;
        _still += (float)delta;
        if (_still>.5f && _example is { Visible:true } && _example.IsVisibleInTree())
        {
            float separation = _point.DistanceTo(_example.Position+_example.PivotOffset)/side;
            opacity *= Mathf.Lerp(.15f,1,Mathf.SmoothStep(1.7f,2.4f,separation));
        }
        _glove.Modulate = new Color(1, 1, 1, _blend * opacity);
        _previous.Visible = _blend < 1;
        if (_previous.Visible)
        {
            Place(_previous, _point, side, left, up);
            _previous.Modulate = new Color(1, 1, 1, (1 - _blend) * opacity);
        }
    }

    private float FaceOpacity(Vector2 face, float side)
    {
        // Keep the expression readable without moving the fingertip.
        float distance = face.DistanceTo(_point) / side;
        return Mathf.Lerp(0.48f, 1, Mathf.SmoothStep(0.85f, 1.5f, distance));
    }
}
