using Godot;
using Pets.Rules;
using System.Collections.Immutable;

namespace Pets;

internal sealed class TreeCrown
{
    private const float Duration = 2.4f;
    private readonly Node3D _root;
    private readonly TreeKind _tree;
    private readonly TreeCrop[] _slots;
    private readonly MeshInstance3D _ring;
    private readonly MeshInstance3D[] _effects;
    private float _pour;
    internal BranchMotion Motion { get; }
    internal Vector3 Base => _root.GlobalPosition;

    internal TreeCrown(Node3D root, TreeKind tree)
    {
        _root = root;
        _tree = tree;
        var model = MapScenery.Model(root,tree==TreeKind.Apple ? "garden/apple_tree" : "garden/pear_tree",Vector3.Zero,1);
        model.GetNode<Node3D>("Blossom").Hide();
        model.GetNode<Node3D>("Bud").Hide();
        _slots = new TreeCrop[tree==TreeKind.Apple ? 8 : 6];
        for (int i=0;i<_slots.Length;i++) _slots[i] = new(root,model,tree,i);
        Motion = new(root,_slots);
        _effects = new MeshInstance3D[_slots.Length*3];
        _ring = SpringView.Ring(root,.85f,"c0ff64");
        _ring.Position = Vector3.Up*.085f;
    }

    internal void Render(ImmutableArray<double> times)
    {
        for (int i=0;i<_slots.Length;i++) _slots[i].Show(times[i]);
    }

    internal float Size(int slot) => _slots[slot].Size;
    internal Vector3 Center(int slot) => _slots[slot].Center;

    internal int FirstRipe()
    {
        for (int i=0;i<_slots.Length;i++)
            if (_slots[i].Ripe) return i;
        return -1;
    }

    internal int RipeSlots(System.Span<int> slots)
    {
        int n = 0;
        for (int i=0;i<_slots.Length;i++)
            if (_slots[i].Ripe) slots[n++] = i;
        return n;
    }

    internal void Pick(int slot) => _slots[slot].Pick(Orchard.Duration(_tree));

    internal void Water()
    {
        if (_effects[0] == null) CreateEffects();
        foreach (var crop in _slots) crop.StartPour();
        _pour = Duration;
    }

    internal void Advance(Orchard orchard, double seconds, bool selected)
    {
        Motion.Advance((float)seconds);
        if (_ring.Visible != selected) _ring.Visible = selected;
        float progress = 1;
        if (_pour>0)
        {
            _pour = Mathf.Max(0,_pour-(float)seconds);
            float t = 1-_pour/Duration;
            progress = Mathf.SmoothStep(.15f,.93f,t);
            Animate(t);
        }
        for (int i=0;i<_slots.Length;i++) _slots[i].Show(orchard.Remaining(_tree,i),progress);
    }

    private void CreateEffects()
    {
        var spark = new SphereMesh { Radius=.058f, Height=.20f, RadialSegments=8, Rings=4,
            Material=new StandardMaterial3D { AlbedoColor=new("fffbbb"), EmissionEnabled=true,
                Emission=new("ffae28"), EmissionEnergyMultiplier=1.6f } };
        var drop = new SphereMesh { Radius=.052f, Height=.15f, RadialSegments=8, Rings=4,
            Material=new StandardMaterial3D { AlbedoColor=new("75e8ff"), Roughness=.1f } };
        for (int i=0;i<_effects.Length;i++)
        {
            var particle = new MeshInstance3D { Name="Spray"+i, Mesh=i%3==2 ? drop : spark, Visible=false,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
            _root.AddChild(particle);
            _effects[i] = particle;
        }
    }

    private void Animate(float t)
    {
        for (int i=0;i<_effects.Length;i++)
        {
            Vector3 seat = _slots[i/3].Seat;
            bool drop = i%3==2;
            float f = drop ? (t-.61f-.02f*(i%5))/.28f : (t-.12f*(i%2)-.024f*(i%7))/.66f;
            var p = _effects[i];
            p.Visible = f>0 && f<1;
            if (!p.Visible) continue;
            var fork = new Vector3(.21f*Mathf.Sin(i+f*10),1.38f,.46f);
            p.Position = drop ? seat+new Vector3(.18f,.22f-f*f*.83f,.34f)
                : f<.4f ? new Vector3(0,.15f,.42f).Lerp(fork,f/.4f)
                : fork.Lerp(seat+Vector3.Back*.34f,(f-.4f)/.6f);
            p.Scale = Vector3.One*Mathf.Max(.01f,Mathf.Sin(f*Mathf.Pi)*(drop ? 1 : 1.15f+.4f*Mathf.Cos(31*f)));
        }
    }

    internal int FruitAt(Camera3D camera, Vector2 at, float radius)
    {
        int result = -1;
        for (int i=0;i<_slots.Length;i++)
        {
            if (!_slots[i].Ripe) continue;
            float d = camera.UnprojectPosition(_slots[i].Center).DistanceTo(at);
            if (d>=radius) continue;
            result = i;
            radius = d;
        }
        return result;
    }

    internal bool Covers(Camera3D camera, Rect2 area)
    {
        foreach (var slot in _slots)
            if (area.HasPoint(camera.UnprojectPosition(slot.Center))) return true;
        return false;
    }
}
