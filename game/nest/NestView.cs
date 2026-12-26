using Godot;
using Pets.Rules;
using Pets.Storage;
using ButtonId = Pets.NameFlowers.Action;

namespace Pets;

public partial class NestView : CanvasLayer
{
    [Signal] public delegate void CueEventHandler(string key);
    private WorldStage _world = null!;
    private WorldSession _session = null!;
    private SaveCoordinator _saves = null!;
    private WorldHud _hud = null!;
    private Control _clock = null!;
    private NameFlowers _ui = null!;
    private Camera3D _lens = null!;
    private AnimationPlayer _player = null!;
    private Transform3D _rest;
    private EggShell? _shell;
    private EggGiftDirector? _gift;
    private GardenMemory? _memory;
    private StoryBook _books=null!;
    private bool _refresh;
    private IntroDirector? _intro;
    private WonderTree _tree = null!, _mapTree = null!;
    private int _day = -1;
    private ChangeReadiness _readiness;
    private bool _magic;
    private ChangeDirector _change = null!;
    private Control _mapButton = null!;
    private readonly EggGesture _gesture = new();
    private ButtonId _pressed;
    private Vector2 _origin;
    private float _elapsed, _idle, _wobble, _controls;
    private bool _frozen, _morningOffered;
    private LifeState Life => _session.State.Life!;

    public int Phase => (int)Life.Phase;
    public int Steps => Life.Egg?.Steps ?? 0;
    public Vector2 EggPoint => _ui.Egg;
    public Vector2 Point(int action) => _ui.Center((ButtonId)action);
    public float IntroTime => _intro?.Time ?? 0;
    public int Candidate => (int)_ui.Candidate;
    public bool Morning => _ui.Morning;
    public string CurrentCue => _narrator.Current;
    public bool Music { get; private set; }
    public string MusicCue=>Music ? _musicKey : "";

    internal void Bind(WorldStage world, WorldSession session, SaveCoordinator saves, bool creating)
    {
        _world = world;
        _session = session;
        _saves = saves;
        BindAudio();
        _hud = GetNode<WorldHud>("../WorldHud");
        _clock = GetNode<Control>("../Pause/Clock");
        _ui = GetNode<NameFlowers>("Flowers");
        _ui.Size = GetViewport().GetVisibleRect().Size;
        _ui.Life = Life;
        ((LeafPalette)world.Pet).SetVariant(Life.Color);
        world.Map.GetNode<LeafPalette>("Diorama/Leaf").SetVariant(Life.Color);
        world.FavoriteFood = Life.Preferences.Food;
        world.Celebrate = Celebrate;
        _tree = world.GetNode<WonderTree>("Layout/Grove/Scenery/WonderTree");
        _mapTree = world.Map.GetNode<WonderTree>("Diorama/Grove/WonderTree");
        _mapButton = _hud.GetNode<Control>("Map");
        _readiness = Life.Readiness;
        SyncGrowth();
        _change = GD.Load<PackedScene>("res://change/Change.tscn").Instantiate<ChangeDirector>();
        AddChild(_change);
        _change.Bind(world,session,_tree,_saves,OnCue);
        _change.Garden.Learned=Learn;
        var library=new CanvasLayer { Name="Library",Layer=world.Album.Layer+1 };
        GetNode<CanvasLayer>("../Pause").Layer=library.Layer+1;
        AddChild(library);
        _books=new StoryBook { Name="Books",MouseFilter=Control.MouseFilterEnum.Ignore };
        library.AddChild(_books);
        _books.Bind(world,session,_saves,_change,_clock,OnCue);
        if (_change.Active) { BeginChange(); return; }
        if (Life.Story.Generation>1)
        {
            _memory = new GardenMemory { Name="Memories", MouseFilter=Control.MouseFilterEnum.Ignore };
            AddChild(_memory);
            _memory.Bind(world,session,_saves,_tree,_change.Garden);
        }
        if (Life.Egg == null && Life.Phase != LifePhase.Naming) return;
        world.Pet.Visible = Life.Egg == null;
        if (Life.Egg != null)
        {
            _shell = new(_tree.GetNode<Node3D>("Nest"), Life.Color);
            _ui.Accent = _shell.Accent;
        }
        Freeze();
        if (Life.Egg!=null && Life.Story.Generation>1)
        {
            _world.Light.Apply(300,WorldMode.Location);
            if (Life.Phase==LifePhase.EggGift)
            {
                _gift = new(_shell!, Life.Rewards!.Grants[^1].Color);
                OnCue("M09");
            }
        }
        if (Life.Phase != LifePhase.Intro) return;
        if (!creating) EndIntro();
        else
        {
            var flight = GetNode<TextureRect>("Flight");
            _intro = new(world.Map,flight,Life.Color);
            _ui.Preview = flight.Texture;
            _controls = 3;
            Window("M01");
            Speak("N01");
        }
    }

