using Godot;
using Pets.Rules;

namespace Pets;

public partial class SpringView : Node3D
{
    internal WorldStage World { get; private set; } = null!;
    internal CanView Can { get; private set; } = null!;
    internal event System.Action? Changed;
    private readonly WaterFill _fill = new();
    private Node3D _foam = null!, _pond = null!, _dock = null!;
    private MeshInstance3D _leaf = null!;
    private readonly StandardMaterial3D _tapGuide = new()
    {
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new("afff68")
    };
    private readonly Node3D[] _lilies = new Node3D[3];
    private readonly MeshInstance3D[] _jets = new MeshInstance3D[12];
    private readonly MeshInstance3D[] _foamDrops = new MeshInstance3D[18];
    private readonly Node3D[] _paths = new Node3D[2];
    private MeshInstance3D _ring = null!;
    private OmniLight3D _arrival = null!;
    private Vector3 _flow;
    private float _age, _bend;
    private readonly MeshInstance3D[] _sparks = new MeshInstance3D[12];
    private bool _diverted;
    public bool Running => _diverted || _fill.Flowing;
    internal Vector3 TapPoint => _leaf.GlobalPosition;
    internal Vector3 ExitPoint(Location side) => ToGlobal(new(side==Location.Pots ? -3.82f : 3.82f,0,3.8f));
    internal Vector3 Dock => _dock.GlobalPosition;
    internal PondLife Life { get; private set; } = null!;
    internal Vector3 StreamEnd { get; private set; }
    internal bool Open => World.Travel.AtSpring && !World.Travel.InTransit;
    private Location Side => World.Travel.Current;

    public override void _Ready()
    {
        World = GetParent().GetParent<WorldStage>();
        Can = GetNode<CanView>("Can");
        var bank = GetNode<Node3D>("Bank");
        _leaf = bank.GetNode<MeshInstance3D>("TapLeaf");
        _foam = bank.GetNode<Node3D>("Foam");
        _pond = bank.GetNode<Node3D>("Pond");
        _dock = bank.GetNode<Node3D>("Dock");
        _flow = bank.GetNode<Node3D>("Flow").Position;
        _paths[0] = bank.GetNode<Node3D>("LeftPath");
        _paths[1] = bank.GetNode<Node3D>("RightPath");
        for (int i = 0; i < 3; i++) _lilies[i] = bank.GetNode<Node3D>($"Lily{i}");
        Life = GetNode<PondLife>("Life");
        Life.Bind(this,_lilies);
        _ring = Ring(this, .52f, "afff68");
        _ring.Name = "DockGuide";
        _ring.Position = _dock.Position + Vector3.Up*.06f;
        var star = new SphereMesh { Radius = .055f, Height = .14f, RadialSegments = 8, Rings = 4,
            Material = new StandardMaterial3D { AlbedoColor = new("ffe569"), EmissionEnabled = true,
                Emission = new("ffb735"), EmissionEnergyMultiplier = 1.8f } };
        for (int i = 0; i < _sparks.Length; i++)
        {
            _sparks[i] = AddMesh(this,star);
            _sparks[i].Hide();
        }
        _arrival = new OmniLight3D { LightColor = new("ffe064"), OmniRange = 2.45f, LightEnergy = 1.8f };
        AddChild(_arrival);
        var water = new StandardMaterial3D { AlbedoColor = new("63daff"), Roughness = .14f,
            EmissionEnabled = true, Emission = new("156ea3"), EmissionEnergyMultiplier = .65f };
        var flow = new CylinderMesh { TopRadius = .055f, BottomRadius = .063f, Height = 1, RadialSegments = 12, Material = water };
        var drop = new SphereMesh { Radius = .042f, Height = .114f, RadialSegments = 8, Rings = 4,
            Material = new StandardMaterial3D { AlbedoColor = new("d6ffff") } };
        for (int i = 0; i < _jets.Length; i++) _jets[i] = AddMesh(this, flow);
        for (int i = 0; i < _foamDrops.Length; i++) _foamDrops[i] = AddMesh(this, drop);
        var pool = (MeshInstance3D)_pond;
        pool.Transparency = .34f;
        foreach (int side in new[] {-1,1})
        {
            ToySets.Prop(bank,"tree",new(side*3.1f,0,-4),1.25f);
            ToySets.Prop(bank,"bush",new(side*3.6f,0,-1.05f),1.6f);
            ToySets.Prop(bank,"flower",new(side*3.45f,0,1.3f),1.2f);
        }
    }

