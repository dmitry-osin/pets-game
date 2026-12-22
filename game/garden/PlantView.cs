using Godot;
using Pets.Rules;

namespace Pets;

public partial class PlantView : Node3D
{
    private Node3D _model = null!, _shoot = null!;
    private GrowthPose[] _poses = [];
    private readonly bool[] _growing = new bool[5];
    private PotState _state;
    private float _from, _to, _spring, _sowing;
    private bool _refresh;
    private MeshInstance3D? _drop;
    private readonly MeshInstance3D[] _particles = new MeshInstance3D[12];

    internal void Present(PotState state, WaterResult water, int pickedSlot)
    {
        if (_state.Kind != state.Kind)
        {
            Clear();
            if (state.Kind is { } kind) LoadVariety(kind,state.Slots.Length);
        }
        if (state.Kind == null) { _state = state; return; }
        bool watering = water != WaterResult.None;
        if (watering || _state.Kind != state.Kind) _refresh = water == WaterResult.Refresh;
        if (watering) { _from = _to; _sowing = 0; }
        _to = state.Slots[0] switch { GrowthStage.Sprout => 0, GrowthStage.Young => .57f, _ => 1 };
        if (!watering && _state.Kind != state.Kind) _from = _to;
        for (int i=0; i<_poses.Length; i++)
        {
            var stage = state.Slots[i];
            bool change = _state.Kind != state.Kind || _state.Slots[i] != stage;
            if (watering || change) _growing[i] = watering && change;
            bool picked = i == pickedSlot;
            if (picked) _spring = .72f;
            _poses[i].Play(stage,picked);
        }
        _state = state;
    }

    private void Clear()
    {
        foreach (var pose in _poses) pose.Clear();
        _poses = [];
        if (_state.Kind.HasValue) _model.Free();
        _spring = 0;
    }

    private void LoadVariety(FruitKind kind,int count)
    {
        _model = FruitLibrary.Plant(kind).Instantiate<Node3D>();
        _model.Name = "Variety";
        AddChild(_model);
        _model.GetNode<Node3D>("Bud").Hide();
        _model.GetNode<Node3D>("Blossom").Hide();
        _shoot = _model.GetNode<Node3D>("Shoot");
        _poses = new GrowthPose[count];
        for (int i=0;i<count;i++) _poses[i] = new GrowthPose(this,_model,kind,i);
    }

    internal bool Animating => _spring>0 || _sowing>0;

    internal void Sow()
    {
        _sowing = .72f;
        _refresh = false;
    }

    internal void Sample(float t,float dt)
    {
        if (!_state.Kind.HasValue) return;
        _spring = Mathf.Max(0,_spring-dt);
        float unfold = Mathf.SmoothStep(.04f,.69f,t);
        float canopy = Mathf.Lerp(_from,_to,unfold);
        float pulse = Mathf.Sin(t*Mathf.Pi);
        if (_refresh) canopy *= 1+.065f*pulse;
        _model.Scale = Vector3.One*Mathf.Max(.001f,canopy);
        _shoot.Visible = canopy<.52f;
        if (_shoot.Visible)
            _shoot.Scale = Vector3.One*((1-Mathf.SmoothStep(.24f,.52f,canopy))/_model.Scale.X);
        for (int i=0;i<_poses.Length;i++)
            _poses[i].Sample(_growing[i] ? t : 1,canopy,Position,dt);
        if (_sowing>0)
        {
            _sowing = Mathf.Max(0,_sowing-dt);
            t = 1-_sowing/.72f;
            pulse = Mathf.Sin(t*Mathf.Pi);
        }
        Particles(t,pulse);
    }

