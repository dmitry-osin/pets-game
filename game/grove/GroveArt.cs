using Godot;

namespace Pets;

// Reuse the exported flower, bud and stem meshes on both views of the tree.
internal sealed class GroveArt
{
    internal static Node3D Load(string asset) =>
        GD.Load<PackedScene>($"res://grove/{asset}.glb").Instantiate<Node3D>();

    private readonly Mesh _flower, _bud, _wood;
    private readonly Shader _petals = GD.Load<Shader>("res://grove/Bloom.gdshader");
    private readonly MeshInstance3D _pink, _gold, _drop;
    private readonly ShaderMaterial _starPaint, _dewPaint;
    private ShaderMaterial Petals => (ShaderMaterial)_pink.MaterialOverride;

    internal GroveArt(Node3D[] tips)
    {
        var blossom = Load("blossom");
        _flower = blossom.GetNode<MeshInstance3D>("Bloom").Mesh;
        _bud = blossom.GetNode<MeshInstance3D>("Bud").Mesh;
        var twig = blossom.GetNode<MeshInstance3D>("BloomTwig").Mesh;
        blossom.Free();
        var star = Load("star");
        _wood = star.GetNode<MeshInstance3D>("Wood").Mesh;
        var sun = star.GetNode<MeshInstance3D>("Star").Mesh;
        star.Free();
        var dew = Load("dew");
        var leaves = (dew as MeshInstance3D ?? dew.GetNode<MeshInstance3D>("DewLeaves")).Mesh;
        dew.Free();

        _pink = Flower(tips[0],"ff6196",1.22f);
        var spray=Part(tips[0],twig);
        spray.RotationDegrees = new(0,0,126);
        Shine(spray,"ff6599");
        spray.Position = new(.04f,0,-.06f);
        _drop = Part(tips[1],leaves);
        _drop.Scale = Vector3.One*.92f;
        _gold = Part(tips[2],sun);
        _dewPaint = Shine(_drop,"45caff",trim:false);
        _starPaint = Shine(_gold,"ffb311",gold:true);
        for (int i=0;i<3;i++)
        {
            var tip=tips[i];
            var start=new Vector3((i-1)*.26f,2.27f,.10f)-tip.Position;
            var end=i switch {
                0=>new Vector3(.55f,.39f,-.11f),
                1=>new Vector3(-.05f,.28f,.01f),
                _=>new Vector3(-.52f,.51f,-.05f)
            };
            var limb=Stem(tip,start,end,.87f);
            var bark=new ShaderMaterial { Shader=GD.Load<Shader>("res://grove/Bough.gdshader") };
            var bend=Vector3.Up*(i==1 ? .07f : .27f);
            bark.SetShaderParameter("bend",limb.Basis.Inverse()*bend);
            limb.MaterialOverride=bark;
        }
    }

    private static MeshInstance3D Part(Node3D parent, Mesh mesh)
    {
        var part=new MeshInstance3D { Mesh=mesh };
        parent.AddChild(part);
        return part;
    }

    private static ShaderMaterial Shine(MeshInstance3D part,string tint,bool gold=false,bool trim=true)
    {
        var source=(StandardMaterial3D)part.Mesh.SurfaceGetMaterial(0);
        var paint=new ShaderMaterial { Shader=GD.Load<Shader>("res://grove/Sprig.gdshader") };
        paint.SetShaderParameter("paint",source.AlbedoTexture);
        paint.SetShaderParameter("light_tint",new Color(tint));
        paint.SetShaderParameter("gold",gold);
        paint.SetShaderParameter("trim",trim);
        part.MaterialOverride=paint;
        return paint;
    }

    internal MeshInstance3D Stem(Node3D parent,Vector3 start,Vector3 end,float thickness)
    {
        var stem=Part(parent,_wood);
        stem.Position=(start+end)*.5f;
        stem.Quaternion=new Quaternion(Vector3.Up,start.DirectionTo(end));
        stem.Scale=new Vector3(thickness,start.DistanceTo(end)+.11f,thickness);
        return stem;
    }

    internal MeshInstance3D Flower(Node3D parent,string tint,float size,bool bud=false)
    {
        var flower=Part(parent,bud ? _bud : _flower);
        flower.Scale=Vector3.One*size;
        var mat=new ShaderMaterial { Shader=_petals };
        mat.SetShaderParameter("bud",bud);
        mat.SetShaderParameter("tint",new Color(tint));
        flower.MaterialOverride=mat;
        return flower;
    }

    internal void Animate(float t,bool lit)
    {
        float glow = lit ? .27f+.12f*Mathf.Sin(3*t) : 0;
        Petals.SetShaderParameter("glow",glow);
        Petals.SetShaderParameter("unfurl",lit ? .86f+.14f*Mathf.Sin(2*t) : .80f);
        _starPaint.SetShaderParameter("glow",glow);
        _dewPaint.SetShaderParameter("glow",glow*.54f);
        _gold.RotationDegrees=new(0,0,-135+(lit ? 4*Mathf.Sin(2*t) : 0));
        _drop.RotationDegrees=new(0,lit ? 8*Mathf.Sin(2.4f*t) : 0,0);
    }
}
