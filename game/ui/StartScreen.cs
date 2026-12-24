using System;
using System.Collections.Generic;
using Godot;

namespace Pets;

public partial class StartScreen : CanvasLayer
{
    internal event Action<bool>? Chosen;
    private TextureRect _logo = null!;
    private TextureButton _gear = null!, _exit = null!, _play = null!, _replay = null!;
    private TextureProgressBar _ring = null!;
    private PauseController _pause = null!;
    private PauseMenu _menu = null!;
    private MeadowCamera? _camera;
    private SaveCoordinator? _waiting;
    private bool _repeat;
    private float _elapsed;
    private static readonly Vector3 TitleOffset = new(-1.6f, 0, -0.5f);

    public override void _Ready()
    {
        _logo = GetNode<TextureRect>("Logo");
        _gear = GetNode<TextureButton>("Gear");
        _ring = GetNode<TextureProgressBar>("Gear/Ring");
        _exit = GetNode<TextureButton>("Exit");
        _play = GetNode<TextureButton>("Continue");
        _replay = GetNode<TextureButton>("Replay");
        _pause = GetNode<PauseController>("../Pause");
        _menu = _pause.GetNode<PauseMenu>("Panel");
        _gear.ButtonDown += _menu.StartHold;
        _gear.ButtonUp += Release;
        _gear.MouseExited += Cancel;
        _exit.Pressed += GetNode<SaveCoordinator>("../Saves").ConfirmExit;
        _play.Pressed += () => Select(false);
        _replay.Pressed += () => Select(true);
        GetViewport().SizeChanged += Fit;
        Fit();
        SetProcess(false);
    }

    private void Select(bool replay)
    {
        if (_waiting == null && Visible) Chosen?.Invoke(replay);
    }

    internal void WaitForSave(SaveCoordinator saves, bool replay)
    {
        _waiting = saves;
        _repeat = replay;
    }

    private void Cancel()
    {
        _menu.CancelHold();
        _ring.Value = 0;
    }

    public override void _Notification(int what)
    {
        if (what != NotificationPaused || _menu == null || !Visible) return;
        Cancel();
        foreach (var button in new[] { _gear, _play, _exit, _replay })
        {
            button.Disabled = true;
            button.Disabled = false;
        }
    }

    private void Release()
    {
        if (_menu.CheckAccess()) _pause.Pause();
        Cancel();
    }

    private void Fit()
    {
        var size = GetViewport().GetVisibleRect().Size;
        float unit = Mathf.Min(size.X / 1600, size.Y / 1000);
        _logo.Size = new Vector2(740, 370) * unit;
        _logo.Position = new Vector2(size.X * 0.045f, 42 * unit);
        Place(_gear, new(size.X - 95 * unit, 95 * unit), new Vector2(136, 136) * unit);
        Place(_exit, new(size.X - 95 * unit, size.Y - 95 * unit), new Vector2(136, 136) * unit);
        Place(_replay, new(130 * unit, size.Y - 128 * unit), new Vector2(194, 194) * unit);
        Place(_play, new(size.X * 0.5f, size.Y - 145 * unit), new Vector2(300, 250) * unit);
    }

    private static void Place(Control control, Vector2 center, Vector2 size)
    {
        control.Size = size;
        control.PivotOffset = size / 2;
        control.Position = center - size / 2;
    }

    private readonly List<(Node Node, ProcessModeEnum Mode)> _suspended = [];
    private readonly List<(Node3D Node, Transform3D Pose, bool Visible)> _dressing = [];
    private WorldStage? _title;

    private Node3D Stage(Node root, string path)
    {
        var node = root.GetNode<Node3D>(path);
        _dressing.Add((node,node.Transform,node.Visible));
        return node;
    }

