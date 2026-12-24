using System;
using System.IO;
using Godot;
using Pets.Rules;
using Pets.Storage;

namespace Pets;

public partial class Main : Node3D
{
    [Export] public SoundPanel Sound { get; set; } = null!;
    [Export] public HandView Hand { get; set; } = null!;
    private readonly SettingsStore _settings = new();
    private WorldSession _session = null!;
    private SaveCoordinator _saves = null!;
    private StartScreen _start = null!;
    private PauseController _pause = null!;

    private OpenResult _opened = new(LoadStatus.Empty);
    private string? _root;
    private NestView? _nest;

    public override void _EnterTree()
    {
        // Choose the rail from the validated world, never from a command-line flag alone.
        var live = DisplayServer.GetName() == "headless" ? null : ProjectSettings.GlobalizePath("user://");
        _root = GetTree().CurrentScene == this
            ? StorageRoot.Resolve(live, OS.GetCmdlineArgs(), OS.GetCmdlineUserArgs()) : null;
        if (_root != null) _opened = WorldStore.Open(Path.Combine(_root, "world"));
        if (_opened.Store != null)
        {
            _settings.Load(_root!, _opened.State);
            _opened = WorldSession.SeedEgg(_opened, _settings.Data.Audio);
        }
        if (_opened.State?.Version == WorldSnapshot.GenerationVersion)
            GetNode<WorldLayout>("World/Layout").IncludeGrove();
    }

    public override void _Ready()
    {
        _saves = GetNode<SaveCoordinator>("Saves");
        _start = GetNode<StartScreen>("Start");
        _pause = GetNode<PauseController>("Pause");
        var opened = _opened;
        _opened = new(LoadStatus.Empty);
        var root = _root;

        var display = new Windows.DisplayController(GetWindow(), _settings);
        _settings.BindEvents(opened.State?.Life);
        Sound.Bind(_settings, display);
        _session = new WorldSession(Hand, display) { Art = opened.Store?.Art, Stories = opened.Store?.Stories };
        var mode = _session.Launch.Select(opened.Status, opened.State?.Mode == MeadowMode.Greeting);
        var world = GetNode<WorldStage>("World");
        _session.Attach(world.Active);
        if (mode == EntryMode.Error)
        {
            _saves.Bind(_session, opened);
            return;
        }
        _session.Initialize(opened.State, _settings.Data);
        if (mode == EntryMode.New) world.PrepareOverviews(_session.State);
        _settings.AudioChanged += _session.ChangeAudio;
        _settings.AudioChanged += ApplyEventAudio;
        if (root != null) _saves.Bind(_session, opened);
        if (_saves.LoadFailed) return;
        if (GetTree().CurrentScene != this)
        {
            // Embedded scenes start directly in play, without a launcher or storage.
            _session.Launch.FinishGreeting();
            return;
        }

        _start.Chosen += Choose;
        _saves.StartReady += ReturnToStart;
        if (mode == EntryMode.Start) ShowTitle(world);
        else if (opened.State?.Life?.Egg != null)
        {
            _session.Launch.FinishGreeting();
            _pause.SetPresentation(EntryMode.Play);
            BeginGeneration(_session.Resume(), creating: true);
        }
        else
        {
            Begin(world);
            _saves.Request(SaveReason.Result);
        }
        CloseForeground.PrepareFirstFrame(world.Active);
        var pet = _session.State.Pet;
        GD.Print($"PETS_READY day={pet.Day} stage={pet.Stage} mood={pet.Mood}");
    }

    public override void _Process(double delta) => _session.Advance(_pause.UnpausedSeconds(delta));

    private void ShowTitle(WorldStage world)
    {
        _pause.SetPresentation(EntryMode.Start);
        _start.Present(world, _session.State, _session.Draft);
        world.PrepareOverviews(_session.State);
    }

    private void Choose(bool replay)
    {
        if (_saves.Blocked || GetTree().Paused) return;
        if (_session.AudioPending) _saves.Request(SaveReason.Boundary);
        if (_saves.Writing)
        {
            _start.WaitForSave(_saves, replay);
            return;
        }
        if (replay) _session.Launch.Replay();
        else _session.Launch.Continue();
        _start.Leave();
        _pause.SetPresentation(_session.Launch.Mode);
        var next = replay ? _session.Replace() : _session.Resume();
        if (replay || _session.Launch.Mode == EntryMode.Intro) Begin(next);
        else if (_session.State.Life != null) BeginGeneration(next, creating: false);
        else _start.Approach(next);
    }

    private void BeginGeneration(WorldStage world, bool creating)
    {
        BindNest(world,creating);
        if (_session.State.Life?.Phase is LifePhase.Living or LifePhase.Waking) _start.Approach(world);
    }

    private void BindNest(WorldStage world, bool creating)
    {
        _nest = GD.Load<PackedScene>("res://nest/Nest.tscn").Instantiate<NestView>();
        AddChild(_nest);
        _nest.Bind(world,_session,_saves,creating);
    }

    private void Begin(WorldStage world)
    {
        var greeting = world.GetNode<GreetingDirector>("Greeting");
        greeting.Finished += Done;
        greeting.Begin();

        void Done()
        {
            greeting.Finished -= Done;
            if (_session.Launch.FinishGreeting() == EntryMode.Start)
            {
                // A second event in the skip frame cannot enter the isolated replay.
                world.Pointer.ProcessMode = ProcessModeEnum.Disabled;
                Callable.From(ReturnToStart).CallDeferred();
            }
            else
            {
                if (_session.State.Life != null) BindNest(world,creating: false);
                greeting.InviteHome();
                _saves.Request(SaveReason.Result);
            }
        }
    }

    private void ApplyEventAudio(SettingsData settings)=>_nest?.ApplyEventAudio(settings);

    internal void RefreshGeneration(NestView source)
    {
        if (source != _nest || !IsInsideTree() || _session.Launch.Mode != EntryMode.Play) return;
        source.Close();
        RemoveChild(source);
        source.QueueFree();
        BindNest(_session.Replace(generation:true),creating:false);
        if(_session.State.Life?.Phase==LifePhase.Naming) _nest!.NewbornNames();
    }

    private void ReturnToStart()
    {
        if (!IsInsideTree()) return;
        if (_nest != null)
        {
            _nest.Close();
            _nest.QueueFree();
            _nest = null;
        }
        _session.Launch.ReturnToStart();
        ShowTitle(_session.Replace());
    }

    public override void _ExitTree()
    {
        if (_session == null) return;
        _settings.AudioChanged -= _session.ChangeAudio;
        _settings.AudioChanged -= ApplyEventAudio;
        _start.Chosen -= Choose;
        _saves.StartReady -= ReturnToStart;
        _session.Finish();
    }
}