    private static MeshInstance3D AddMesh(Node3D owner, Mesh mesh)
    {
        var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        owner.AddChild(node);
        return node;
    }

    internal static MeshInstance3D Ring(Node3D owner, float r, string color)
    {
        var node = AddMesh(owner,new TorusMesh { InnerRadius = r-.029f, OuterRadius = r+.029f,
            Material = new StandardMaterial3D { AlbedoColor = new(color), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } });
        node.Hide();
        return node;
    }

    internal void Trail(Vector3 start, float age)
    {
        for (int i = 0; i < _sparks.Length; i++)
        {
            float t = (age*.62f + i/(float)_sparks.Length)%1;
            var dot = _sparks[i];
            dot.Show();
            dot.GlobalPosition = start.Lerp(GlobalPosition + Vector3.Up,t)
                + Vector3.Up * (.8f*Mathf.Sin(t*Mathf.Pi) + .13f*Mathf.Sin(i*17+age*7));
            dot.Scale = Vector3.One * (.82f+.5f*Mathf.Sin(i*9+age*8));
        }
    }

    internal void ClearTrail()
    {
        foreach (var dot in _sparks) dot.Hide();
    }

    internal void Publish() => Changed?.Invoke();

    internal void Leave()
    {
        Life.Leave();
        _diverted = false;
        _fill.Stop(StopKind.Leave);
        _ring.Hide();
        _leaf.MaterialOverlay = null;
    }

    internal void Arrive(RoutePoint point)
    {
        Can.Arrive(point);
        _arrival.Visible = point.Spring;
        _arrival.Position = new(point.Place == Location.Pots ? -3.64f : 3.64f, .83f, 3.8f);
    }

    internal void Install(InputMethod method=InputMethod.Click)
    {
        if (!Open || !Can.Visible) return;
        Can.Home.Dock(true);
        World.Learned?.Invoke("H05",method);
        if (_diverted)
        {
            _diverted = false;
            _fill.Start(Vessel.WateringCan, Can.Portions);
            if(Running) World.Learned?.Invoke("H06",InputMethod.Click);
        }
        Can.Arrive(World.Travel.State.Origin);
        World.Audio.PlayAt("land", Dock);
        Publish();
    }

    internal void Remove()
    {
        _fill.Stop(StopKind.Removed);
        Can.Fill(Can.Portions);
        Can.Home.Dock(false);
    }

    private void Toggle()
    {
        World.Audio.PlayAt("dew", _leaf.GlobalPosition);
        if (!Can.Docked)
        {
            _diverted = !_diverted;
            return;
        }
        if (_fill.Finishing) return;
        if (Running)
        {
            _fill.Stop(StopKind.Manual);
            Apply();
        }
        else
        {
            Can.Select(false);
            _fill.Start(Vessel.WateringCan, Can.Portions);
            if (Running)
            {
                World.Learned?.Invoke("H06",InputMethod.Click);
                World.Audio.PlayAt("fill", _leaf.GlobalPosition);
            }
        }
    }

    internal void Advance(double seconds)
    {
        if (Visible) Life.Advance((float)seconds);
        if (!Open || !_fill.Flowing) return;
        _fill.Advance(seconds);
        Apply();
        Can.ShowLevel(_fill.Level);
    }

    private void Apply()
    {
        if (_fill.Filled == Can.Portions) return;
        Can.Home.Fill(_fill.Filled);
        Can.Fill(Can.Portions);
        World.Audio.PlayAt("spark", Dock);
        Publish();
    }

    private bool Near(Vector2 at, Vector3 pos, float w, float h)
    {
        var offset = at - World.Camera.UnprojectPosition(pos);
        return (offset / (new Vector2(w,h)*GetViewport().GetVisibleRect().Size.Y)).LengthSquared() <= 1;
    }

    internal bool AtDock(Vector2 at) => Open && Near(at, Dock + Vector3.Up*.18f,.102f,.078f);

    internal Vector3? StreamAt(Vector2 at)
    {
        if (Near(at,ToGlobal(new(-.64f,1.48f,0)),.047f,.084f)) return _foam.Position;
        foreach (var jet in _jets)
            if (Near(at,jet.GlobalPosition,.023f,.023f)) return StreamEnd;
        return null;
    }