    private void Particles(float t,float pulse)
    {
        if (_particles[0] == null)
        {
            if (t>=1) return;
            var glint = new SphereMesh { Radius=.042f,Height=.15f,RadialSegments=8,Rings=4,
                Material=new StandardMaterial3D { AlbedoColor=new("fffbbb"),EmissionEnabled=true,
                    Emission=new("ffbc35"),EmissionEnergyMultiplier=1.6f } };
            var drop = new SphereMesh { Radius=.05f,Height=.14f,RadialSegments=8,Rings=4,
                Material=new StandardMaterial3D { AlbedoColor=new("4cd6ff"), Roughness=.18f } };
            for (int i=0;i<_particles.Length;i++)
            {
                _particles[i] = new MeshInstance3D { Mesh=i%3==0 ? drop : glint,
                    CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
                _particles[i].Name = i==1 ? "Spark" : "Particle"+i;
                AddChild(_particles[i]);
            }
        }
        for (int i=0;i<_particles.Length;i++)
        {
            var p = _particles[i];
            p.Visible = t<1 && (_sowing>0 ? i%3!=0 : !_refresh || i%3==0);
            if (!p.Visible) continue;
            float phase = (t*1.6f+i*.381f)%1;
            float arc = Mathf.Sin(i*2.4f);
            p.Position = i%3==0 ? new(arc*(.43f+phase*.55f),1.46f-phase*phase*1.58f,.73f)
                : new(arc*(.71f+.22f*phase),.05f+1.79f*phase,.38f+.25f*Mathf.Cos(i*4));
            p.Scale = Vector3.One * Mathf.Max(.001f,pulse*(.74f+.54f*Mathf.Sin(22*t+i)));
        }
    }

    internal Vector3 Watch(float t, LeafGaze gaze)
    {
        var top = GlobalPosition + Vector3.Up*(.56f + t);
        if (!_refresh || t<.14f || t>=.61f)
        {
            if (_drop is { Visible: true })
            {
                _drop.Hide();
                gaze.Splash();
            }
            return top;
        }
        if (_drop == null)
        {
            _drop = new MeshInstance3D { Name = "NoseDrop", Mesh = _particles[0].Mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(_drop);
        }
        float f = (t-.14f)/.47f;
        _drop.Show();
        _drop.Scale = Vector3.One*(1.1f+.52f*Mathf.Sin(Mathf.Pi*f));
        _drop.GlobalPosition = top.Lerp(gaze.Nose,f) + Vector3.Up*(5.6f*f*(1-f));
        return _drop.GlobalPosition;
    }

    internal void StopWatching() => _drop?.Hide();

    internal Vector3? RipePoint(int slot) => (uint)slot<_poses.Length && _poses[slot].Pickable
        ? _poses[slot].Fruit.GlobalPosition : null;

    internal int FruitAt(Camera3D camera,Vector2 at, ref float best)
    {
        int found = -1;
        for (int i=0;i<_poses.Length;i++)
        {
            var pose = _poses[i];
            if (!pose.Pickable) continue;
            var p = pose.Fruit.GlobalPosition;
            var center = camera.UnprojectPosition(p);
            float radius = camera.UnprojectPosition(p+camera.GlobalBasis.X*pose.Radius).DistanceTo(center);
            float distance = center.DistanceTo(at);
            if (distance > Mathf.Max(radius,GetViewport().GetVisibleRect().Size.Y*.036f) || distance >= best) continue;
            found = i;
            best = distance;
        }
        return found;
    }

    internal void SendHarvest(Node3D basket)
    {
        foreach (var pose in _poses)
        {
            var fruit = pose.Fruit;
            if (!fruit.Visible) continue;
            var copy = FruitLibrary.Create(fruit.Kind);
            GetParent().AddChild(copy);
            copy.Transform = fruit.Transform;
            var start = copy.Position;
            var scale = copy.Scale;
            var end = GetParent<Node3D>().ToLocal(basket.GlobalPosition + Vector3.Up*.65f);
            var fly = copy.CreateTween();
            fly.TweenMethod(Callable.From<float>(t => {
                copy.Position = start.Lerp(end,t) + Vector3.Up*(4*t*(1-t));
                copy.Scale = scale*(1-.82f*t*t);
            }),0f,1f,.73);
            fly.TweenCallback(Callable.From(copy.QueueFree));
        }
    }
}
