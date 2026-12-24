using Godot;
using Pets.Rules;
using System;

namespace Pets;

public partial class WorldMap : CanvasLayer
{
    private enum Phase { Closed, Browse, Fly, Cancel }
    private Phase _phase;
    private WorldStage _world = null!;
    private SubViewport _stage = null!;
    private TextureRect _picture = null!;
    private TextureButton _back = null!;
    private Camera3D _lens = null!;
    private Node3D _pet = null!;
    private Node3D? _item;
    private MeadowChoice _choice;
    private AnimationPlayer _wave = null!;
    private MapScenery? _garden;
    private Node3D[] _sets = [];
    private Vector3[] _bases = [];
    private OmniLight3D[] _lights = [];
    private int SpringIndex => _sets.Length;
    private Vector2 _size;
    private Vector3 _wide;
    private RoutePoint _origin;
    private float _extent, _age, _elapsed, _petSize;
    private int _pressed = -1;
    private ProcessModeEnum _previous;
    private long _trip;
    private RoutePoint _destination;
    private const float Duration = 1.48f;
    internal WorldPreview Preview { get; private set; } = null!;
    public bool Opened => _phase != Phase.Closed;
    public Location Here => Preview.Here.Place;
    public int Hovered { get; private set; } = -1;

    public override void _Ready()
    {
        _world = GetParent<WorldStage>();
        Preview = new(_world);
        _stage = GetNode<SubViewport>("Diorama");
        int count = _world.Layout.Count;
        _sets = new Node3D[count];
        _bases = new Vector3[count];
        _lights = new OmniLight3D[count];
        if (_world.Layout.HasGrove)
            _stage.AddChild(new Node3D { Name = "Grove", Position = new(16, 0, -13.5f) });
        _lens = _stage.GetNode<Camera3D>("Camera");
        _wide = _lens.Position;
        _picture = GetNode<TextureRect>("Picture");
        _picture.Texture = _stage.GetTexture();
        _picture.Draw += DrawDestinations;
        _back = GetNode<TextureButton>("Back");
        _back.Pressed += Cancel;
        _pet = _stage.GetNode<Node3D>("Leaf");
        _wave = _pet.GetNode<AnimationPlayer>("Model/AnimationPlayer");
        _stage.GetNode<Node3D>("House/Front").Hide();
        for (int i = 0; i < _sets.Length; i++)
        {
            var place = (Location)i;
            bool room = HouseEntry.IsRoom(place);
            var set = _stage.GetNode<Node3D>(room ? $"House/Interior/{place}Set" : place.ToString());
            _sets[i] = set;
            _bases[i] = set.Position;
            var light = new OmniLight3D
            {
                LightColor = new("ffe782"), LightEnergy = 0, OmniRange = room ? 7 : 12,
                Position = room ? new(0,3,-0.5f) : new(0,4,0)
            };
            set.AddChild(light);
            _lights[i] = light;
        }
    }

    private void Fit()
    {
        _size = GetViewport().GetVisibleRect().Size;
        _stage.Size = SceneResidency.OverviewSize(_size,_world.Detail);
        _picture.Size = _size;
        _extent = Mathf.Max(32, 52*_size.Y/_size.X);
        _lens.Size = _extent;
        _lens.Position = _wide;
        _back.Size = Vector2.One * Mathf.Clamp(_size.Y*0.12f,62,154);
        _back.Position = new(0.023f*_size.X,_size.Y*0.96f-_back.Size.Y);
    }

    private Vector3 Center(Location place)
    {
        var set = _sets[(int)place];
        var local = HouseEntry.IsRoom(place) ? new Vector3(0,2.7f,-2) : Vector3.Up*1.7f;
        var center = _bases[(int)place]+local;
        return set.GetParent() is Node3D parent ? parent.ToGlobal(center) : center;
    }

    public Vector2 Point(Location place) =>
        _lens.UnprojectPosition(Center(place)) * _size / (Vector2)_stage.Size;

    private static readonly Vector3 Pond = new(1, 1.9f, 16.3f);
    public Vector2 SpringPoint() => _lens.UnprojectPosition(Pond) * _size / (Vector2)_stage.Size;

