using Godot;
using Pets.Rules;
using System.Collections.Generic;

namespace Pets;

// Simple volumes around the authored anchors. No gameplay or collision on scenery.
internal sealed class ToySets(Node3D interior)
{
    private const string Wood = "b76432", Honey = "ecaa58", Milk = "fff1c4", Green = "83be46", Blue = "72cbe9";
    private readonly BoxMesh _box = new();
    private readonly SphereMesh _orb = new() { RadialSegments = 24, Rings = 12 };
    private readonly CylinderMesh _disc = new() { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 32 };
    private readonly Dictionary<string, StandardMaterial3D> _materials = [];

    private StandardMaterial3D Tint(string tint)
    {
        if (!_materials.TryGetValue(tint, out var material))
        {
            material = new() { AlbedoColor = new Color(tint), Roughness = 0.8f };
            _materials.Add(tint, material);
        }
        return material;
    }

    private MeshInstance3D Shape(Node3D root, Mesh mesh, string tint, Vector3 at, Vector3 size)
    {
        var shape = new MeshInstance3D { Mesh = mesh, MaterialOverride = Tint(tint), Position = at, Scale = size };
        root.AddChild(shape);
        return shape;
    }

    private MeshInstance3D Box(Node3D root, string color, Vector3 at, Vector3 size) => Shape(root, _box, color, at, size);
    internal MeshInstance3D Orb(Node3D root, string color, Vector3 at, Vector3 size) => Shape(root, _orb, color, at, size);
    internal MeshInstance3D Disc(Node3D root, string color, Vector3 at, Vector3 size) => Shape(root, _disc, color, at, size);

    internal static void Prop(Node3D parent, string name, Vector3 at, float scale)
    {
        var scene = GD.Load<PackedScene>($"res://meadow/props/{name}.glb").Instantiate<Node3D>();
        if (parent.GetParent() is LocationView) scene.AddToGroup("distance_detail");
        parent.AddChild(scene);
        scene.Position = at;
        scene.Scale = Vector3.One * scale;
    }

