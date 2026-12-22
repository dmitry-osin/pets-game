using Godot;
using Pets.Rules;
using System;
using System.Collections.Generic;

namespace Pets;

// The cutaway has its own lens. The world underneath keeps its camera, pet and
// active location untouched until a room has actually been chosen.
public partial class HouseView : CanvasLayer
{
    private enum Phase { Closed, Reveal, Choose, Approach, Return }
    private Phase _phase;
    private WorldStage _world = null!;
    private SubViewport _stage = null!;
    private Camera3D _lens = null!;
    private TextureRect _picture = null!;
    private TextureButton _back = null!;
    private readonly List<ShaderMaterial> _finish = [];
    private static readonly StringName Edge = "edge";
    private Node3D _facade = null!;
    private readonly Node3D[] _rooms = new Node3D[3];
    private readonly HousePassages _passages = new();
    private readonly float[] _hover = new float[3];
    private readonly Control[] _stars = new Control[18];
    private float _elapsed, _duration, _restSize, _returnOpacity;
    private EntryPath _path;
    private TravelSource _entry;
    private bool _fromMap;
    private Location? _pressed, _hovered;
    private long _trip;
    private ProcessModeEnum _previous;
    private Vector2 _origin;
    private Vector2 _size;
    private Vector3 _wide;
    internal event Action? Revealed;
    public bool Seen { get; internal set; }
    public bool Opened => _phase != Phase.Closed;
    public bool Choosing => _phase == Phase.Choose;
    public string Hovered => _passages.Hovered;

    public override void _Ready()
    {
        _world = GetParent<WorldStage>();
        _stage = GetNode<SubViewport>("Diorama");
        _lens = _stage.GetNode<Camera3D>("Camera");
        _wide = _lens.Position;
        _picture = GetNode<TextureRect>("Picture");
        _picture.Texture = _stage.GetTexture();
        _back = GetNode<TextureButton>("Return");
        _back.Pressed += Cancel;
        _facade = _stage.GetNode<Node3D>("House/Front");
        var reveal = GD.Load<Shader>("res://house/reveal.gdshader");
        foreach (MeshInstance3D part in _facade.FindChildren("*", "MeshInstance3D", true, false))
        {
            for (int surface = 0; surface < part.Mesh.GetSurfaceCount(); surface++)
            {
                var paint = (BaseMaterial3D)part.GetActiveMaterial(surface);
                var finish = new ShaderMaterial { Shader = reveal };
                finish.SetShaderParameter("tint", paint.AlbedoColor);
                part.SetSurfaceOverrideMaterial(surface, finish);
                _finish.Add(finish);
            }
        }
        for (int i = 0; i < _rooms.Length; i++)
            _rooms[i] = _stage.GetNode<Node3D>($"House/Interior/{(Location)i}Set");
        _passages.Bind(_world);
        DressGarden();
        for (int i = 0; i < _stars.Length; i++)
        {
            var star = new Polygon2D { Color = new Color("fff0a1") };
            Vector2[] vertices = new Vector2[8];
            for (int j = 0; j < 8; j++)
                vertices[j] = Vector2.Right.Rotated(j * Mathf.Pi / 4) * (j%2 == 0 ? 1 : 0.32f);
            star.Polygon = vertices;
            var holder = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            holder.AddChild(star);
            _picture.AddChild(holder);
            _stars[i] = holder;
        }
    }

    private void DressGarden()
    {
        foreach (int side in new[] { -1, 1 })
        {
            void Place(string prop, float x, float y, float z, float size)
            {
                var asset = GD.Load<PackedScene>($"res://meadow/props/{prop}.glb").Instantiate<Node3D>();
                _stage.AddChild(asset);
                asset.Position = new(side*x, y, z);
                asset.Scale = Vector3.One * size;
            }
            Place("tree", 17, -1.5f, -10, 4.1f);
            Place("tree", 27, -2, -15, 5);
            for (int i = 0; i < 6; i++)
            {
                Place("bush", 14.5f + 3*i, -0.8f, -5, 3.8f);
                Place("flower", 11.7f + 2.4f*i, -0.46f, 4 + i%2, 2.6f);
            }
        }
    }

    internal Target? Pick(Vector2 at) => Opened ? null : _passages.Pick(at);
    internal bool Owns(ulong id) => _passages.Find(id) != null;
    public Vector2 PassagePoint(string name) => _passages.Position(name);

    internal void Enter(ulong id)
    {
        if (_passages.Find(id) is not { } door || !ReadyForEntry) return;
        switch (door.Name)
        {
            case "House": OpenHome(); break;
            case "Exit": _world.Travel.Shortcut(); break;
            case "Veranda": _world.Pointer.Pages?.Step(1); break;
            case "Steps": _world.Pointer.Pages?.Step(-1); break;
            case "Stairs": _world.Pointer.Pages?.Step(_world.Travel.Current == Location.Bedroom ? 1 : -1); break;
            case "Arch": _world.Pointer.Pages?.Step(_world.Travel.Current == Location.Kitchen ? 1 : -1); break;
        }
    }