    internal void Present(WorldStage world, Pets.Rules.WorldSnapshot state, Pets.Rules.DraftSnapshot? draft)
    {
        _title = world;
        _replay.Visible = state.Life?.Native != true;
        if (state.Life is { } life)
        {
            ((LeafPalette)world.Pet).SetVariant(life.Color);
            ((LeafPalette)world.Pet).SetAge(state.Pet.Day);
            if (life.Egg != null) world.Pet.Hide();
        }
        // A fresh diorama runs ambient animation only, never the saved activities.
        foreach (string path in new[] { "Camera", "PointerRouter", "Loupe", "Wish",
            "Target/Activity", "Target/BallPlay", "Target/Touch", "Target/Travel" })
        {
            var node = world.GetNode(path);
            _suspended.Add((node,node.ProcessMode));
            node.ProcessMode = ProcessModeEnum.Disabled;
        }
        world.Map.Preview.Refresh(state);
        world.Map.Preview.Walls(state.Pictures);
        bool showRooms = state.Pictures is { Bedroom:not null } or { Kitchen:not null } or { Studio:not null };
        if (showRooms)
        {
            if (draft != null) world.Easel.GetNode<CanvasView>("Canvas").Restore(draft);
            var cottage = Stage(world,"Meadow/House/Cottage");
            // Keep the lower frames above the shrubs in this title-only diorama.
            cottage.Scale = Vector3.One*.207f;
            cottage.Position = Vector3.Right*.55f;
            var meadowSet = world.GetNode<Node3D>("Meadow");
            Stage(meadowSet,"Foliage/Shrubs/EastGate").Position += Vector3.Right*1.72f;
            foreach (var name in new[] { "EastTuft8", "EastTuft9", "EastTuft10", "EastTuft14",
                "EastTuft15", "EastTuft16", "Daisy" })
                Stage(meadowSet,"Background/"+name).Position += Vector3.Right*2.35f;
            Stage(cottage,"Front").Hide();
            Stage(cottage,"Interior").Show();
            world.Map.Preview.Furnish(cottage);
        }
        world.Soundscape.TitlePhase = Pets.Rules.WorldClock.PhaseAt(state.ActiveSeconds);
        world.Light.Apply(state.ActiveSeconds, Pets.Rules.WorldMode.Start);
        if (world.Active is Meadow meadow) meadow.SetTitle(true);
        world.GetNode<CanvasLayer>("Loupe").Hide();
        world.GetNode<CanvasLayer>("Wish").Hide();
        var pet = world.Pet;
        // Keep the antennae clear of the kitchen picture and the studio canvas.
        pet.Position = new Vector3(showRooms ? -1.42f : -.2f, 0, 2);
        pet.GetNode<LeafFace>("Face").React("Smile");
        _camera = world.Camera;
        _camera.FrameGreeting(TitleOffset, 0.24f, 1);
        _elapsed = 0;
        Show();
        SetProcess(true);
    }

    internal void Leave()
    {
        Cancel();
        SetProcess(false);
        _camera?.FrameGreeting(Vector3.Zero, 0);
        _camera = null;
        foreach (var (node,mode) in _suspended) node.ProcessMode = mode;
        _suspended.Clear();
        foreach (var (node,pose,visible) in _dressing)
        {
            node.Transform = pose;
            node.Visible = visible;
        }
        _dressing.Clear();
        if (_title is { } world)
        {
            world.Soundscape.TitlePhase = null;
            world.Light.UpdateWindows();
            if (world.Active is Meadow meadow) meadow.SetTitle(false);
            world.GetNode<CanvasLayer>("Loupe").Show();
            world.GetNode<CanvasLayer>("Wish").Show();
            _title = null;
        }
        Hide();
    }

    internal void Approach(WorldStage world)
    {
        _camera = world.Camera;
        if (_camera.View.Close || world.Easel.Opened || world.Album.Opened)
        {
            SetProcess(false);
            return;
        }
        _elapsed = 0;
        _camera.FrameGreeting(TitleOffset, 0.24f, 1);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (!Visible)
        {
            float t = Mathf.SmoothStep(0, 0.7f, _elapsed);
            if (_camera!.View.Close || _camera.Stroking || _elapsed >= 0.7f)
            {
                if (!_camera.View.Close) _camera.FrameGreeting(Vector3.Zero, 0);
                SetProcess(false);
            }
            else _camera.FrameGreeting(TitleOffset * (1 - t), 0.24f * (1 - t), 1 - t);
            return;
        }
        if (_waiting is { Writing: false, Blocked: false })
        {
            _waiting = null;
            Select(_repeat);
            return;
        }
        if (_menu.CheckAccess()) _pause.Pause();
        _ring.Value = _menu.Progress;
        float scale = _play.ButtonPressed ? 0.96f : _play.IsHovered() ? 1.07f : 1 + 0.022f * Mathf.Sin(_elapsed * 3);
        _play.Scale = Vector2.One * scale;
        _camera!.FrameGreeting(TitleOffset, 0.24f, 1);
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Fit;
        _gear.ButtonDown -= _menu.StartHold;
    }
}
