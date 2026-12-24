using Godot;
using Pets.Rules;

namespace Pets;

internal sealed class EggShell
{
    private readonly Node3D _top = new() { Name = "Crown" };
    private readonly Node3D _base = new() { Name = "Cup" };
    private readonly Node3D _cracks = new() { Name = "Cracks" };
    private readonly StandardMaterial3D _ivory = new() { AlbedoColor = new("fff1cb"), Roughness=.36f,
        EmissionEnabled=true, Emission=new("ffda80") };
    internal Node3D Egg { get; } = new() { Name="Egg", Position=new(0,.65f,0) };
    internal Color Accent { get; }

    internal EggShell(Node3D nest, LeafColor color)
    {
        Accent = color switch { LeafColor.Spring => new("99d344"), LeafColor.Summer => new("35ba96"),
            _ => new("f29d39") };
        nest.AddChild(Egg);
        Egg.AddChild(_top);
        Egg.AddChild(_base);
        Egg.AddChild(_cracks);
        Cap(_top,.62f);
        Cap(_base,.53f);
        _base.Rotation = new(Mathf.Pi,0,0);
        var tint = new StandardMaterial3D { AlbedoColor = Accent, Roughness=.48f };
        var spot = new SphereMesh { Radius=.5f, Height=1, Rings=8, RadialSegments=16 };
        for (int i=0;i<12;i++)
        {
            float a = Mathf.Tau*i/12;
            var dot = new MeshInstance3D { Mesh=spot, MaterialOverride=tint,
                Position=new(.425f*Mathf.Sin(a),.18f,.425f*Mathf.Cos(a)),
                Rotation=new(-.23f,a,0), Scale=new(.128f,i%2==0 ? .19f : .115f,.042f) };
            _top.AddChild(dot);
        }
        for (int i=0;i<7;i++)
        {
            float a = Mathf.Tau*i/7;
            _top.AddChild(new MeshInstance3D { Mesh=spot, MaterialOverride=tint,
                Position=new(.284f*Mathf.Sin(a),.46f,.284f*Mathf.Cos(a)),
                Rotation=new(-.72f,a,0), Scale=new(.09f,.19f,.032f) });
        }
        var crack = new StandardMaterial3D { AlbedoColor=new("9a602b") };
        var stick = new CylinderMesh { TopRadius=.013f,BottomRadius=.013f,Height=1,RadialSegments=6 };
        for (int i=-6; i<6; i++)
        {
            Vector3 At(int n) => new(.45f*Mathf.Sin(n*.22f), n%2==0 ? .044f : -.068f,.45f*Mathf.Cos(n*.22f));
            var a = At(i);
            var b = At(i+1);
            _cracks.AddChild(new MeshInstance3D { Mesh=stick,MaterialOverride=crack,Position=(a+b)/2,
                Quaternion=new(Vector3.Up,a.DirectionTo(b)),Scale=new(1,a.DistanceTo(b)+.01f,1) });
        }
    }

    private void Cap(Node3D node, float height)
    {
        node.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius=.445f, Height=height, IsHemisphere=true },
            MaterialOverride=_ivory });
    }

    internal void Animate(float age, int steps, float wobble, float hatch)
    {
        Egg.Rotation = new(0,0,.03f*Mathf.Sin(age*2.7f)+wobble*.18f*Mathf.Sin(age*14));
        _ivory.EmissionEnergyMultiplier = steps==0 ? 0 : .38f+.21f*Mathf.Sin(age*4);
        _cracks.Visible = steps>=2 && hatch<1.6f;
        float split = Mathf.SmoothStep(1.5f,3.8f,hatch);
        _top.Position = new(.7f*split,1.08f*Mathf.Sin(split*Mathf.Pi)-.36f*split,0);
        _top.Rotation = new(0,0,-2.16f*split);
        _base.Position = Vector3.Left*.56f*split;
        _base.Rotation = new(Mathf.Pi,0,split*.8f);
        _top.Scale = _base.Scale = Vector3.One*(1-.999f*Mathf.SmoothStep(5,6.8f,hatch));
        Egg.Visible = hatch<6.8f;
    }
}
