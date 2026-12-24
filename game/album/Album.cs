using Godot;
using Pets.Rules;
using System;

namespace Pets;

public partial class Album : CanvasLayer
{
    private enum Hit { None, Back, Tab, Front, Previous, Next, Studio, Filter, Heart, Outside, Frame, Badge, House, Replace, Remove }
    private WorldStage _world = null!;
    private SubViewport _stage = null!;
    private PageView _view = null!;
    private Gallery _gallery = null!;
    private int _slot;
    private (int Slot,Location Room)? _badge;
    private PlacementView _placement = null!;
    internal RoomPictures Pictures { get; private set; } = new();
    private Node3D _pet = null!;
    private Node3D _cover = null!, _spread = null!, _turn = null!, _invitation = null!;
    private AnimationPlayer _wave = null!;
    private AlbumPages _catalog = null!;
    private ProcessModeEnum _previous;
    private Hit _pressed;
    private Vector2? _start;
    private float _elapsed, _transition;
    private int _direction;
    private const float Duration = .36f;

    internal Storage.ArtStore? Store { get; set; }
    internal event Action? Changed;
    internal event Action<ArtworkCatalog>? FavoritesChanged;
    internal AlbumState State { get; private set; }
    public bool Opened => State.Open;
    public bool Pages => State.Pages;
    public bool FavoritesOnly => State.FavoritesOnly;
    public int Index { get; private set; }
    private bool Between => _gallery.Between;
    public bool Invitation => Opened && !Between && Pages && _catalog.Invitation;
    public int Works => _view.Count;

    public override void _Ready()
    {
        _world = GetParent<WorldStage>();
        _stage = GetNode<SubViewport>("Stage");
        _cover = _stage.GetNode<Node3D>("Book/Cover");
        _spread = _stage.GetNode<Node3D>("Book/Spread");
        _turn = _stage.GetNode<Node3D>("Book/Turn");
        var cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://album/fabric.gdshader") };
        foreach (MeshInstance3D mesh in _stage.GetNode("Book").GetChildren())
            mesh.MaterialOverride = cloth;
        _turn.Position = Vector3.Up*.052f;
        _invitation = _stage.GetNode<Node3D>("Invitation");
        _invitation.GetNode<Node3D>("Stand/CloverStool").Hide();
        foreach (MeshInstance3D mesh in _invitation.FindChildren("*","MeshInstance3D",true,false))
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _pet = _invitation.GetNode<Node3D>("Leaf");
        _wave = _invitation.GetNode<AnimationPlayer>("Leaf/Model/AnimationPlayer");
        _placement = GetNode<PlacementView>("Placement");
        _gallery = GetNode<Gallery>("Gallery");
        _view = GetNode<PageView>("Picture");
        _view.Texture = _stage.GetTexture();
        _view.Clock = GetNodeOrNull<Control>("../../Pause/Clock");
        _view.Resized += Fit;
        ProcessMode = ProcessModeEnum.Disabled;
    }

    private void Fit()
    {
        if (!Opened || _view.Unit <= 0) return;
        _stage.Size = SceneResidency.OverviewSize(_view.Size,_world.Detail);
        _stage.GetNode<Camera3D>("Camera").Size = .00032f*_view.Size.Y/_view.Unit;
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        _view.QueueRedraw();
    }

    internal void Restore(AlbumState state,PictureState pictures)
    {
        State = state;
        Pictures = new RoomPictures(pictures);
    }

    internal void OpenFrame(Location room)
    {
        if (Opened || !_world.Pointer.PageFree || _world.Travel.InTransit) return;
        var art = Pictures.State.In(room);
        Pictures.Edit(room);
        State = new(true,true,art,false,art!=null);
        Present();
        Changed?.Invoke();
    }

    internal void Resume()
    {
        if (Opened) Present();
    }

    internal void OpenBetween()
    {
        if (Opened || _world.Snapshot().Life?.Visitors?.Garden!=true) return;
        _gallery.Between=true;
        State = State with { Open=true };
        Present();
    }

    internal void Open(Guid? artworkId)
    {
        var pointer = _world.Pointer;
        if (Opened || !pointer.CanProcess() || !pointer.CanChooseDestination ||
            pointer.CapturedId != 0 || _world.Travel.InTransit || _world.Bed.State.Covered) return;
        if (artworkId is Guid id)
        {
            if (!_world.Snapshot().Catalog.Originals.Contains(id)) return;
            State = new(true,true,id);
        }
        else State = State with { Open = true };
        Present();
        Changed?.Invoke();
    }