    private void SyncGrowth()
    {
        int age = _session.State.Pet.Day;
        bool magic = _world.Bed.Director.Magic;
        if (_day != age || _readiness != Life.Readiness)
        {
            bool offered = !_readiness.Invited && Life.Readiness.Invited;
            _day = _world.AgeDay = age;
            _readiness = Life.Readiness;
            var id = Life.Story;
            int day = System.Math.Max(1,age);
            if (!magic) ((LeafPalette)_world.Pet).SetAge(day);
            _world.Map.GetNode<LeafPalette>("Diorama/Leaf").SetAge(day);
            _tree.RestoreBranch(Life,day);
            _mapTree.RestoreBranch(Life,day);
            if (offered) Speak("N12");
        }
        _tree.Evening = _mapTree.Evening = WorldClock.PhaseAt(_world.ActiveSeconds) == DayPhase.Evening;
        if (magic && !_magic)
        {
            Window("M03");
            Speak(age switch { 3=>"N09", 6=>"N10", _=>"N11" });
        }
        if (!magic && _magic) Window("");
        _magic = magic;
        if (_readiness.Invited)
        {
            bool inviting = _world.Prompts.Showing == WishKind.Change;
            _mapButton.SelfModulate = inviting ? new Color(1.45f,1.35f,.86f) : Colors.White;
        }
    }

    private bool FirstMorning => Life.Native && _session.State.Pet.Day == 1 &&
        !_session.State.Route.Visited(new(Location.Meadow));

    private void Celebrate(int matches)
    {
        _ui.Hearts = 1;
        _ui.Matches = matches;
    }

    private void OnCue(string cue)
    {
        if (cue.StartsWith('M'))
        {
            Window(cue.Length==1 ? "" : cue);
            _narrator.Cancel();
        }
        else Speak(cue);
    }

    private void BeginChange()
    {
        _memory?.Dismiss();
        Freeze();
        _ui.Hide();
        _change.Begin();
    }

    private void Freeze()
    {
        _frozen = true;
        _ui.Card = _ui.Morning = false;
        _elapsed = 0;
        _world.Pointer.Interrupt();
        _rest = _world.Pet.Transform;
        _world.ProcessMode = _hud.ProcessMode = ProcessModeEnum.Disabled;
        _hud.Hide();
        _world.GetNode<CanvasLayer>("Wish").Hide();
        _world.GetNode<CanvasLayer>("Loupe").Hide();
        _world.Pet.GetNode<LeafMotion>("Motion").Active = false;
        _player = _world.Pet.GetNode<AnimationPlayer>("Model/AnimationPlayer");
        _player.Play("Idle");
        if (_shell == null) return;
        _lens = new Camera3D { Fov = 32 };
        _world.AddChild(_lens);
        _lens.MakeCurrent();
        Pose(0);
    }

    private void Thaw()
    {
        if (!_frozen) return;
        _frozen = false;
        _player.Stop();
        _world.Pet.Transform = _rest;
        _world.Pet.GetNode<LeafMotion>("Motion").Active = true;
        _world.Pet.Show();
        _world.ProcessMode = _hud.ProcessMode = ProcessModeEnum.Inherit;
        _world.Camera.MakeCurrent();
        _hud.Show();
        _world.GetNode<CanvasLayer>("Wish").Show();
        _world.GetNode<CanvasLayer>("Loupe").Show();
    }

    internal void Close()
    {
        _intro?.Close();
        _clock.Modulate = Colors.White;
        _mapButton.SelfModulate = Colors.White;
        UnbindAudio();
        _world.Celebrate = null;
        Thaw();
        RemoveShell();
        Hide();
        ProcessMode = ProcessModeEnum.Disabled;
    }

    private void RemoveShell()
    {
        if (_shell == null) return;
        _world.Camera.MakeCurrent();
        _lens.QueueFree();
        _shell.Egg.QueueFree();
        _shell = null;
    }

    private void EndIntro()
    {
        _intro?.Close();
        _intro = null;
        _ui.Preview = null;
        _clock.Modulate = Colors.White;
        Window("");
        _ui.Confirming = false;
        _gesture.Cancel();
        _session.ChangeLife(Birth.EndIntro);
        _narrator.Cancel();
        Speak("N03");
    }

