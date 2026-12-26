using Godot;
using static Pets.ToySets;

namespace Pets;

public partial class GroveView : LocationView
{
    internal static void Furnish(Node3D root, ToySets toys)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Prop(root, "tree", new(side*5.7f,0,-8), .94f);
            Prop(root, "tree", new(side*3.1f,0,-11), .75f);
            Prop(root, "tree", new(side*8.15f,0,-11), .84f);
            for (int i=0; i<4; i++)
            {
                Prop(root, "bush", new(side*(1.3f+i*1.35f),0,-5.7f+i*.55f), 1.25f);
                Prop(root, "flower", new(side*(1.9f+i*.87f),0,-3.6f+i*.24f), .89f);
            }
            Prop(root, "bush", new(side*5.8f,-.2f,3.8f), 1.13f);
            Prop(root, "flower", new(side*4.86f,0,3.7f), .95f);
            Prop(root, "mushroom", new(side*4.7f,0,4.14f), .7f);
            Anchor(root, side < 0 ? "LandingLeft" : "LandingRight", new(side*2.6f,0,-1));
            for (int i=0; i<3; i++)
                Anchor(root, $"Decor{(side < 0 ? 0 : 3)+i}", new(side*(2.5f+i*.85f),0,-2.12f));
        }
        var roots = root.GetNode<CollisionShape3D>("../PlayArea/Obstacles/Roots");
        var tree = new WonderTree {Name="WonderTree",Position=roots.Position with { Y=0 }};
        root.AddChild(tree);
        tree.AddToGroup("distance_detail");
        Tree(tree, toys);
    }

    private static Node3D Anchor(Node3D parent, string name, Vector3 at)
    {
        var node = new Marker3D { Name = name, Position = at };
        parent.AddChild(node);
        return node;
    }

    // One silhouette shared by the map and the playable grove. Keep attachment
    // points independent of the meshes so a later art pass can replace them.
    internal static void Tree(WonderTree tree, ToySets toys)
    {
        var crown = Anchor(tree,"Crown",Vector3.Zero);
        crown.AddChild(GroveArt.Load("tree"));
        for (int side = -1; side <= 1; side += 2)
        {
            Prop(tree,"mushroom",new(side*1.42f,0,.68f),side < 0 ? .87f : .63f);
            Prop(tree,"flower",new(side*.98f,0,.52f),.86f);
        }
        Anchor(crown,"Flowers",Vector3.Zero);
        var nest = Anchor(tree,"Nest",new(0,.27f,.84f));
        var bed = GD.Load<PackedScene>("res://nest/nest.glb").Instantiate<Node3D>();
        nest.AddChild(bed);
        var moss = bed as MeshInstance3D ?? bed.GetNode<MeshInstance3D>("MossNest");
        var baked = (StandardMaterial3D)moss.Mesh.SurfaceGetMaterial(0);
        var cover = new ShaderMaterial { Shader = GD.Load<Shader>("res://nest/Moss.gdshader") };
        cover.SetShaderParameter("albedo_map",baked.AlbedoTexture);
        cover.SetShaderParameter("normal_map",baked.NormalTexture);
        moss.MaterialOverride = cover;
        Anchor(tree,"Blossom",new(-2.16f,1.94f,1.49f));
        Anchor(tree,"Dew",new(.12f,2.27f,1.49f));
        Anchor(tree,"Star",new(2.16f,1.94f,1.49f));
        var memory = Anchor(tree,"Memory",new(0,2.83f,1.54f));
        for (int i=0; i<8; i++)
            Anchor(memory,$"Bud{i}",new((i-3.5f)*.61f,.32f*Mathf.Sin(i*Mathf.Pi/7),0));
        tree.Build(toys);
    }
}