    private void Present()
    {
        var snapshot = _world.Snapshot();
        _view.Catalog = snapshot.Catalog;
        _catalog = new(snapshot.Catalog);
        Index = _catalog.Find(State.Anchor,FavoritesOnly);
        _view.Origin = _world.Map.Thumbnail(new(_world.Travel.Current, _world.Travel.AtSpring));
        _previous = _world.ProcessMode;
        ProcessMode = ProcessModeEnum.Pausable;
        _world.ProcessMode = ProcessModeEnum.Disabled;
        Fit();
        Display(0);
        if (State.Enlarged) Enlarge(State.Anchor!.Value,Gallery.Paper.GetCenter());
        Show();
        if (Pictures.State.Candidate is Guid id) Place(id);
    }

    internal void RecordPictures(bool walls=false)
    {
        if (walls) _world.Map.Preview.Walls(Pictures.State);
        Changed?.Invoke();
    }

    private void Place(Guid id)
    {
        if (Pictures.State.Candidate == null)
        {
            State = State with { Anchor=id };
            Pictures.Begin(id);
            if (Pictures.State.Editing is Location room) Pictures.Preview(room,id);
            RecordPictures();
        }
        if (!_gallery.Visible) _gallery.Present(id,Store,false,false,Gallery.Paper.GetCenter());
        _placement.Present();
    }

    internal void EndPlacement(bool toWorld)
    {
        if (toWorld) Close();
        else if (!State.Enlarged) ToSpread(Pictures.State.Editing != null);
        else
        {
            _gallery.OnWall = Pictures.State.Editing.HasValue;
            _view.Pictures = Pictures.State;
            _view.QueueRedraw();
            Changed?.Invoke();
        }
    }

    private void Visit(Location room)
    {
        Close();
        if (_world.Travel.Current==room) return;
        _world.Map.Open();
        _world.Map.Choose(room);
    }

    private void Close()
    {
        Pictures.Edit(null);
        State = State with { Open = false, Enlarged = false };
        _gallery.Dismiss();
        _view.Clear();
        _wave.Stop();
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        Hide();
        _gallery.Between=false;
        _world.ProcessMode = _previous;
        ProcessMode = ProcessModeEnum.Disabled;
        Changed?.Invoke();
    }

    private void Display(int direction)
    {
        if (direction!=0) _world.Soundscape.Interface("ui/page");
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        _elapsed = 0;
        _direction = direction;
        _transition = direction == 0 ? 0 : Duration;
        _spread.Visible = Pages;
        _cover.Visible = !Pages;
        _turn.Visible = direction != 0;
        _invitation.Visible = Invitation;
        ((MeshInstance3D)_spread).SetInstanceShaderParameter("invitation",Invitation);
        if (Invitation) _wave.Play("GreetingWave");
        else _wave.Stop();
        var works = Pages ? _catalog.Spread(Index,FavoritesOnly) : [];
        _view.Pictures = Pictures.State;
        _view.Enlarged = State.Enlarged;
        _view.Filtered = FavoritesOnly;
        _view.Display(Pages, Invitation, Index > 0, Index+1 < _catalog.Spreads(FavoritesOnly), Store, works);
        Animate(0);
    }

    private void Enlarge(Guid id, Vector2 from)
    {
        State = State with { Anchor=id, Enlarged=true };
        Index = _catalog.Find(id,FavoritesOnly);
        _view.Enlarged = true;
        _view.QueueRedraw();
        _gallery.OnWall = Pictures.State.Editing is Location room && Pictures.State.In(room)==id;
        _gallery.Present(id,Store,_view.Catalog.Favorites.Contains(id),
            (FavoritesOnly ? _view.Catalog.Favorites.Length : _catalog.Count)>1,from);
    }

    private void ToSpread(bool replacing = false)
    {
        if (!replacing) Pictures.Edit(null);
        _gallery.Dismiss();
        State = State with { Enlarged=false };
        Index = _catalog.Find(State.Anchor,FavoritesOnly);
        Display(0);
        Changed?.Invoke();
    }

    private void ToggleHeart()
    {
        _world.Soundscape.Interface("ui/twinkle");
        State = State.ToggleHeart(_view.Catalog,out var catalog);
        FavoritesChanged?.Invoke(catalog);
        _view.Catalog = catalog;
        _catalog = new(catalog);
        if (!State.Enlarged) { ToSpread(); return; }
        Enlarge(State.Anchor!.Value,Gallery.Paper.GetCenter());
        Changed?.Invoke();
    }

