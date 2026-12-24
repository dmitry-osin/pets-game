using Godot;
using Pets.Rules;

namespace Pets;

// The one can is independent of the scrolling rail and of the map miniature.
public partial class CanView : Node3D
{
    internal CanHome Home { get; } = new();
    public int Portions => Home.State.Portions;
    public bool Docked => Home.State.Docked;
    public bool Selected => Home.State.Selected;
    internal bool Parked => Home.AtBankFromSide;
    internal bool Dragging { get; private set; }
    internal Target Target => new(TargetKind.Object, GetInstanceId());
    internal Node3D Model { get; private set; } = null!;
    private SpringView _spring = null!;
    private WorldStage World => _spring.World;
    private readonly MeshInstance3D[] _drops = new MeshInstance3D[4];
    private readonly Node3D[] _shine = new Node3D[4];
    private Node3D _water = null!;
    private MeshInstance3D _ring = null!;
    private Vector3 _rest;
    private bool _fromDock;
    private const float PourSeconds = 1.8f;
    private const float TiltSeconds = .54f;
    private const float ReturnSeconds = .54f;
    private float _age, _look, _pour;
    private Vector3 _goal, _soil, _pourStart;
    private float _startAngle;
    private readonly MeshInstance3D[] _spray = new MeshInstance3D[12];
    private LeafGaze? _gaze;

    // Watering confirms one portion. The caller owns the joint plant + can save.
    public bool Spend()
    {
        if (!Home.Spend()) return false;
        AfterSpend();
        if (Portions == 0 && _gaze == null) Park();
        return true;
    }

    private int _plant;
    internal void Pour(Vector3 soil, Vector3 goal,int plant)
    {
        _plant=plant;
        AfterSpend();
        // The spend is immediate, but even the last pour must finish on screen.
        Show();
        _soil = soil;
        // A new plant can be selected before the previous pour has finished.
        _pourStart = Position + Model.Position;
        _startAngle = Model.Rotation.Z;
        _goal = goal + new Vector3(1.13f,1.42f,.78f);
        _ring.Hide();
        _pour = PourSeconds;
        if (_gaze != null) _look = PourSeconds + ReturnSeconds;
    }

    private void AfterSpend()
    {
        Fill(Portions);
        if (Portions == 0)
        {
            Dragging = false;
            _ring.Hide();
            if (Home.State.Invite)
            {
                _look = 1.24f;
                _gaze = World.Pet.GetNode<LeafGaze>("Gaze");
                _rest = Position;
            }
        }
    }

    public override void _EnterTree() => GetViewport().SizeChanged += RefitBank;
    public override void _ExitTree() => GetViewport().SizeChanged -= RefitBank;