    private void Pose(float seconds)
    {
        var egg = _shell!.Egg.GlobalPosition;
        var target = _world.Pet.GetParent<Node3D>().ToGlobal(_rest.Origin);
        float step = Mathf.SmoothStep(2.4f,7,seconds);
        var center = egg.Lerp(target+Vector3.Up*.58f,step);
        float reveal = Mathf.SmoothStep(1.45f,2.4f,seconds)*(1-Mathf.SmoothStep(2.4f,3.8f,seconds));
        center += Vector3.Up*(.11f*reveal);
        _lens.LookAtFromPosition(center+new Vector3(0,1.26f+step*.62f,4+step*1.1f+.24f*reveal),center);
        _ui.Egg = _lens.UnprojectPosition(egg);
        _shell.Animate(_ui.Age,Steps,_wobble,seconds);
        if (seconds < 2) return;
        _world.Pet.Show();
        _world.Pet.Scale = _rest.Basis.Scale*Mathf.Lerp(.24f,1,step);
        float lift = Mathf.Lerp(-.16f,.14f,Mathf.SmoothStep(2,2.75f,seconds));
        lift = lift*(1-step)+.415f*Mathf.Sin(step*Mathf.Pi);
        _world.Pet.GlobalPosition = egg.Lerp(target,step)+Vector3.Up*lift;
    }

    private void AdvanceHatch(float dt)
    {
        if (_saves.Writing && _elapsed == 0) return;
        float previous = _elapsed;
        _elapsed += dt;
        if (previous < 2 && _elapsed >= 2) Speak("N04");
        if (previous < 7 && _elapsed >= 7) _player.Play("GreetingWave",.15);
        Pose(_elapsed);
        if (_elapsed < 10 || _saves.Writing) return;
        _session.ChangeLife(s => Birth.Hatch(s,StoryStore.BirthKey(s.Life!)));
        if (Life.Story.Generation>1) _refresh=true;
        _ui.Spark = 1;
        _player.Play("Idle",.15);
        RemoveShell();
        if(!_refresh) NewbornNames();
    }

    internal void NewbornNames()=>Speak("N05");

    private void Living()
    {
        bool free = _world.Pointer.CanProcess() && !_world.Map.Opened && !_world.Travel.Moving &&
            !_world.Travel.InTransit && _world.Active == _world.Layout.Resolve(Location.Grove) &&
            _world.Pointer.PageFree && _world.Pointer.CapturedId == 0;
        _change.InGarden(free && _readiness.Ready);
        _ui.Card = free && !_change.Previewing;
        var arrow = _hud.GetNode<Control>("Previous");
        _ui.Morning = free && FirstMorning && arrow.IsVisibleInTree();
        if (_ui.Morning)
        {
            _ui.Arrow = arrow.GetGlobalRect().GetCenter();
            if (!_morningOffered) Speak("N22");
            _morningOffered = true;
        }
        else if (CurrentCue == "N22") _narrator.Cancel();
    }

    public override void _Process(double delta)
    {
        AdvanceScene(delta);
        if(!_refresh) UpdateSound((float)delta);
        else StopEvents();
    }

    private void AdvanceScene(double delta)
    {
        if (_saves.Blocked || _books.Mode!=0) return;
        if (_refresh)
        {
            if (!_saves.Writing)
            {
                SetProcess(false);
                var main=GetParent<Main>();
                Callable.From(() => main.RefreshGeneration(this)).CallDeferred();
            }
            return;
        }
        if (_change.Active)
        {
            _change.Tick((float)delta);
            if (Life.Phase==LifePhase.EggGift) _refresh=true;
            return;
        }
        SyncGrowth();
        float dt = (float)delta;
        _ui.Size = GetViewport().GetVisibleRect().Size;
        _ui.Age += dt;
        _ui.Spark = Mathf.Max(0,_ui.Spark-dt);
        _ui.Bounce = Mathf.Max(0,_ui.Bounce-dt*1.45f);
        _ui.Hearts = Mathf.Max(0,_ui.Hearts-dt);
        _wobble = Mathf.Max(0,_wobble-dt*1.5f);
        if (_frozen) _player.Advance(dt);
        switch (Life.Phase)
        {
            case LifePhase.EggGift:
                if (_gift!.Advance(dt,_lens))
                {
                    _gift=null;
                    _session.ChangeLife(Succession.Land);
                    OnCue("M");
                    Speak("N21");
                }
                break;
            case LifePhase.Intro when _intro != null && !_ui.Confirming:
                var before = _intro.Time;
                _controls = Mathf.Max(0,_controls-dt);
                _ui.SkipAlpha = Mathf.MoveToward(_ui.SkipAlpha,_controls>0 ? 1 : 0,dt*4);
                _clock.Modulate = new Color(1,1,1,_ui.SkipAlpha);
                if (_intro.Advance(dt)) EndIntro();
                else if (before < 12 && _intro.Time >= 12) Speak("N02");
                break;
            case LifePhase.Nest:
                _idle += dt;
                _ui.Hint = Mathf.SmoothStep(1,1.5f,_idle);
                Pose(0);
                break;
            case LifePhase.Hatching: AdvanceHatch(dt); break;
            case LifePhase.Living: Living(); break;
        }
        if (_ui.Hearts>0) _ui.Pet = _world.Camera.UnprojectPosition(_world.Pet.GlobalPosition+Vector3.Up*.65f);
        _ui.Life = Life;
        _memory?.Tick(dt,_shell==null ? null : _lens,_ui.Card);
        bool visible = (_frozen || _ui.Card || _ui.Hearts>0) && Life.Phase!=LifePhase.EggGift &&
            Life.Visitors?.Garden!=true && _memory?.Modal!=true;
        _ui.Visible = visible;
        if (visible) _ui.QueueRedraw();
    }

