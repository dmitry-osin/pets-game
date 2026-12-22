using Godot;

namespace Pets;

// Pond-local coordinates. All effects are pooled and stop with the spring clock.
internal sealed class PondWater
{
    private readonly Node3D[] _lilies;
    private readonly MeshInstance3D[] _rings = new MeshInstance3D[6];
    private readonly MeshInstance3D[] _spray = new MeshInstance3D[18];
    private readonly float[] _age = [2,2,2];
    private readonly float[] _pop = new float[3];
    private int _next;
    internal Node3D[] Bubbles { get; } = new Node3D[3];

    internal PondWater(Node3D owner, Node3D[] lilies)
    {
        _lilies = lilies;
        var ring = new TorusMesh { InnerRadius=.96f, OuterRadius=1, Rings=24, RingSegments=6,
            Material=new StandardMaterial3D { AlbedoColor=new("e3ffff"), ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded } };
        var drop = Ball("8aeaff",.043f);
        var shell = Ball("77dfff",.13f);
        var glint = Ball("ffffff",.038f);
        for (int i=0;i<_rings.Length;i++) _rings[i]=Add(owner,"Ripple"+i,ring);
        for (int i=0;i<_spray.Length;i++) _spray[i]=Add(owner,"Splash"+i,drop);
        for (int i=0;i<3;i++)
        {
            var bubble = Add(owner,"Bubble"+i,shell);
            bubble.Transparency = .36f;
            var spot = Add(bubble,"Gleam",glint);
            spot.Position = new(-.053f,.108f,.022f);
            spot.Show();
            Bubbles[i] = bubble;
        }
    }

    private static SphereMesh Ball(string color,float radius) => new()
    {
        Radius=radius, Height=radius*2, RadialSegments=16, Rings=8,
        Material=new StandardMaterial3D { AlbedoColor=new(color), Roughness=.1f, Metallic=.18f }
    };

    private static MeshInstance3D Add(Node3D owner,string name,Mesh mesh)
    {
        var node = new MeshInstance3D { Name=name, Mesh=mesh, Visible=false,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        owner.AddChild(node);
        return node;
    }

    internal void Reset()
    {
        foreach (var ring in _rings) ring.Hide();
        foreach (var drop in _spray) drop.Hide();
        System.Array.Fill(_age,2);
        System.Array.Clear(_pop);
        _next = 0;
    }

    internal void Pop(int id) => _pop[id] = 2.4f;

    internal void Splash(Vector3 point)
    {
        int i = _next;
        _next = (_next+1)%3;
        _age[i] = 0;
        _rings[i*2].Position = _rings[i*2+1].Position = point with { Y=.314f };
    }

    internal void Advance(float dt,float time)
    {
        for (int i=0;i<3;i++)
        {
            _age[i] += dt;
            if (_age[i]<1.6f) Wave(i,_age[i]);
            _pop[i] = Mathf.Max(0,_pop[i]-dt);
            var bubble = Bubbles[i];
            bubble.Visible = _pop[i]<=0;
            float phase = time*1.6f+2.1f*i;
            bubble.Position = new(-1.3f+1.25f*i+.08f*Mathf.Cos(phase),.71f+.15f*Mathf.Sin(phase),.08f+.16f*i);
            bubble.Scale = Vector3.One*(.95f+.12f*Mathf.Cos(phase));
            var lily = _lilies[i];
            float tilt = 0;
            for (int j=0;j<3;j++)
            {
                float t = _age[j]-.18f*lily.Position.DistanceTo(_rings[j*2].Position);
                if (t is >0 and <1) tilt += Mathf.Sin(12*t)*(1-t);
            }
            lily.Position = lily.Position with { Y=.31f+.022f*Mathf.Sin(time*2+i)+.074f*tilt };
            lily.Rotation = new(.13f*tilt,0,.09f*tilt);
        }
    }

    private void Wave(int i,float age)
    {
        for (int j=0;j<2;j++)
        {
            var ring = _rings[i*2+j];
            float t = age-.21f*j;
            ring.Visible = t is >=0 and <1;
            if (!ring.Visible) continue;
            var p = ring.Position;
            float margin = 1-new Vector2(p.X/2.95f,p.Z/1.7f).Length();
            ring.Scale = Vector3.One*(.12f+Mathf.Clamp(2.2f*margin,.18f,.78f)*t);
            ring.Transparency = t*t;
        }
        for (int j=0;j<6;j++)
        {
            var bead = _spray[i*6+j];
            float t = age/(.42f+.04f*(j%3));
            bead.Visible = t<1;
            if (!bead.Visible) continue;
            float a = j*Mathf.Tau/6+i;
            bead.Position = _rings[i*2].Position + new Vector3(.49f*t*Mathf.Cos(a),
                (1.25f+.46f*(j%3))*t*(1-t),.49f*t*Mathf.Sin(a));
            bead.Scale = new(.9f,1.58f-t,.9f);
        }
    }
}