    private void Filter()
    {
        State = State with { FavoritesOnly=!FavoritesOnly, Anchor=State.OtherAnchor, OtherAnchor=State.Anchor };
        Index = _catalog.Find(State.Anchor,FavoritesOnly);
        Display(FavoritesOnly ? 1 : -1);
        Changed?.Invoke();
    }

    private void Flip(int step)
    {
        if (_start.HasValue) return;
        if (State.Enlarged)
        {
            Guid id = State.Anchor!.Value;
            if (_catalog.Move(id,step,FavoritesOnly) is not Guid next || next == id) return;
            Pictures.Edit(null);
            _world.Soundscape.Interface("ui/page");
            Enlarge(next,Gallery.Paper.GetCenter()+Vector2.Right*(step*145));
            Changed?.Invoke();
            return;
        }
        if (_transition > 0 || !Pages && step < 0) return;
        if (FavoritesOnly && (step == 0 || Index+step < 0)) { Filter(); return; }
        if (!Pages || step == 0 || Index+step < 0)
            State = State with { Pages = !Pages };
        else
        {
            if (Index+step >= _catalog.Spreads(FavoritesOnly)) return;
            Index += step;
            var anchor = Index == 0 ? (Guid?)null : _catalog.Spread(Index,FavoritesOnly)[0];
            State = State with { Anchor = anchor };
        }
        Display(step == 0 ? (Pages ? 1 : -1) : step);
        Changed?.Invoke();
    }

    public override void _Process(double delta) => Animate((float)delta);

    private void Animate(float dt)
    {
        _elapsed += dt;
        if (Invitation || _transition > 0)
            _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        if (_transition > 0)
        {
            _transition = Mathf.Max(0,_transition-dt);
            float progress = Mathf.SmoothStep(0,Duration,Duration-_transition);
            _turn.Rotation = Vector3.Back*Mathf.Pi*(_direction > 0 ? progress : 1-progress);
            _turn.Visible = _transition > 0;
        }
        if (Invitation)
        {
            float stroke = Mathf.Sin(_elapsed*Mathf.Tau/2.5f);
            float reach = 1-Mathf.SmoothStep(3.9f,4.7f,_elapsed);
            _pet.RotationDegrees = new(stroke*reach*4,25+reach*(12+stroke*3),-reach*3);
        }
        if (Invitation && !_wave.IsPlaying() && _elapsed > 6)
        {
            _wave.Play("GreetingWave");
            _elapsed = 0;
        }
        _view.Tick(_elapsed,_transition/Duration);
    }

    public Vector2 BackPoint() => _view.Screen(PageView.Back);
    public Vector2 NextPoint() => _view.Screen(PageView.Next);
    public Vector2 StudioPoint() => _view.Screen(PageView.Studio);
    public Vector2 TabPoint() => _view.Screen(_view.Tab);

    public Vector2 BadgePoint(int slot,Location room) => _view.Screen(PageView.Badge(slot,room));
    public Vector2 WorkPoint(int i) => _view.Screen(PageView.CenterOf(i));
    public Vector2 FavoritesPoint() => _view.Screen(PageView.Hearts);

    private Hit Target(Vector2 at)
    {
        var p = _view.Local(at);
        bool Near(Vector2 center,float w,float h) => new Rect2(center-new Vector2(w,h),new Vector2(w,h)*2).HasPoint(p);
        if (State.Enlarged)
        {
            if (Near(Gallery.House,80,80) && !Between) return Hit.House;
            if (_gallery.OnWall && Near(Gallery.Replace,80,80)) return Hit.Replace;
            if (_gallery.OnWall && Near(Gallery.Remove,80,80)) return Hit.Remove;
            if (Near(Gallery.Heart,80,80)) return Hit.Heart;
            if (_gallery.Multiple && Near(Gallery.Previous,65,84)) return Hit.Previous;
            if (_gallery.Multiple && Near(Gallery.Next,65,84)) return Hit.Next;
            return Gallery.Paper.Grow(54).HasPoint(p) ? Hit.None : Hit.Outside;
        }
        if (Near(PageView.Back,109,66)) return Hit.Back;
        if (Near(_view.Tab,79,91)) return Hit.Tab;
        if (!Pages) return Near(new(800,500),398,430) ? Hit.Front : Hit.None;
        if (!_view.Catalog.Favorites.IsEmpty && Near(PageView.Hearts,79,80)) return Hit.Filter;
        if (_view.BadgeAt(p)!=null) return Hit.Badge;
        if (_view.Hit(p)>=0) return Hit.Frame;
        if (Invitation && Near(PageView.Studio,137,76)) return Hit.Studio;
        if (Index > 0 && Near(PageView.Previous,65,84)) return Hit.Previous;
        if (Index+1 < _catalog.Spreads(FavoritesOnly) && Near(PageView.Next,65,84)) return Hit.Next;
        return Hit.None;
    }