    private bool ReadyForEntry => !Opened && !_world.Travel.InTransit && _world.Pointer.CanProcess()
        && _world.Pointer.CanChooseDestination && _world.Pointer.CapturedId == 0;

    public void OpenHome()
    {
        OpenOverview(TravelSource.Manual);
    }

    internal void OpenOverview(TravelSource source)
    {
        if (!ReadyForEntry) return;
        _entry = source;
        Show(HouseEntry.Open(Seen, null));
    }

    // Addressed requests share this entry point with future map and hint callers.
    public void OpenRoom(Location place, TravelSource source)
    {
        if (!ReadyForEntry || !HouseEntry.IsRoom(place) || place == _world.Travel.Current) return;
        _trip = _world.Travel.Confirm(place, source);
        if (_trip != 0) Show(HouseEntry.Open(Seen, place));
    }

    // The map already confirmed and saved this destination. Keep the same ticket.
    internal void ApproachFromMap(Location room, long ticket)
    {
        _trip = ticket;
        Show(HouseEntry.Open(Seen, room));
        _fromMap = true;
        if (!Seen) _duration = 0.94f;
    }

    internal void Prime() => _world.Map.Preview.Furnish(_stage.GetNode<Node3D>("House"));

    internal void Show(EntryPath path)
    {
        _world.Fireflies.Clear();
        _fromMap = false;
        _world.Map.Preview.Refresh(_world.Snapshot());
        _world.Map.Preview.Furnish(_stage.GetNode<Node3D>("House"));
        _world.Light.Project(_stage, cutaway:true);
        _path = path;
        _duration = path.Short ? 0.47f : 1.28f;
        _phase = Phase.Reveal;
        _elapsed = 0;
        _previous = _world.ProcessMode;
        ProcessMode = ProcessModeEnum.Pausable;
        _world.ProcessMode = ProcessModeEnum.Disabled;
        _origin = _world.Travel.Current == Location.Meadow ? PassagePoint("House") : GetViewport().GetVisibleRect().Size/2;
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        Resize();
        _lens.Position = _wide;
        _lens.Size = _restSize;
        for (int i = 0; i < _rooms.Length; i++)
        {
            _hover[i] = 0;
            _rooms[i].Scale = Vector3.One;
        }
        foreach (var finish in _finish) finish.SetShaderParameter(Edge, -2f);
        _facade.Visible = true;
        _back.Visible = false;
        _picture.Modulate = new Color(1,1,1,0);
        _pressed = _hovered = null;
        _passages.Clear();
        base.Show();
    }

    // Placement borrows the cutaway without marking a visit or starting a journey.
    internal SubViewport PreparePlacement()
    {
        Resize();
        _lens.Position = _wide;
        _lens.Size = _restSize;
        _facade.Hide();
        foreach (var room in _rooms) room.Scale = Vector3.One;
        _world.Map.Preview.Refresh(_world.Snapshot());
        _world.Map.Preview.Furnish(_stage.GetNode<Node3D>("House"));
        _world.Light.Project(_stage,cutaway:true);
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        return _stage;
    }

    private void Resize()
    {
        _size = GetViewport().GetVisibleRect().Size;
        _picture.Size = _size;
        _stage.Size = SceneResidency.OverviewSize(_size,_world.Detail);
        _restSize = Mathf.Max(23.5f, 31 * _size.Y / _size.X);
        if (Choosing) _lens.Size = _restSize;
        _back.Size = Vector2.One * Mathf.Clamp(_size.Y * 0.119f, 62, 154);
        _back.Position = new(0.025f * _size.X, _size.Y * 0.96f - _back.Size.Y);
    }

    public Vector2 RoomPoint(Location room) => Project(_rooms[(int)room].Position + new Vector3(0,2.65f,-2));
    private Vector2 Project(Vector3 pos) => _lens.UnprojectPosition(pos) * _size / (Vector2)_stage.Size;
    public bool OverRoom(Vector2 point) => Choosing && Hit(point) != null;

