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
        const string bark = "ae6239";
        toys.Orb(crown, bark, new(0,1.42f,0), new(1.15f,3.9f,1));
        for (int side = -1; side <= 1; side += 2)
        {
            toys.Orb(crown,bark,new(side*.65f,.2f,.14f),new(1.85f,.57f,.86f)).RotationDegrees = new(0,0,-side*21);
            toys.Orb(crown,bark,new(side*.91f,2.1f,0),new(2.84f,.56f,.6f)).RotationDegrees = new(0,0,side*33);
            toys.Orb(crown,"5da960",new(side*1.45f,3.14f,-.28f),new(3.2f,1.94f,2.5f));
            toys.Orb(crown,"89c955",new(side*2.2f,3.06f,.28f),new(1.99f,1.47f,1.6f));
            toys.Orb(crown,"99cf56",new(side*1.42f,3.62f,.34f),new(2.32f,1.92f,1.97f));
            Prop(tree,"mushroom",new(side*1.42f,0,.68f),side < 0 ? .87f : .63f);
            Prop(tree,"flower",new(side*.98f,0,.52f),.86f);
        }
        toys.Orb(crown,"77b848",new(0,3.68f,.18f),new(3.17f,2.28f,2.16f));
        toys.Orb(crown,"b2d957",new(-.26f,4.3f,.21f),new(2.45f,1.86f,2.1f));
        var blossoms = Anchor(crown,"Flowers",Vector3.Zero);
        // Small peach blossom clusters mark the tree even at map scale.
        foreach (var center in new Vector3[] { new(-2.31f,2.95f,1.08f), new(-1.64f,3.54f,1.32f),
            new(-1.13f,2.98f,1.18f), new(.87f,3.42f,1.3f), new(1.77f,2.94f,1.09f), new(2.42f,3.22f,1.02f) })
        {
            for (int i=0; i<5; i++)
            {
                float a = Mathf.Tau*i/5;
                Vector3 petal = center + new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0)*.14f;
                toys.Orb(blossoms, "ffb6a3", petal, new(.21f,.28f,.16f)).Rotation = new(0,0,-a);
            }
            toys.Orb(blossoms, "ffda57", center + Vector3.Back*.08f, Vector3.One*.2f);
        }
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
