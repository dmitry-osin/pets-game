using Godot;
using Pets.Rules;

namespace Pets;

public partial class Easel : Node3D
{
    private WorldStage _world = null!;
    private MeadowCamera Camera => _world.Camera;
    private CanvasView _canvas = null!;
    private PaintPalette _palette = null!;
    private CanvasLayer _tools = null!;
    private FinishDrawing _finish = null!;
    internal event System.Action<FinishChoice>? PublishRequested;
    [Signal] public delegate void PlacementRequestedEventHandler(string artworkId);
    private LeafGaze _gaze = null!;
    private LeafFace _face = null!;
    private LeafTravel _travel = null!;
    private Stroke? _stroke;
    private Transform3D _wide, _origin;
    private TrailSnapshot? _pose;
    private float _zoom, _joy, _voiceDelay;
    private bool _leaving;
    private Vector2 _extent;
    private Vector2? _lastMark;
    private Vector3 _seat;
    public bool Opened { get; private set; }
    public bool Drawing => _stroke != null;
    public bool Delighted => _joy > 0;
    public int Actions { get; private set; }
    internal event System.Action<SaveReason>? Changed;
    private System.Guid _unavailable;
    internal DraftReference? Link
    {
        get
        {
            var id = _canvas.Version == System.Guid.Empty ? _unavailable : _canvas.Version;
            return id == System.Guid.Empty ? null : new(id, Opened && !_leaving);
        }
    }

    internal DraftSnapshot? CaptureDraft() =>
        _canvas.Version == System.Guid.Empty ? null : _canvas.History.Capture();

    internal void Restore(DraftReference link, DraftSnapshot? draft)
    {
        if (draft != null)
        {
            _canvas.Restore(draft);
            Actions = draft.Cursor + (draft.Basis.Length == 0 ? 0 : 1);
            _palette.Restore(draft);
            UpdateArrows();
        }
        else _unavailable = link.Id;
    }

    private void UpdateArrows() => _palette.Arrows(_canvas.History.Cursor > 0, _canvas.History.CanRedo);

    private void Navigate(bool redo)
    {
        if (Drawing || !(redo ? _canvas.History.Redo() : _canvas.History.Undo())) return;
        Actions += redo ? 1 : -1;
        _canvas.Refresh();
        UpdateArrows();
        var runs = _canvas.History.LastChange!.Runs;
        var index = runs[runs.Length/2].Start;
        var uv = new Vector2(index % CanvasView.Width, index / CanvasView.Width) /
            new Vector2(CanvasView.Width,CanvasView.Height);
        var rect = PaperRect();
        _palette.Spark(rect.Position + rect.Size * uv);
        Changed?.Invoke(SaveReason.Result);
    }

    internal void ClearConfirmed()
    {
        Finish();
        _canvas.History.ClearConfirmed();
        Actions = 0;
        _canvas.Refresh();
        UpdateArrows();
        Changed?.Invoke(SaveReason.Result);
    }
    internal PaintTool Tool => _palette.Tool;
    internal Vector3 Floor => _origin.Origin;
    internal TrailSnapshot? FloorPose => _pose;
    internal Target Target => new(TargetKind.Decoration, GetInstanceId());
    private bool ReadyToPaint => Opened && !_leaving && _zoom == 1;

    public override void _Ready()
    {
        _tools = GetNode<CanvasLayer>("Tools");
        _palette = GetNode<PaintPalette>("Tools/Palette");
        _finish = GetNode<FinishDrawing>("Tools/FinishDrawing");
        _finish.Chosen += Choose;
        _finish.ClearAccepted += ClearConfirmed;
        _palette.GetNode<TextureButton>("Back").Pressed += Close;
        _canvas = GetNode<CanvasView>("Canvas");
        _seat = GetNode<Node3D>("Stand/CloverStool").Position + Vector3.Up * 1.004f;
        SetProcess(false);
    }

    internal void Bind(WorldStage world)
    {
        _world = world;
        _travel = world.Pet.GetNode<LeafTravel>("Travel");
        _gaze = world.Pet.GetNode<LeafGaze>("Gaze");
        _face = world.Pet.GetNode<LeafFace>("Face");
    }