    internal bool Interactive(Vector2 at) => Opened &&
        (_placement.Visible ? _placement.Interactive(at) : Target(at) != Hit.None);

    public override void _Notification(int what)
    {
        if (what == NotificationPaused || what == NotificationWMWindowFocusOut) _start = null;
    }

    public override void _Input(InputEvent input)
    {
        if (!Opened || input.IsActionPressed("pause")) return;
        if (_placement.Visible)
        {
            if (input is InputEventMouse pointer && _view.Clock?.GetGlobalRect().HasPoint(pointer.Position)==true)
            {
                _placement.Interrupt();
                return;
            }
            _placement.Handle(input);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input.IsCanceled()) _start = null;
        else if (input.IsActionPressed("back") || input.IsActionPressed("cancel") || input.IsActionPressed("album"))
        {
            _start = null;
            if (State.Enlarged && !input.IsActionPressed("album")) ToSpread();
            else Close();
        }
        else if (input.IsActionPressed("next_place") || input.IsActionPressed("wheel_next")) Flip(1);
        else if (input.IsActionPressed("previous_place") || input.IsActionPressed("wheel_previous")) Flip(-1);
        else if (input is InputEventMouse mouse)
        {
            if (_view.Clock?.GetGlobalRect().HasPoint(mouse.Position) == true)
            {
                _start = null;
                return;
            }
            if (input.IsActionPressed("primary"))
            {
                _start = _transition > 0 || mouse is InputEventMouseButton { DoubleClick: true } ? null : mouse.Position;
                _pressed = Target(mouse.Position);
                _slot = _view.Hit(_view.Local(mouse.Position));
                _badge = _view.BadgeAt(_view.Local(mouse.Position));
            }
            if (input.IsActionReleased("primary") && _start is Vector2 start)
            {
                _start = null;
                var d = (mouse.Position-start)/_view.Unit;
                if (Mathf.Abs(d.X) > Mathf.Max(110,Mathf.Abs(d.Y))) Flip(d.X < 0 ? 1 : -1);
                else if (_pressed != Hit.None && _pressed == Target(mouse.Position))
                {
                    if (_pressed == Hit.Frame && _view.Hit(_view.Local(mouse.Position)) != _slot ||
                        _pressed == Hit.Badge && _view.BadgeAt(_view.Local(mouse.Position)) != _badge)
                    {
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                    if (_pressed is Hit.Back or Hit.Studio or Hit.Badge or Hit.Remove)
                        _world.Pointer.Pages?.ProtectReturn(mouse.Position);
                    Select(_pressed);
                }
            }
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    private void Select(Hit hit)
    {
        switch (hit)
        {
            case Hit.House:
                Pictures.Edit(null);
                _gallery.OnWall = false;
                Place(State.Anchor!.Value);
                break;
            case Hit.Replace: ToSpread(replacing:true); break;
            case Hit.Remove:
                Pictures.Remove(Pictures.State.Editing!.Value);
                _world.Map.Preview.Walls(Pictures.State);
                Close();
                break;
            case Hit.Badge: if (!Between) Visit(_badge!.Value.Room); break;
            case Hit.Frame:
                if (Pictures.State.Editing!=null) { Place(_view.Work(_slot)); break; }
                _world.Soundscape.Interface("ui/twinkle");
                _world.Pet.GetNode<Voice>("Voice").PlayCue("purr");
                Enlarge(_view.Work(_slot),PageView.CenterOf(_slot));
                Changed?.Invoke();
                break;
            case Hit.Heart: ToggleHeart(); break;
            case Hit.Filter: Filter(); break;
            case Hit.Outside: ToSpread(); break;
            case Hit.Back: Close(); break;
            case Hit.Tab: Flip(0); break;
            case Hit.Front:
            case Hit.Next: Flip(1); break;
            case Hit.Previous: Flip(-1); break;
            case Hit.Studio:
                Close();
                if (_world.Travel.Current == Location.Studio) return;
                _world.Map.Open();
                _world.Map.Choose(Location.Studio);
                break;
        }
    }
}