    private void Trim(Node3D root, Location place)
    {
        // A scalloped cloth border beyond the playable floor, in the rug's colours.
        string colour = place switch
        {
            Location.Bedroom => "a9cc6a",
            Location.Kitchen => "66c9bd",
            _ => "f5b949"
        };
        Box(root,colour,new(0,.001f,5.16f),new(12.59f,.01f,2.7f));
        Row(Milk,3.83f,.004f,1.25f,1.12f);
        Row(colour,3.87f,.012f,1.21f,1.04f);
        Row(Milk,3.55f,.02f,.095f,.095f);

        void Row(string tint, float z, float y, float width, float depth)
        {
            var row = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = _disc, InstanceCount = 13 };
            var basis = Basis.Identity.Scaled(new(width,.008f,depth));
            for (int i=0; i<row.InstanceCount; i++)
                row.SetInstanceTransform(i,new(basis,new((i-6)*.94f,y,z)));
            root.AddChild(new MultiMeshInstance3D { Multimesh = row, MaterialOverride = Tint(tint),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    public void Furnish(Location place, Node3D root)
    {
        if (place is Location.Pots or Location.Orchard)
        {
            for (int i = -1; i <= 1; i++)
                Prop(root, "tree", new(i*5.2f - 0.8f, 0, -9 - i), 0.82f - i*0.1f);
            if (place == Location.Orchard)
            {
                Prop(root, "bush", new(-.8f,0,-8), 1.94f);
                Prop(root, "bush", new(4.4f,0,-8.6f), 1.69f);
            }
            for (int i = -3; i <= 3; i++)
            {
                Prop(root, "bush", new(i * 1.65f, 0, -5.3f), 1.25f);
                Prop(root, "flower", new(i * 1.65f + 0.44f, 0, -2.76f), 0.9f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Prop(root, "bush", new(side*5.96f,-.31f,3.86f), 1.14f);
                Prop(root, "flower", new(side*5.02f,0,3.55f), .89f);
                Prop(root, "flower", new(side*4.68f,0,3.91f), .62f);
            }
            return;
        }
        // The same room meshes are used for the cutaway and the playable interior.
        var room = (Node3D)interior.GetNode<Node3D>(place + "Set").Duplicate();
        room.Position = Vector3.Zero;
        if (place == Location.Studio)
        {
            room.GetNode<Node3D>("Easel").Hide();
            var paints = room.GetNode<Node3D>("Paints");
            paints.Position = root.GetNode<Node3D>("Paints").Position;
            paints.Scale = Vector3.One * .68f;
        }
        if (place == Location.Kitchen)
        {
            room.GetNode<Node3D>("Table").Hide();
            room.GetNode<Node3D>("Sink").Hide();
        }
        if (place == Location.Bedroom)
        {
            room.GetNode<Node3D>("Bed").Hide();
            room.GetNode<Node3D>("Nightstand").Hide();
        }
        root.AddChild(room);
        root.AddChild(new OmniLight3D
        {
            Name = "WarmLight", Position = new(0, 3.78f, -1.32f),
            LightColor = new("ffe3ad"), LightEnergy = 0.72f, OmniRange = 7
        });
        // The front apron extends the dollhouse to the full play depth.
        for (int i = 0; i < 6; i++)
            Box(root, i%2 == 0 ? "f4b77a" : "efb271", new(0,-0.16f,2.01f+i*0.82f), new(12.6f,0.31f,0.819f));
        Trim(root,place);
        float rise = place == Location.Bedroom ? 3.8f : 1.15f;
        for (int side = -1; side <= 1; side += 2)
            Prop(root, "tree", new(side*7,-rise,-9.6f), 1.18f);
        Disc(root, Milk, new(0,-rise/2 - 0.1f,0), new(9.4f,rise,9.4f));
        Disc(root, Wood, new(0,-0.28f,0), new(9.86f,0.23f,9.86f));
    }

    public void Bridge(Node3D root, Vector3[] path, Location from)
    {
        if (from is Location.Pots or Location.Orchard or Location.Studio) return;
        if (from == Location.Bedroom)
        {
            Stairs(root, path, 3.25f);
            return;
        }
        if (from == Location.Kitchen)
            Arch(root, path[path.Length / 2]);
        for (int i = 0; i < path.Length-1; i++)
        {
            var a = path[i];
            var b = path[i+1];
            var mid = (a+b)/2;

            var chord = new Vector2(b.X - a.X, b.Y - a.Y);
            float slope = chord.Angle();
            float depth = 0.095f / Mathf.Cos(slope);
            var plank = Box(root, i%2 == 0 ? "e6a054" : "e9ad66",
                mid - Vector3.Up * (depth + 0.011f), new(chord.Length() + 0.014f, 0.19f, 4));
            plank.Rotation = Vector3.Back * slope;
            if (i%4 != 2 || i < 3 || i >= path.Length-3) continue;
            Disc(root, Wood, mid + new Vector3(0,0.28f,-1.92f), new(0.19f, 1.1f, 0.19f));
            if (mid.Y > 0.3f && i%8 == 6)
                Disc(root, Wood, new(mid.X, mid.Y/2 - 0.11f - 0.19f * Mathf.Abs(chord.Y / chord.X), mid.Z + 1.35f), new(0.38f, mid.Y, 0.38f));
            if (i%8 == 2)
                Prop(root, "bush", new(mid.X, 0, mid.Z-3.1f), 1.65f);
        }
    }

    private void Arch(Node3D root, Vector3 middle)
    {
        var arch = new Node3D { Name = "Hall", Position = middle + Vector3.Forward*1.98f };
        root.AddChild(arch);
        foreach (int side in new[] { -1, 1 })
        {
            float x = side*2.35f;
            Box(arch, Milk, new(x,1.76f,0), new(1,3.54f,0.44f));
            Disc(arch, Wood, new(x,1.65f,0.24f), new(0.42f,3.3f,0.42f));
            foreach (float y in new[] { 0.28f, 3.28f })
                Disc(arch, Honey, new(x,y,0.24f), new(0.64f,0.54f,0.64f));
        }
        Vector3 Crown(int i) => new(2.35f*Mathf.Cos(i*Mathf.Pi/18),3.37f+1.6f*Mathf.Sin(i*Mathf.Pi/18),0.24f);
        for (int i = 0; i < 18; i++)
            Rod(arch, Honey, Crown(i), Crown(i+1), 0.48f);
        Rod(arch, Wood, new(0,4.98f,0.48f), new(0,4.47f,0.48f), 0.079f);
        Prop(arch, "flower", new(0,3.85f,0.48f), 1.26f);
    }

    private void Stairs(Node3D root, Vector3[] path, float width)
    {
        for (int i = 0; i < path.Length-1; i++)
        {
            var mid = (path[i] + path[i+1]) / 2;
            if (i < 4 || i >= path.Length-5) continue;
            Box(root, Wood, mid - Vector3.Up*0.206f, new(0.35f,0.38f,width));
            Box(root, i%2 == 0 ? "f2ac5d" : "ef9f51", mid - Vector3.Up*0.051f, new(0.375f,0.098f,width+0.07f));
            if (i%3 != 1) continue;
            var rail = mid + Vector3.Forward * (width/2-0.09f);
            Disc(root, Wood, rail + Vector3.Up*(0.39f - mid.Y/2), new(0.18f,mid.Y + 0.88f,0.18f));
            Orb(root, Honey, rail + Vector3.Up*0.84f, Vector3.One*0.31f);
            if (i+3 < path.Length-4)
            {
                var end = (path[i+3] + path[i+4]) / 2;
                Rod(root, Honey, rail + Vector3.Up*0.71f, rail + Vector3.Up*0.71f + end-mid, 0.13f);
            }
        }
    }

    private void Rod(Node3D root, string color, Vector3 a, Vector3 b, float width)
    {
        var beam = Disc(root, color, (a+b)/2, new(width, a.DistanceTo(b), width));
        beam.Quaternion = new Quaternion(Vector3.Up, a.DirectionTo(b));
    }

    public void Veranda(Node3D root, Vector3[] down, Vector3[] up)
    {
        var deck = new Node3D { Name = "Veranda" };
        root.AddChild(deck);
        Stairs(deck, up, 1.53f);
        var landing = down[4];
        // Keep the landing 1 cm above the studio apron where the two floors overlap.
        for (int i = -2; i < 3; i++)
            Box(deck, Honey, new(landing.X+i*0.4f,1.05f,0), new(0.399f,0.21f,4.62f));
        for (int i = -1; i <= 1; i++)
        {
            var post = new Vector3(landing.X+i*0.82f,1.06f,-2.16f);
            Disc(deck, Wood, post, new(0.2f,2.1f,0.2f));
            Orb(deck, Honey, post + Vector3.Up*1.05f, Vector3.One*0.33f);
        }
        Box(deck, Honey, new(landing.X,1.96f,-2.16f),new(1.81f,0.16f,0.2f));

        // A curved blade with a raised edge, central rib and paired veins.
        var leaf = new SurfaceTool();
        leaf.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Blade(int i, float t)
        {
            float spread = Mathf.Sin((i-3)*Mathf.Pi/18);
            float width = 0.38f + 1.03f * spread;
            return down[i] + new Vector3(0,0.23f*t*t*spread - 0.028f - .1f*(1-Mathf.SmoothStep(6,9,i)), width*t);
        }
        for (int i = 3; i < 21; i++)
        {
            for (int j = -4; j < 4; j++)
            {
                float a = j/4f, b = a+0.25f;
                leaf.AddVertex(Blade(i,a)); leaf.AddVertex(Blade(i+1,a)); leaf.AddVertex(Blade(i,b));
                leaf.AddVertex(Blade(i,b)); leaf.AddVertex(Blade(i+1,a)); leaf.AddVertex(Blade(i+1,b));
            }
            Rod(deck, "aada51", Blade(i,0), Blade(i+1,0), 0.063f);
            if (i%3 == 2 && i < 18)
                foreach (int side in new[] { -1, 1 })
                    Rod(deck, "acdd60", Blade(i,0), Blade(i+2,side*0.91f),0.045f);
        }
        leaf.Index();
        leaf.GenerateNormals();
        deck.AddChild(new MeshInstance3D
        {
            Name = "LeafSlide", Mesh = leaf.Commit(),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new("75bd36"), CullMode = BaseMaterial3D.CullModeEnum.Disabled }
        });
        leaf.Dispose();
    }
}