    internal bool Hit(Vector2 point)
    {
        if (_world.Travel.Current != Location.Studio || _world.Travel.InTransit) return false;
        var local = ToLocal(Camera.ProjectRayOrigin(point));
        var ray = GlobalBasis.Inverse() * Camera.ProjectRayNormal(point);
        if (ray.Z >= 0) return false;
        var hit = local + ray * ((_canvas.Position.Z - local.Z) / ray.Z);
        return Mathf.Abs(hit.X) <= 2.025f && hit.Y is >= .41f and <= 3.24f;
    }

    internal void Open()
    {
        if (Opened || !_world.Pointer.PageFree) return;
        _world.Soundscape.Interface("studio/wood");
        _world.Pet.GetNode<TouchZones>("Touch").ReadyToWalk();
        _origin = _world.Pet.Transform;
        _pose = _travel.Capture();
        _travel.Lift();
        _wide = Camera.Transform;
        Camera.SetInteraction(true);
        _gaze.Observe(null);
        _extent = GetViewport().GetVisibleRect().Size;
        _leaving = false;
        _gaze.ArtAim = new Vector2(-.65f, .22f);
        Opened = true;
        if (_unavailable == System.Guid.Empty && _canvas.Version == System.Guid.Empty)
            _canvas.History.Capture();
        Changed?.Invoke(SaveReason.Burst);
        SetProcess(true);
    }

    private void Choose(FinishChoice choice)
    {
        if (choice == FinishChoice.Continue) return;
        if (choice == FinishChoice.Leave)
        {
            Close();
            return;
        }
        PublishRequested?.Invoke(choice);
    }

    internal void Published(PublishResult result)
    {
        _finish.Dismiss();
        _canvas.NewSheet();
        _unavailable = System.Guid.Empty;
        _palette.ResetTools();
        Actions = 0;
        UpdateArrows();
        _face.React("Smile");
        _face.Voice.PlayCue("purr");
        Close();
        if (result.Place)
        {
            ReturnToFloor();
            EmitSignal(SignalName.PlacementRequested, result.Original!.Value.ToString());
        }
    }

    private void Close()
    {
        if (!Opened || _leaving) return;
        Finish();
        _leaving = true;
        Changed?.Invoke(SaveReason.Result);
        _tools.Hide();
        _lastMark = null;
        _gaze.ArtAim = null;
    }

    private void ReturnToFloor()
    {
        _zoom = 0;
        _world.Pet.Transform = _origin;
        _travel.ReturnFromSeat(_pose);
        Camera.Transform = _wide;
        Camera.SetInteraction(false);
        Opened = false;
        SetProcess(false);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _voiceDelay = Mathf.Max(0, _voiceDelay - dt);
        _joy = Mathf.Max(0, _joy - dt);
        var extent = GetViewport().GetVisibleRect().Size;
        if (extent != _extent)
        {
            Finish();
            _extent = extent;
        }
        if (extent.X < 1 || extent.Y < 1) return;
        _zoom = Mathf.MoveToward(_zoom, _leaving ? 0 : 1, dt / .74f);
        if (_leaving && _zoom == 0)
        {
            ReturnToFloor();
            return;
        }
        FrameScene(Mathf.SmoothStep(0, 1, _zoom));
        if (!ReadyToPaint) return;
        if (!_tools.Visible) _tools.Show();
        if (_lastMark is { } mark) Follow(mark);
    }

    private void FrameScene(float blend)
    {
        float aspect = _extent.Aspect();
        float width = Mathf.Max(3.6f / .712f, 2 * aspect / .755f);
        float height = width / aspect;
        float depth = height / (2 * Mathf.Tan(Mathf.DegToRad(Camera.Fov) / 2));
        var center = _canvas.GlobalPosition + new Vector3(.501f, -.071f * height, depth);
        Camera.Transform = _wide.InterpolateWith(new Transform3D(Basis.Identity, center), blend);
        var seat = ToGlobal(_seat);
        var pose = _origin.InterpolateWith(new Transform3D(Basis.Identity.Scaled(Vector3.One * .49f), seat), blend);
        pose.Origin += Vector3.Up * (Mathf.Sin(Mathf.Pi * blend) * .44f + .065f * Mathf.Sin(Mathf.Pi * _joy / .7f));
        _world.Pet.Transform = pose;
        if (!_leaving && blend < 1) _travel.Relax(Mathf.SmoothStep(0, .7f, blend));
    }

