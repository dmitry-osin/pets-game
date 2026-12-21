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
    private float _age, _look;
    private LeafGaze? _gaze;

    // Watering confirms one portion. The caller owns the joint plant + can save.
    public bool Spend()
    {
        if (!Home.Spend()) return false;
        Fill(Portions);
        if (Portions == 0)
        {
            Dragging = false;
            _ring.Hide();
            Visible = Home.State.Invite;
            _look = Visible ? 1.24f : 0;
            if (Visible)
            {
                _gaze = World.Pet.GetNode<LeafGaze>("Gaze");
                _rest = Position;
            }
        }
        return true;
    }

    public override void _Ready()
    {
        _spring = GetParent<SpringView>();
        Model = GetNode<Node3D>("Model");
        _water = Model.GetNode<Node3D>("Water");
        for (int i = 0; i < 4; i++)
        {
            _drops[i] = Model.GetNode<MeshInstance3D>($"Drop{i}");
            _shine[i] = Model.GetNode<Node3D>($"Shine{i}");
        }
        _ring = SpringView.Ring(this, .65f, "ffca42");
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

    internal void ShowLevel(double level)
    {
        _water.Visible = level > 0;
        _water.Scale = Vector3.One * (.53f + .44f * (float)level);
        _water.Position = Vector3.Up * (.653f + .037f * (float)level);
    }

    internal void Arrive(RoutePoint point)
    {
        EndLook();
        var site = CanHome.SiteOf(point);
        var state = Home.Visit(site, true);
        Visible = site != GardenSite.Outside && state.Site == site;
        Dragging = false;
        if (!Visible) return;
        Fill(Portions);
        float side = site == GardenSite.Pots ? 1 : -1;
        var spot = state.Position is { } p ? new Vector3(p.X, 0, p.Z) :
            new Vector3(2.42f * side, 0, 1.28f);
        _rest = Docked ? _spring.Dock : World.Active.Area.NearestFree(spot, .52f);
        Position = _rest;
        Refresh();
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
        _ring.Visible = Selected;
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
        if (_spring.AtDock(at)) { _spring.Install(); return; }
        var camera = World.Camera;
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
        if (!Visible || _look > 0) return false;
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
        Scale = Vector3.One;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _age += (float)delta;
        if (_gaze != null)
        {
            _look -= (float)delta;
            float t = Mathf.SmoothStep(0,.52f,.54f-_look);
            _gaze.HomeGlance = _gaze.Track(_rest + Vector3.Up*.53f);
            Position = _rest.Lerp(_spring.GlobalPosition + Vector3.Up*.9f,t);
            Scale = Vector3.One * (1 - .93f*t);
            if (_look <= 0 || World.Travel.InTransit || World.Pointer.CapturedId != 0)
            {
                Hide();
                EndLook();
            }
            return;
        }
        if (Selected) _ring.Scale = Vector3.One * (1 + Mathf.Sin(_age*5)*.045f);
        if (World.Travel.Moving && Portions > 0 && !(Selected && World.Pointer.Pages?.HoldingInTransit == true))
            Follow();
    }
}