    public override void _Ready()
    {
        _spring = GetParent<SpringView>();
        Model = GetNode<Node3D>("Model");
        _water = Model.GetNode<Node3D>("Water");
        TintGauge(Model);
        for (int i = 0; i < 4; i++)
        {
            _drops[i] = Model.GetNode<MeshInstance3D>($"Drop{i}");
            _shine[i] = Model.GetNode<Node3D>($"Shine{i}");
        }
        _ring = SpringView.Ring(this, .65f, "ffca42");
        var drop = new SphereMesh { Radius = .042f, Height = .136f, RadialSegments = 8, Rings = 4,
            Material = new StandardMaterial3D { AlbedoColor = new("5bceff"), EmissionEnabled = true, Emission = new("128aca") } };
        for (int i=0; i<_spray.Length; i++)
        {
            _spray[i] = new MeshInstance3D { Mesh = drop, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(_spray[i]);
        }
    }

    private void RefitBank()
    {
        if (Visible && Parked && _pour == 0 && _gaze == null) Park();
    }

    internal static void TintGauge(Node3D model)
    {
        // Treat the water gauge as a small icon even in the blue shadow of the spring.
        var blue = new StandardMaterial3D { AlbedoColor = new("1068cb"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        for (int i=0; i<4; i++)
            model.GetNode<MeshInstance3D>($"Drop{i}").MaterialOverride = blue;
    }

    public void Fill(int portions)
    {
        for (int i = 0; i < 4; i++)
        {
            _drops[i].Transparency = i < portions ? 0 : .82f;
            _shine[i].Visible = i < portions;
        }
        ShowLevel((double)portions / WaterFill.Capacity);
    }

    internal void ShowLevel(double level) => SetLevel(_water,level);

    internal static void SetLevel(Node3D water, double level)
    {
        water.Visible = level > 0;
        water.Scale = Vector3.One * (.53f + .44f * (float)level);
        water.Position = Vector3.Up * (.653f + .037f * (float)level);
    }

    internal void Arrive(RoutePoint point)
    {
        EndLook();
        _pour = 0;
        Model.Transform = Transform3D.Identity;
        foreach (var drop in _spray) drop.Hide();
        var site = CanHome.SiteOf(point);
        var state = Home.Visit(site, true);
        Visible = site != GardenSite.Outside && (state.Site == site || Parked);
        Dragging = false;
        if (!Visible) return;
        Fill(Portions);
        if (Parked)
        {
            Park();
            return;
        }
        float side = site == GardenSite.Pots ? 1 : -1;
        var spot = state.Position is { } p ? new Vector3(p.X, 0, p.Z) :
            new Vector3(2.42f * side, 0, 1.28f);
        _rest = Docked ? _spring.Dock : World.Active.Area.NearestFree(spot, .52f);
        Position = _rest;
        Refresh();
    }

    // At the edge of the screen show the can on the visible bank. Blend back
    // to its actual resting spot while the camera approaches the water.
    private Vector3 BankSpot
    {
        get
        {
            var origin = _spring.GlobalPosition;
            // In narrow views the page buttons and the hit ellipse take up more of the bank.
            var size = GetViewport().GetVisibleRect().Size;
            float narrow = size.Y > 0 ? Mathf.InverseLerp(16f / 9, 16f / 10, size.Aspect()) : 0;
            float inset = 2.6f + .72f * Mathf.Clamp(narrow, 0, 1);
            var side = new Vector3(-Mathf.Sign(origin.X) * inset, 0, 3.18f);
            var center = Home.State.Position is { } p ? new Vector3(p.X, 0, p.Z) : new Vector3(-2.42f, 0, 1.28f);
            var rest = Docked ? _spring.Dock : origin + center + Vector3.Back * 3.05f;
            return rest.Lerp(origin + side, Mathf.SmoothStep(0, 8, Mathf.Abs(origin.X)));
        }
    }

    private void Park()
    {
        _rest = Position = BankSpot;
        _ring.Hide();
    }

    internal void BringToPlant()
    {
        var pet = World.Pet.GlobalPosition;
        var spot = pet + new Vector3(pet.X > 0 ? -1.65f : 1.65f, 0, .86f);
        var point = World.Active.Area.NearestFree(spot, .53f);
        if (Home.BringToPots(new(point.X, point.Z))) Arrive(World.Travel.State.Origin);
    }

    internal void Follow(Vector3? hand = null)
    {
        if (!Visible) return;
        Position = hand ?? World.Pet.GlobalPosition + new Vector3(1, .52f, .72f);
    }

    internal void Select(bool on)
    {
        if (Dragging && _fromDock && !World.Travel.InTransit) Home.Dock(true);
        Dragging = false;
        Home.Select(on);
        Refresh();
    }

    private void Refresh()
    {
        _ring.Visible = Selected && _pour<=0;
        if (!Dragging) Position = _rest + Vector3.Up * (Selected ? .12f : 0);
    }

    internal void Drag(Vector2 at)
    {
        if (!Dragging)
        {
            _fromDock = Docked;
            if (Docked) _spring.Remove();
            Home.Select(true);
            Dragging = true;
            Refresh();
        }
        Follow(World.Camera.ProjectPosition(at, 9.4f) - Vector3.Up*.34f);
    }

    internal void Drop(Vector2 at)
    {
        if (_spring.AtDock(at)) { _spring.Install(InputMethod.Drag); return; }
        var camera = World.Camera;
        if(_spring.Open && at.DistanceTo(camera.UnprojectPosition(_spring.Dock))<GetViewport().GetVisibleRect().Size.Y*.18f)
            World.MissedLesson?.Invoke("H05");
        var hit = new Plane(Vector3.Up, 0).IntersectsRay(camera.ProjectRayOrigin(at), camera.ProjectRayNormal(at));
        if (hit is { } point) Place(point);
        else Select(false);
    }

    internal void Place(Vector3 point)
    {
        if (Docked) _spring.Remove();
        _rest = World.Active.Area.NearestFree(point, .53f);
        _fromDock = false;
        Home.Place(new(_rest.X, _rest.Z));
        Select(false);
        World.Audio.PlayAt("land", Position);
        _spring.Publish();
    }

    internal bool Hit(Vector2 at)
    {
        if (!Visible || _look > 0 || Parked && _pour > 0) return false;
        var pos = Position + Vector3.Up*.36f;
        var offset = at - World.Camera.UnprojectPosition(pos);
        return (offset / (new Vector2(.078f,.058f) * GetViewport().GetVisibleRect().Size.Y)).LengthSquared() <= 1;
    }

    private void EndLook()
    {
        if (_gaze == null) return;
        _gaze.HomeGlance = Vector2.Zero;
        _gaze = null;
        _look = 0;
    }

    private void AnimatePour(float dt)
    {
        const float dropSeconds = .42f;
        float previous = PourSeconds - _pour;
        _pour = Mathf.Max(0, _pour - dt);
        float elapsed = PourSeconds - _pour;
        float tilt = Mathf.SmoothStep(0, TiltSeconds, Mathf.Min(elapsed, _pour));
        bool approaching = elapsed < TiltSeconds;
        Model.Rotation = Vector3.Back * Mathf.Lerp(approaching ? _startAngle : 0, 1.04f, tilt);
        Model.Position = (approaching ? _pourStart : Position).Lerp(_goal, tilt) - Position;

        var spout = Model.Transform * new Vector3(-.84f,.75f,0);
        for (int i=0; i<_spray.Length; i++)
        {
            _spray[i].Visible = tilt>.83f;
            float f = (elapsed/dropSeconds+i*.29f)%1;
            _spray[i].Position = spout + new Vector3((i%3-1)*.29f*f,-1.34f*f*f,(i%4)*.045f);
        }
        if (previous < TiltSeconds && elapsed >= TiltSeconds)
            World.Audio.PlayAt("pots/soil",_soil);
        if (_pour > 0) return;
        World.ReportResult?.Invoke(28,_plant);
        _ring.Visible = Selected;
        if (Portions==0 && _gaze==null) Park();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _age += (float)delta;
        if (_pour>0) AnimatePour((float)delta);
        if (_gaze != null)
        {
            _look -= (float)delta;
            float t = Mathf.SmoothStep(0,.52f,ReturnSeconds-_look);
            _gaze.HomeGlance = _gaze.Track(_rest + Vector3.Up*.53f);
            Position = _rest.Lerp(BankSpot,t) + Vector3.Up * (.8f * Mathf.Sin(Mathf.Pi*t));
            if (_look <= 0 || World.Travel.InTransit || World.Pointer.CapturedId != 0)
            {
                EndLook();
                Park();
            }
            return;
        }
        if (Selected) _ring.Scale = Vector3.One * (1 + Mathf.Sin(_age*5)*.045f);
        if (!World.Travel.Moving) return;
        if (Home.State.Site == GardenSite.Spring && (Parked || Portions == 0) && _pour == 0) Park();
        else if (Portions > 0 && !(Selected && World.Pointer.Pages?.HoldingInTransit == true))
            Follow();
    }
}