    private bool HitsGrove(Vector2 at)
    {
        // Test the resting island before the meadow's padded target, even during hover.
        var center = _bases[(int)Location.Grove] + Vector3.Up * .25f;
        Vector2 Project(Vector3 point) => _lens.UnprojectPosition(point) * _size / (Vector2)_stage.Size;
        var radius = MapScenery.GroveRadius;
        var projected = Project(center + new Vector3(radius.X, 0, radius.Y)) - Project(center);
        if (((at - Project(center)) / projected).LengthSquared() <= 1) return true;
        var crown = (at - Point(Location.Grove)) * (_extent / _size.Y) + Vector2.Down * 4.5f;
        return (crown / new Vector2(5.5f, 3.3f)).LengthSquared() <= 1;
    }

    public int Hit(Vector2 at)
    {
        if (_phase != Phase.Browse || _back.GetGlobalRect().HasPoint(at)) return -1;
        if (((at-SpringPoint()) * (_extent/_size.Y) / new Vector2(6.7f,3.7f)).LengthSquared() <= 1) return SpringIndex;
        if (_world.Layout.HasGrove && HitsGrove(at)) return (int)Location.Grove;
        for (int i = 0; i < _sets.Length; i++)
        {
            var place = (Location)i;
            var d = (at - Point(place)).Abs()*(_extent/_size.Y);
            if (HouseEntry.IsRoom(place) ? d.X < 4.23f && d.Y < 2.92f :
                (d / new Vector2(7.85f,5.55f)).LengthSquared() <= 1) return i;
        }
        return -1;
    }

    internal void Prime(WorldSnapshot state)
    {
        if (_garden != null) return;
        _garden = new MapScenery(_stage);
        _world.Layout.Resolve(Location.Meadow).Plants!.ShareBlooms(_stage);
        Preview.Refresh(state);
        _garden.Refresh(Preview);
    }

    private void Prepare()
    {
        Preview.Refresh(_world.Snapshot());
        _garden!.Refresh(Preview);
        _world.Light.Project(_stage, cutaway:false);
        Fit();
        _age = _elapsed = 0;
        Hovered = _pressed = -1;
        Highlight(1);
    }

    internal SubViewport BeginFlight()
    {
        Prepare();
        _pet.Hide();
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        return _stage;
    }

    internal void EndFlight()
    {
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        Fit();
    }

    internal AtlasTexture Thumbnail(RoutePoint previous)
    {
        Prepare();
        _pet.Hide();
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        var center = (previous.Spring ? SpringPoint() : Point(previous.Place)) * (Vector2)_stage.Size / _size;
        var pixels = (HouseEntry.IsRoom(previous.Place) ? 8.3f : 13.5f) * _stage.Size.Y / _extent;
        return new AtlasTexture { Atlas = _stage.GetTexture(),
            Region = new Rect2(center-Vector2.One*pixels/2, Vector2.One*pixels) };
    }

    public void Open()
    {
        if (Opened || !_world.Pointer.CanProcess() || !_world.Pointer.CanChooseDestination ||
            _world.Pointer.CapturedId != 0 || _world.Travel.InTransit) return;
        _world.GetNode<HintView>("Wish/View").EndInvitation();
        Prepare();
        _petSize = HouseEntry.IsRoom(Here) ? 1.56f : 2.05f;
        _origin = Preview.Here;
        _pet.Position = Anchor(_origin);
        _pet.Scale = Vector3.One*_petSize;
        _pet.Show();
        ShowSelection();
        _wave.Play("GreetingWave");
        _phase = Phase.Browse;
        _back.Show();
        Present();
    }