    private void Select(ButtonId id)
    {
        switch (id)
        {
            case ButtonId.Skip: _ui.Confirming = true; break;
            case ButtonId.Resume: _ui.Confirming = false; break;
            case ButtonId.Accept: EndIntro(); break;
            case ButtonId.Card when !_saves.Writing:
                _session.ChangeLife(Birth.OpenNames);
                if (Life.Phase == LifePhase.Naming) Freeze();
                break;
            case ButtonId.Daisy or ButtonId.Tulip or ButtonId.Bell:
                _ui.Candidate = (PetName)id;
                _ui.Bounce = 1;
                _player.Play("GreetingWave",.1);
                _player.Seek(0,true);
                Speak($"N0{5+(int)id}");
                break;
            case ButtonId.Confirm or ButtonId.Later when !_saves.Writing:
                _session.ChangeLife(s => Birth.FinishNaming(s,id == ButtonId.Confirm ? _ui.Candidate : null));
                if(id==ButtonId.Confirm && Life.Phase==LifePhase.Living && Life.Name==_ui.Candidate)
                    Learn("N05",InputMethod.Click);
                _ui.Candidate = PetName.None;
                _narrator.Cancel();
                Thaw();
                break;
        }
        _ui.Life = Life;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPaused || what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut)
        {
            _gesture.Cancel();
            _change?.Interrupt();
            _memory?.Cancel();
            _pressed = ButtonId.None;
        }
    }

    public override void _Input(InputEvent input)
    {
        if (GetTree().Paused || _saves.Blocked || _refresh || _world.Album.Opened) return;
        if (_memory!=null && _memory.Handle(input,_clock.GetGlobalRect()))
        {
            _gesture.Cancel();
            if (input is not InputEventMouseMotion) GetViewport().SetInputAsHandled();
            return;
        }
        if (_ui.Confirming && (input.IsActionPressed("back") || input.IsActionPressed("cancel")))
        {
            Select(ButtonId.Resume);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_change.Back(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is not InputEventMouse mouse) return;
        if (_intro != null) _controls = 3;
        if (_clock.IsVisibleInTree() && _clock.GetGlobalRect().HasPoint(mouse.Position))
        {
            _gesture.Cancel();
            _pressed = ButtonId.None;
            if(mouse is InputEventMouseButton) _change.Interrupt();
            else _change.CancelPress();
            if (_ui.Confirming || (_intro != null && _ui.SkipAlpha < .2f)) GetViewport().SetInputAsHandled();
            return;
        }
        if (_change.Handle(mouse))
        {
            GetViewport().SetInputAsHandled();
            if (_change.Active && !_frozen) BeginChange();
            else if (Life.Phase==LifePhase.Naming && !_frozen) Freeze();
            return;
        }
        var hit = _ui.Hit(mouse.Position);
        if (!_frozen && _pressed == ButtonId.None && (hit != ButtonId.Card || !input.IsActionPressed("primary"))) return;
        // Motion must still reach the hand overlay while gameplay is suspended.
        if (input is InputEventMouseButton) GetViewport().SetInputAsHandled();
        if (Life.Phase == LifePhase.Nest)
        {
            if (PointerRouter.StrokeEgg(mouse,_lens,_shell!.Egg,_gesture,ref _origin,out bool tapped) && !_saves.Writing)
            {
                if(Steps==0) Learn("N03",InputMethod.Drag);
                Learn("H01",InputMethod.Drag);
                _session.ChangeLife(Birth.Stroke);
                _idle = 0;
                _wobble = _ui.Spark = 1;
            }
            if (tapped && !_saves.Writing)
            {
                _wobble=.65f;
                Miss("H01");
            }
            return;
        }
        if (input.IsActionPressed("primary")) _pressed = hit;
        if (input.IsActionReleased("primary"))
        {
            var down = _pressed;
            _pressed = ButtonId.None;
            if (down == hit) Select(hit);
        }
    }
}
