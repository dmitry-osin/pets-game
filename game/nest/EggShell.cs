using Godot;
using Pets.Rules;

namespace Pets;

internal sealed class EggShell
{
    private readonly Node3D _top;
    private readonly Node3D _base;
    private readonly ShaderMaterial _ivory = new() { Shader = GD.Load<Shader>("res://nest/Egg.gdshader") };
    internal Node3D Egg { get; } = new() { Name="Egg", Position=new(0,.65f,0) };
    internal Color Accent { get; }

    internal EggShell(Node3D nest, LeafColor color)
    {
        Accent = color switch { LeafColor.Spring => new("99d344"), LeafColor.Summer => new("35ba96"),
            _ => new("f29d39") };
        _ivory.SetShaderParameter("accent",Accent);
        nest.AddChild(Egg);
        var shell = GD.Load<PackedScene>("res://nest/egg.glb").Instantiate<Node3D>();
        Egg.AddChild(shell);
        _top = Cap(shell,"EggTop");
        _base = Cap(shell,"EggBottom");
    }

    private Node3D Cap(Node3D model,string name)
    {
        var cap = model.GetNode<MeshInstance3D>(name);
        for (int i=0;i<cap.Mesh.GetSurfaceCount();i++)
            if (cap.Mesh.SurfaceGetMaterial(i).ResourceName=="EggIvory")
                cap.SetSurfaceOverrideMaterial(i,_ivory);
        return cap;
    }

    internal void Animate(float age, int steps, float wobble, float hatch)
    {
        float open = Mathf.SmoothStep(1.45f,3.8f,hatch);
        float tilt = .03f*Mathf.Sin(age*2.7f)+wobble*.18f*Mathf.Sin(age*14);
        Egg.Rotation = new(0,0,tilt*(1-open));
        _ivory.SetShaderParameter("warmth",steps==0 ? 0f : (.44f+.19f*Mathf.Sin(age*4))*(1-open));
        _ivory.SetShaderParameter("cracked",steps>=2 ? 1f-Mathf.SmoothStep(0,.3f,open) : 0f);
        // Lift the crown clear of the seam before it rolls to the right.
        float roll = Mathf.SmoothStep(.20f,1,open);
        float settle = Mathf.SmoothStep(4.6f,6.8f,hatch);
        _top.Position = new(.49f*roll,.55f*Mathf.Sin(open*Mathf.Pi)+.07f*open-.55f*settle,.13f*roll);
        _top.Rotation = new(0,0,-2.42f*roll);
        _base.Position = new(-.43f*roll,.096f*roll-.60f*settle,.11f*roll);
        _base.Rotation = new(0,0,-.5f*roll);
        _top.Scale = _base.Scale = Vector3.One*(1-.999f*settle);
        Egg.Visible = hatch<6.8f;
    }
}