    private Location? Hit(Vector2 point)
    {
        for (int i = 0; i < _rooms.Length; i++)
        {
            var d = (point - RoomPoint((Location)i)).Abs() * _restSize / _size.Y;
            if (d.X < 5.29f && d.Y < 3.35f) return (Location)i;
        }
        return null;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPaused || what == NotificationWMWindowFocusOut) _pressed = null;
    }

    public override void _Input(InputEvent input)
    {
        if (!Opened)
        {
            if (input is InputEventMouseMotion motion) _passages.Hover(motion.Position);
            return;
        }
        if (input.IsActionPressed("cancel") || input.IsActionPressed("back"))
        {
            Cancel();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!Choosing || input is not InputEventMouse mouse) return;
        _hovered = Hit(mouse.Position);
        if (input.IsActionPressed("primary")) _pressed = _hovered;
        if (input.IsCanceled()) _pressed = null;
        if (input.IsActionReleased("primary"))
        {
            if (_pressed is { } room && room == _hovered)
            {
                GetViewport().SetInputAsHandled();
                Choose(room);
            }
            _pressed = null;
        }
    }

    private void Choose(Location room)
    {
        if (room != _world.Travel.Current)
        {
            _world.ProcessMode = _previous;
            _trip = _world.Travel.Confirm(room, _entry);
            _world.ProcessMode = ProcessModeEnum.Disabled;
            if (_trip == 0) return;
        }
        Approach(room);
    }

    private void Approach(Location room)
    {
        _path = _path with { Address = room };
        _phase = Phase.Approach;
        _elapsed = 0;
        _back.Hide();
    }

    private void Cancel()
    {
        if (!Choosing && !(_phase == Phase.Reveal && _path.ChooseRoom)) return;
        _returnOpacity = _picture.Modulate.A;
        _phase = Phase.Return;
        _back.Hide();
        _elapsed = 0;
    }

    private void Finish()
    {
        Hide();
        _phase = Phase.Closed;
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _world.ProcessMode = _previous;
        ProcessMode = ProcessModeEnum.Inherit;
    }

    private void EnterBehindCutaway()
    {
        if (_trip == 0) return;
        _world.ProcessMode = _previous;
        _world.Travel.Arrive(_trip);
        _trip = 0;
        _world.ProcessMode = ProcessModeEnum.Disabled;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!Opened)
        {
            _passages.Update(dt);
            return;
        }
        if (_size != GetViewport().GetVisibleRect().Size) Resize();
        _elapsed += dt;
        switch (_phase)
        {
            case Phase.Reveal:
                Reveal(Mathf.Min(1, _elapsed / _duration));
                break;
            case Phase.Choose:
                for (int i = 0; i < _rooms.Length; i++)
                {
                    _hover[i] = Mathf.MoveToward(_hover[i], _hovered == (Location)i ? 1 : 0, dt*6);
                    _rooms[i].Scale = Vector3.One * (1 + _hover[i]*0.042f);
                }
                Sparkles(0.36f, _elapsed);
                break;
            case Phase.Approach:
                float t = Mathf.SmoothStep(0, 0.68f, _elapsed);
                _lens.Size = Mathf.Lerp(_restSize, 8.6f, t);
                _lens.Position = _wide + (_rooms[(int)_path.Address!.Value].Position + new Vector3(0,-6,0)) * t;
                if (t >= 0.54f) EnterBehindCutaway();
                Fade(1 - Mathf.SmoothStep(0.61f, 1, t));
                if (t >= 1) Finish();
                break;
            case Phase.Return:
                Fade(_returnOpacity * (1 - Mathf.SmoothStep(0, 0.31f, _elapsed)));
                if (_elapsed >= 0.31f) Finish();
                break;
        }
    }

    private void Reveal(float t)
    {
        float fly = _fromMap ? 1 : Mathf.SmoothStep(0, 0.43f, t);
        _lens.Size = _restSize * Mathf.Lerp(1.48f,1,fly);
        var offset = (_origin - _size/2) * _lens.Size / _size.Y;
        _lens.Position = _wide + new Vector3(-offset.X, offset.Y, 0) * (1-fly);
        Fade(fly);
        float rise = Mathf.SmoothStep(0.33f, 0.96f, t);
        foreach (var finish in _finish) finish.SetShaderParameter(Edge, Mathf.Lerp(-2,21,rise));
        _facade.Visible = rise < 0.999f;
        Sparkles(Mathf.Sin(rise*Mathf.Pi), _elapsed, rise);
        if (t < 1) return;
        RecordReveal();
        if (_path.Address is { } room) Approach(room);
        else
        {
            _phase = Phase.Choose;
            _back.Show();
        }
    }

    private void RecordReveal()
    {
        if (Seen) return;
        Seen = true;
        Revealed?.Invoke();
    }

    private void Fade(float opacity) => _picture.Modulate = new Color(1,1,1,opacity);

    private void Sparkles(float power, float seconds, float? rise = null)
    {
        for (int i = 0; i < _stars.Length; i++)
        {
            float phase = seconds*2 + i*2.39f;
            float radius = 0.36f + 0.035f*Mathf.Sin(phase);
            _stars[i].Position = rise is { } t
                ? Project(new((i-8.5f)*1.31f, Mathf.Lerp(-2,21,t) + Mathf.Sin(phase*3), 4))
                : _size/2 + new Vector2(Mathf.Cos(i*2.39f)*1.6f, Mathf.Sin(i*2.39f)) * radius * _size.Y;
            _stars[i].Scale = Vector2.One * Mathf.Max(0.001f, power*(10+8*Mathf.Sin(phase))*_size.Y/800);
        }
    }
}
