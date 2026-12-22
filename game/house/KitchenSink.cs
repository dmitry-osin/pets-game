using Godot;
using Pets.Rules;

namespace Pets;

public partial class KitchenSink : Node3D
{
    private readonly KitchenTap _tap = new();
    private WorldStage _world = null!;
    private CupView _cup = null!;
    private Node3D _leaf = null!, _press = null!, _dock = null!, _spout = null!;
    private MeshInstance3D _stream = null!, _halo = null!;
    private readonly MeshInstance3D[] _drops = new MeshInstance3D[9];
    private float _age, _highlight, _splash;

    public bool Docked => _tap.Docked;
    internal Vector3 Spout => _spout.GlobalPosition;
    public bool Running => _tap.Running;
    internal double Level => _tap.Level;
    internal Vector3 Seat => ToLocal(_dock.GlobalPosition);
    internal event System.Action? Changed;

    public override void _Ready()
    {
        _world = GetParent<LocationView>().Stage;
        _cup = GetNode<CupView>("../Cup");
        var flower = GetNode<Node3D>("../Furniture/Daisy");
        _leaf = flower.GetNode<Node3D>("TapLeaf");
        _press = _leaf.GetNode<Node3D>("Press");
        _dock = flower.GetNode<Node3D>("Dock");
        _spout = flower.GetNode<Node3D>("Spout");
        var blue = new StandardMaterial3D
        {
            AlbedoColor = new("65dbff"), Roughness = 0.15f, Metallic = 0.18f,
            EmissionEnabled = true, Emission = new("1482aa"), EmissionEnergyMultiplier = .48f
        };
        _stream = Add(new CylinderMesh { TopRadius = .046f, BottomRadius = .068f, Height = 1, Material = blue });
        var bead = new SphereMesh { Radius = .042f, Height = .09f, RadialSegments = 12, Rings = 6, Material = blue };
        for (int i = 0; i < _drops.Length; i++) _drops[i] = Add(bead);
        _halo = Add(new TorusMesh
        {
            InnerRadius = .37f, OuterRadius = .405f,
            Material = new StandardMaterial3D { AlbedoColor = new("ceff85"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }
        });
    }

    private MeshInstance3D Add(Mesh mesh)
    {
        var item = new MeshInstance3D { Mesh = mesh, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(item);
        return item;
    }

    internal bool Covers(Rect2 rect)
    {
        var safe = rect.Grow(GetViewport().GetVisibleRect().Size.Y*.05f);
        var camera = _world.Camera;
        return safe.HasPoint(camera.UnprojectPosition(_cup.Model.GlobalPosition))
            || safe.HasPoint(camera.UnprojectPosition(_press.GlobalPosition))
            || safe.HasPoint(camera.UnprojectPosition(_dock.GlobalPosition))
            || safe.Grow(rect.Size.X*.38f).HasPoint(camera.UnprojectPosition(
                _world.KitchenFood.Basket.GlobalPosition + Vector3.Up*.72f));
    }

    internal void Highlight() => _highlight = 4;
    internal void Install(bool restore)
    {
        _tap.Dock(_world.Water.Remaining);
        if (restore) return;
        _world.Audio.PlayAt("kitchen/cup", _dock.GlobalPosition);
        Highlight();
        Changed?.Invoke();
    }

    internal void RemoveCup()
    {
        if (Docked) Stop(StopKind.Removed);
    }

    internal void Stop(StopKind reason)
    {
        bool installed = Docked;
        int filled = _tap.Stop(reason);
        if (installed) _world.Water.Fill(filled);
        if (reason == StopKind.Leave)
        {
            _highlight = _splash = 0;
            DrawWater();
        }
    }

    internal void Toggle(bool manual)
    {
        if (Running)
        {
            Stop(manual ? StopKind.Manual : StopKind.Leave);
            Changed?.Invoke();
        }
        else if (manual)
        {
            _tap.Open();
            _highlight = 0;
            if (Running) _world.Soundscape.Interface("ui/touch");
        }
    }

    internal bool Advance(double seconds)
    {
        if (!Running) return false;
        int filled = _tap.Advance(seconds);
        if (!Docked || filled == _world.Water.Remaining) return false;
        _world.Water.Fill(filled);
        if (!Running) _world.Audio.PlayAt("refill", _dock.GlobalPosition);
        return true;
    }

    private bool Near(Vector2 point, Node3D node, float radius) =>
        point.DistanceTo(_world.Camera.UnprojectPosition(node.GlobalPosition)) <=
        GetViewport().GetVisibleRect().Size.Y * radius;

    internal bool AtDock(Vector2 point) => Near(point, _dock, .083f);

    internal Target? Pick(Vector2 point)
    {
        if (Near(point, _press, .049f)) return new(TargetKind.Decoration, _press.GetInstanceId());
        if (!Docked && AtDock(point) && (_cup.Choosing || Running))
            return new(TargetKind.Decoration, _dock.GetInstanceId());
        if (Running && Near(point, _spout, .05f)) return new(TargetKind.Decoration, _spout.GetInstanceId());
        return null;
    }

    internal bool Owns(ulong id) => id==_press.GetInstanceId() || id==_dock.GetInstanceId() || id==_spout.GetInstanceId();

    internal bool Click(ulong id)
    {
        if (id == _press.GetInstanceId()) Toggle(true);
        else if (id == _dock.GetInstanceId() && _cup.Choosing) _cup.Dock();
        else if (id == _dock.GetInstanceId() || id == _spout.GetInstanceId()) Splash();
        else return false;
        return true;
    }

    internal void Splash()
    {
        if (!Running || _splash > .24f) return;
        _tap.Splash();
        _splash = .58f;
        _cup.Splash();
        _world.Audio.PlayAt("slosh", _dock.GlobalPosition);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        _splash = Mathf.Max(0, _splash - dt);
        _highlight = Mathf.Max(0, _highlight - dt);
        DrawWater();
    }

    private void DrawWater()
    {
        bool aim = _cup.Choosing && !Docked && !_cup.Serving;
        _halo.Visible = aim || _highlight > 0;
        _halo.Position = aim ? Seat - Vector3.Up*.17f : ToLocal(_press.GlobalPosition);
        _halo.Rotation = new(aim ? 0 : 1.05f,0,0);
        _halo.Scale = Vector3.One*(1+.07f*Mathf.Sin(6*_age));
        _leaf.Rotation = new(0,0,(Running ? -.29f : 0) + Mathf.Sin(_age*3)*(_highlight > 0 ? .13f : .03f));
        _stream.Visible = Running;
        var start = ToLocal(_spout.GlobalPosition);
        var end = Seat + Vector3.Up*(Docked ? .14f : -.21f);
        _stream.Position = (start + end)/2;
        _stream.Scale = new(1, start.Y-end.Y, 1);
        for (int i = 0; i < _drops.Length; i++)
        {
            var drop = _drops[i];
            drop.Visible = Running || _splash > 0;
            if (!drop.Visible) continue;
            float t = (_age*2.7f + .27f*i)%1;
            float radius = (_splash > 0 ? .95f : .23f)*t;
            drop.Position = end + new Vector3(Mathf.Cos(i*4)*radius,
                t*(1-t)*(_splash > 0 ? 2 : .49f), Mathf.Sin(i*4)*radius);
            drop.Scale = Vector3.One*(1.05f-t);
        }
    }
}