    private void ShowSelection()
    {
        _choice = _world.Active.Food?.Basket is { PendingTrayFruit: true } preview
            ? FruitSelection.For(preview.Chosen.Kind) : _world.Pointer.Choice;
        bool can = _world.Spring.Can.Selected;
        if ((!can && _choice == MeadowChoice.None) || _world.Active.Food is not { } food) return;
        bool mug = _choice == MeadowChoice.Cup;
        var model = can ? _world.Spring.Can.Model : mug ? food.Cup.Model : food.Basket.Chosen;
        _item = new Node3D { Name = "TravelItem" };
        _stage.AddChild(_item);
        var icon = (Node3D)model.Duplicate();
        _item.AddChild(icon);
        icon.Transform = new(Basis.Identity.Scaled(Vector3.One * (can ? 2.05f : mug ? 2.8f : 3.8f)), Vector3.Zero);
        // Keep the silhouette legible against red toys and the mushroom roof.
        var backing = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1.65f, Height = 3.3f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new("fff6cd") },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = -_lens.Basis.Z * 1.3f,
            Basis = _lens.Basis * Basis.FromScale(new Vector3(1, 1, .2f))
        };
        _item.AddChild(backing);
        FollowPet();
        _picture.QueueRedraw();
    }

    private void FollowPet()
    {
        if (_item == null) return;
        float height = HouseEntry.IsRoom(Here) ? 3.65f : 5.2f;
        _item.Position = _pet.Position + _lens.Basis * new Vector3(.1f, height + .13f * Mathf.Sin(_age * 4), 5);
    }

    private void DrawButterfly()
    {
        float unit = _size.Y / _extent;
        Vector2 p = Point(Location.Grove) + new Vector2(4f,-5.7f)*unit;
        float flap = .86f+.12f*Mathf.Sin(_age*5);
        _picture.DrawCircle(p,1.86f*unit,new Color("fff7a780"),true,-1,true);
        for (int side=-1;side<=1;side+=2)
        {
            _picture.DrawSetTransform(p,side*.54f,new Vector2(side*flap,1));
            _picture.DrawCircle(new Vector2(.53f,-.79f)*unit,.71f*unit,new Color("9b53ba"),true,-1,true);
            _picture.DrawCircle(new Vector2(.53f,-.79f)*unit,.56f*unit,new Color("ff9cde"),true,-1,true);
            _picture.DrawCircle(new Vector2(.82f,.24f)*unit,.5f*unit,new Color("ac7beb"),true,-1,true);
            _picture.DrawCircle(new Vector2(.59f,-.94f)*unit,.17f*unit,Colors.White,true,-1,true);
        }
        _picture.DrawSetTransform(p,0,Vector2.One);
        _picture.DrawLine(Vector2.Up*.51f*unit,Vector2.Down*.66f*unit,new Color("6c3867"),.3f*unit,true);
        _picture.DrawCircle(new Vector2(0,-.5f)*unit,.25f*unit,new Color("6c3867"),true,-1,true);
        _picture.DrawSetTransform(Vector2.Zero,0,Vector2.One);
    }

    private void DrawDestinations()
    {
        if (_phase != Phase.Browse && _phase != Phase.Fly) return;
        if (_world.Readiness.Ready) DrawButterfly();
        bool canReach = _item != null && !Preview.Here.Spring && _phase == Phase.Browse;
        if (Hovered == SpringIndex || canReach)
        {
            float radius = 5.45f * _size.Y / _extent;
            _picture.DrawArc(SpringPoint(),radius,.35f,Mathf.Pi-.35f,40,
                Hovered == SpringIndex ? new Color("ffdd68") : new Color("aeff6d"),radius*.105f,true);
        }
        if (_phase != Phase.Browse || _item == null) return;
        float unit = _size.Y / _extent;
        for (int i = 0; i < _sets.Length; i++)
        {
            var place = (Location)i;
            if (new RoutePoint(place) == Preview.Here || (_world.Spring.Can.Selected
                ? place is not (Location.Pots or Location.Orchard) || _world.Spring.Can.Portions == 0
                : !_world.Transfer.Allowed(_choice, new(place)))) continue;
            bool room = HouseEntry.IsRoom(place);
            float radius = unit * (room ? 8 : 10);
            var center = Point(place) + Vector2.Down * (unit * (room ? 2.5f : 5.25f) - radius);
            float span = room ? .42f : .68f;
            float mid = Mathf.Pi / 2;
            _picture.DrawArc(center, radius, mid-span, mid+span, 40, new Color("50ae4290"), unit*.62f, true);
            _picture.DrawArc(center, radius, mid-span, mid+span, 40, new Color("c2ff8a"), unit*.32f, true);
            _picture.DrawArc(center, radius, mid-span, mid+span, 40, new Color("f6ffd6"), unit*.1f, true);
        }
    }

    private void Present()
    {
        _world.Fireflies.Clear();
        _previous = _world.ProcessMode;
        ProcessMode = ProcessModeEnum.Pausable;
        _world.ProcessMode = ProcessModeEnum.Disabled;
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        _picture.Modulate = new Color(1,1,1,0);
        Show();
    }

    public void Choose(Location target)
    {
        if (_phase != Phase.Browse || (uint)target >= _sets.Length) return;
        if (new RoutePoint(target) == Preview.Here) { Cancel(); return; }
        _world.ProcessMode = _previous;
        long trip = _world.Travel.Confirm(target,TravelSource.Map);
        _world.ProcessMode = ProcessModeEnum.Disabled;
        if (trip != 0) Fly(trip);
    }

    private void ChooseSpring()
    {
        if (Preview.Here.Spring) { Cancel(); return; }
        _world.ProcessMode = _previous;
        var side = Here == Location.Orchard ? Location.Orchard : Location.Pots;
        long trip = _world.Travel.ConfirmSpring(side, TravelSource.Map);
        _world.ProcessMode = ProcessModeEnum.Disabled;
        if (trip != 0) Fly(trip);
    }

    internal void Guide(RoutePoint target)
    {
        if (Opened) return;
        Open();
        if (!Opened) return;
        _world.ProcessMode = _previous;
        long trip = target.Spring ? _world.Travel.ConfirmSpring(target.Place,TravelSource.Hint)
            : _world.Travel.Confirm(target.Place,TravelSource.Hint);
        _world.ProcessMode = ProcessModeEnum.Disabled;
        if (trip==0) Cancel();
        else Fly(trip);
    }

    internal void Return()
    {
        if (Opened || !_world.Pointer.CanProcess() || !_world.Travel.CanReturn) return;
        Open();
        if (!Opened) return;
        _world.ProcessMode = _previous;
        long trip = _world.Travel.ReturnStep();
        _world.ProcessMode = ProcessModeEnum.Disabled;
        if (trip == 0) Cancel();
        else Fly(trip);
    }

    private void Fly(long ticket)
    {
        _trip = ticket;
        _destination = _world.Travel.State.Target;
        _phase = Phase.Fly;
        _picture.QueueRedraw();
        _back.Hide();
        _elapsed = 0;
        Hovered = _destination.Spring ? SpringIndex : (int)_destination.Place;
        _wave.Play("GreetingWave");
        _wave.Seek(0,true);
    }

    private Vector3 Anchor(RoutePoint point)
    {
        if (point.Spring) return Pond + new Vector3(-.25f,-1.55f,4.24f);
        var set = _sets[(int)point.Place];
        return HouseEntry.IsRoom(point.Place)
            ? set.ToGlobal(new(0,0.16f,1.65f))
            : set.ToGlobal(new(0,0.27f,3.8f));
    }

    private void Cancel()
    {
        if (_phase != Phase.Browse) return;
        _phase = Phase.Cancel;
        _picture.QueueRedraw();
        _elapsed = 0;
        _back.Hide();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPaused || what == NotificationWMWindowFocusOut) _pressed = -1;
    }

    public override void _Input(InputEvent input)
    {
        if (!Opened) return;
        if (input.IsActionPressed("back") || input.IsActionPressed("cancel") || input.IsActionPressed("world_map"))
            Cancel();
        else if (input.IsActionPressed("wheel_next") || input.IsActionPressed("wheel_previous") ||
            input.IsActionPressed("next_place") || input.IsActionPressed("previous_place"))
        {
            // All places fit on one page. Never scroll the world behind it.
        }
        else if (_phase == Phase.Browse && input is InputEventMouse mouse)
        {
            int next = Hit(mouse.Position);
            if (next != Hovered) _picture.QueueRedraw();
            Hovered = next;
            if (input.IsActionPressed("primary")) _pressed = Hovered;
            if (input.IsCanceled()) _pressed = -1;
            if (input.IsActionReleased("primary"))
            {
                int pressed = _pressed;
                _pressed = -1;
                if (pressed < 0 || pressed != Hovered) return;
                if (pressed == SpringIndex) ChooseSpring();
                else Choose((Location)pressed);
            }
            else return;
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    private void Highlight(float dt)
    {
        for (int i = 0; i < _sets.Length; i++)
        {
            var light = _lights[i];
            light.LightEnergy = Mathf.MoveToward(light.LightEnergy, i == Hovered ? 1.65f : 0, dt*10);
            float lift = light.LightEnergy/1.65f;
            _sets[i].Position = _bases[i] + Vector3.Up * (lift*(i<3 ? 0.23f : 0.56f));
            _sets[i].Scale = Vector3.One * (1 + lift*0.035f);
        }
    }

    public override void _Process(double delta)
    {
        if (!Opened) return;
        if (_size != GetViewport().GetVisibleRect().Size) Fit();
        float dt = (float)delta;
        _age += dt;
        _elapsed += dt;
        _garden!.Animate(_age);
        Highlight(dt);
        var start = Anchor(_origin) + Vector3.Up*(0.12f*Mathf.Sin(_age*3));
        float opacity = Mathf.SmoothStep(0,0.22f,_age);
        if (_phase == Phase.Fly)
            opacity *= Travel(start, Anchor(_destination));
        else
        {
            _pet.Position = start;
            if (_phase == Phase.Cancel)
            {
                opacity *= 1 - Mathf.SmoothStep(0,0.18f,_elapsed);
                if (_elapsed >= 0.18f) Finish();
            }
        }
        FollowPet();
        _picture.Modulate = new Color(1,1,1,opacity);
    }

    private float Travel(Vector3 start, Vector3 goal)
    {
        bool room = HouseEntry.IsRoom(_destination.Place);
        float t = Mathf.Min(1,_elapsed/(room ? 0.48f : Duration));
        float step = Mathf.SmoothStep(0.13f,0.78f,t);
        float bob = Mathf.Sin(step*Mathf.Pi);
        var bend = new Vector3(0,3.8f,6);
        if (!room && Mathf.Sign(start.X) != Mathf.Sign(goal.X))
            bend.Z = 11 - (start.Z + goal.Z)/2;
        _pet.Position = start.Lerp(goal,step) + bend*bob;
        _pet.Scale = Vector3.One * _petSize * (1 + 0.15f*Mathf.Sin(Mathf.Pi*Mathf.Min(t*5,1)));
        float zoom = Mathf.SmoothStep(0.12f,1,t);
        var focus = room ? new Vector3(0,7,-2.7f) : _destination.Spring ? Pond : Center(_destination.Place);
        _lens.Position = _wide + (focus - Vector3.Up*4.5f)*zoom;
        _lens.Size = Mathf.Lerp(_extent,room ? 18.8f : 10.6f,zoom);
        return room ? EnterHouse() : EnterOutdoors(t);
    }

    private float EnterHouse()
    {
        if (_elapsed >= 0.30f && _trip != 0)
        {
            _world.ProcessMode = _previous;
            _world.House.ApproachFromMap(_destination.Place, _trip);
            _trip = 0;
        }
        // Keep the map opaque until the new viewport has drawn the facade.
        if (_elapsed >= 0.49f) Finish(keepHouse:true);
        return 1 - Mathf.SmoothStep(0.36f,0.49f,_elapsed);
    }

    private float EnterOutdoors(float t)
    {
        if (t >= 0.72f && _trip != 0)
        {
            _world.ProcessMode = _previous;
            _world.Travel.Arrive(_trip);
            _trip = 0;
            _world.ProcessMode = ProcessModeEnum.Disabled;
        }
        if (t == 1) Finish();
        return 1 - Mathf.SmoothStep(0.76f,1,t);
    }

    private void Finish(bool keepHouse = false)
    {
        _phase = Phase.Closed;
        if (_item != null)
        {
            _item.QueueFree();
            _item = null;
        }
        _picture.QueueRedraw();
        _wave.Stop();
        Hide();
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        if (!keepHouse) _world.ProcessMode = _previous;
        ProcessMode = ProcessModeEnum.Inherit;
    }
}