    internal bool PondGesture(ulong id) => Open && id==_pond.GetInstanceId();

    internal Target? Pick(Vector2 at)
    {
        if (Side is not (Location.Pots or Location.Orchard)) return null;
        if (Can.Hit(at)) return Can.Parked ? new(TargetKind.Decoration,_pond.GetInstanceId()) : Can.Target;
        if (Open)
        {
            if (Near(at, _leaf.GlobalPosition,.081f,.056f)) return new(TargetKind.Decoration, _leaf.GetInstanceId());
            if (!Can.Selected && Life.Hit(at)) return new(TargetKind.Decoration,_pond.GetInstanceId());
            if (AtDock(at)) return new(TargetKind.Decoration, _dock.GetInstanceId());
            for (int i = 0; i < 2; i++)
                if (Near(at, ToGlobal(new(i==0 ? -3.82f : 3.82f,0,3.8f)),.155f,.068f))
                    return new(TargetKind.Decoration, _paths[i].GetInstanceId());
        }
        if (!Open && Near(at, ToGlobal(new(0,1.15f,0)),.226f,.156f))
            return new(TargetKind.Decoration, _pond.GetInstanceId());
        return null;
    }

    internal bool Owns(ulong id) => id == _pond.GetInstanceId() || id == _leaf.GetInstanceId()
        || id == _dock.GetInstanceId() || id == _paths[0].GetInstanceId() || id == _paths[1].GetInstanceId();

    internal void Click(ulong id)
    {
        if (!Open) World.Travel.ApproachSpring(World.Travel.FollowSpring ? TravelSource.Hint : TravelSource.Manual);
        else if (id == _leaf.GetInstanceId()) Toggle();
        else if (id == _dock.GetInstanceId() && Can.Selected) Install();
        else if (id == _paths[0].GetInstanceId()) World.Travel.TakePath(Location.Pots);
        else if (id == _paths[1].GetInstanceId()) World.Travel.TakePath(Location.Orchard);
        else World.Audio.PlayAt("spring/splash", _pond.GlobalPosition);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _paths[0].Visible = _paths[1].Visible = Open;
        _age += (float)delta;
        _foam.Scale = Vector3.One*(1 + .045f*Mathf.Sin(7*_age));
        bool refill = Open && Can.Portions < WaterFill.Capacity;
        float pulse = Mathf.Sin(_age*4);
        _ring.Visible = Open && !Can.Docked;
        _ring.Scale = Vector3.One*(1 + .052f*pulse);
        _ring.Transparency = Can.Selected || refill ? 0 : .54f;
        if (refill && Can.Docked && !Running)
        {
            _tapGuide.AlbedoColor = new Color("afff68", .46f + .22f*pulse);
            _leaf.MaterialOverlay ??= _tapGuide;
        }
        else if (_leaf.MaterialOverlay != null) _leaf.MaterialOverlay = null;
        _bend = Mathf.MoveToward(_bend, Running ? 1 : 0,(float)delta*6);
        _leaf.Rotation = new(.035f*Mathf.Sin(_age*2) + _bend*.14f,0,.03f*Mathf.Cos(_age*3));
        var end = new Vector3(.94f,.33f,.92f).Lerp(_dock.Position+Vector3.Up*(Can.Docked ? .68f : .03f),_bend);
        StreamEnd = end;
        var a = _flow;
        for (int i = 0; i < _jets.Length; i++)
        {
            float t = (i+1f)/_jets.Length;
            var b = _flow.Lerp(end,t) + Vector3.Up*(t*(1-t)*.52f);
            var axis = a-b;
            var scale = Vector3.One with { Y = axis.Length()+.021f };
            _jets[i].Transform = new(new Basis(new Quaternion(Vector3.Up, axis.Normalized())).ScaledLocal(scale), (a+b)*.5f);
            a=b;
        }
        for (int i = 0; i < _foamDrops.Length; i++)
        {
            float t = (_age * (i<12 ? 1.28f : 2.3f)+.271f*i)%1;
            _foamDrops[i].Position = i<12 ? new(-1.1f+i*.105f, 2.46f-t*t*2.08f, .205f) :
                end + new Vector3(.19f*Mathf.Cos(i*7)*t,.66f*t*(1-t),.17f*Mathf.Sin(i*7)*t);
        }
    }
}