    public Rect2 PaperRect()
    {
        var paper = _canvas.GlobalPosition;
        var corner = new Vector3(-1.8f, 1, 0);
        var top = Camera.UnprojectPosition(paper + corner);
        return new Rect2(top, Camera.UnprojectPosition(paper - corner) - top);
    }

    internal bool CursorAt(Vector2 point) => ReadyToPaint && !_finish.Visible && PaperRect().HasPoint(point);

    private void Follow(Vector2 uv)
    {
        var mark = _canvas.ToGlobal(new((uv.X - .5f) * 3.6f, (.5f - uv.Y) * 2, 0));
        _gaze.ArtAim = _gaze.Track(mark);
    }

    internal bool Handle(InputEvent input)
    {
        if (_finish.Visible) return _finish.Handle(input);
        if (input.IsActionPressed("cancel") || input.IsActionPressed("back"))
        {
            if (Drawing) Finish();
            else Close();
            return true;
        }
        if (input.IsCanceled())
        {
            Finish();
            return true;
        }
        if (!ReadyToPaint) return false;
        if (input.IsActionPressed("undo_stroke") || input.IsActionPressed("redo_stroke"))
        {
            Navigate(input.IsActionPressed("redo_stroke"));
            return true;
        }
        if (input is not InputEventMouse mouse) return false;
        var point = mouse.Position;
        var rect = PaperRect();
        var uv = (point - rect.Position) / rect.Size;
        if (Drawing)
        {
            // Hover updates can arrive between real drag samples, including on window changes.
            if (mouse is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Left) != 0 ||
                input.IsActionReleased("primary")) Add(uv);
            if (input.IsActionReleased("primary") || !GetViewport().GetVisibleRect().HasPoint(point)) Finish();
            return true;
        }
        if (input.IsActionPressed("primary"))
        {
            if (mouse is InputEventMouseButton press && _finish.RepeatedClick(press)) return true;
            int index = _palette.Hit(point);
            if (index >= 0)
            {
                if (index is 17 or 18)
                    _finish.Present(_canvas.Preview(),index == 18);
                else if (index >= 15) Navigate(index == 16);
                else
                {
                    _palette.Choose(index);
                    _world.Soundscape.Interface("studio/jar");
                    _canvas.History.Choose(Tool);
                    Changed?.Invoke(SaveReason.Burst);
                }
                return true;
            }
            if (!rect.HasPoint(point)) return false;
            _stroke = new Stroke(Tool);
            Add(uv);
            return true;
        }
        if (mouse is InputEventMouseMotion && rect.HasPoint(point))
        {
            _lastMark = null;
            Follow(uv);
            return true;
        }
        return false;
    }

    private void Add(Vector2 uv)
    {
        var stroke = _stroke!;
        int first = stroke.Count;
        stroke.Add(uv.X, uv.Y);
        for (int i = first; i < stroke.Count; i++)
        {
            _canvas.Mark(Tool, stroke[Mathf.Max(0, i - 1)], stroke[i]);
            _lastMark = CanvasView.UV(stroke[i]);
        }
        if (stroke.Count != first)
        {
            _world.Soundscape.Interface(Tool.Ink==Ink.Sponge ? "studio/sponge" : "studio/brush");
            Changed?.Invoke(SaveReason.Burst);
        }
    }

    private void Finish()
    {
        if (_stroke == null) return;
        var result = _stroke.End();
        _stroke = null;
        if (result.Points.Length == 0) return;
        _canvas.History.Push(result);
        Actions++;
        if (Tool.Ink != Ink.Sponge && _world.Pet.IsVisibleInTree())
            _world.ReportResult?.Invoke(null,null,FavoriteActivity.Drawing);
        UpdateArrows();
        Changed?.Invoke(SaveReason.Burst);
        _joy = .7f;
        _face.React("Smile");
        if (_voiceDelay > 0) return;
        _voiceDelay = 4;
        _face.Voice.PlayCue("purr");
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPaused || what == NotificationWMWindowFocusOut || what == NotificationWMMouseExit)
        {
            _finish?.Interrupt();
            Finish();
        }
    }
}
