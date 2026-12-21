using Godot;
using Pets.Rules;
using System.Collections.Generic;

namespace Pets;

// Simple volumes around the authored anchors. No gameplay or collision on scenery.
internal sealed class ToySets
{
    private const string Wood = "b76432", Honey = "ecaa58", Milk = "fff1c4", Green = "83be46", Blue = "72cbe9";
    private readonly BoxMesh _box = new();
    private readonly SphereMesh _orb = new() { RadialSegments = 24, Rings = 12 };
    private readonly CylinderMesh _disc = new() { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 32 };
    private readonly Dictionary<string, StandardMaterial3D> _materials = [];

    private MeshInstance3D Shape(Node3D root, Mesh mesh, string tint, Vector3 at, Vector3 size)
    {
        if (!_materials.TryGetValue(tint, out var material))
        {
            material = new() { AlbedoColor = new Color(tint), Roughness = 0.8f };
            _materials.Add(tint, material);
        }
        var shape = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = at, Scale = size };
        root.AddChild(shape);
        return shape;
    }

    private MeshInstance3D Box(Node3D root, string color, Vector3 at, Vector3 size) => Shape(root, _box, color, at, size);
    private MeshInstance3D Orb(Node3D root, string color, Vector3 at, Vector3 size) => Shape(root, _orb, color, at, size);
    private MeshInstance3D Disc(Node3D root, string color, Vector3 at, Vector3 size) => Shape(root, _disc, color, at, size);

    private static void Prop(Node3D parent, string name, Vector3 at, float scale)
    {
        var scene = GD.Load<PackedScene>($"res://meadow/props/{name}.glb").Instantiate<Node3D>();
        parent.AddChild(scene);
        scene.Position = at;
        scene.Scale = Vector3.One * scale;
    }

    public void Furnish(Location place, Node3D root)
    {
        if (place is Location.Pots or Location.Orchard)
        {
            for (int i = -1; i <= 1; i++)
                Prop(root, "tree", new(i*5.2f - 0.8f, 0, -9 - i), 0.82f - i*0.1f);
            for (int i = -3; i <= 3; i++)
            {
                Prop(root, "bush", new(i * 1.65f, 0, -5.3f), 1.25f);
                Prop(root, "flower", new(i * 1.65f + 0.44f, 0, -2.76f), 0.9f);
            }
            if (place == Location.Pots) Pots(root);
            else Orchard(root);
            return;
        }
        string accent = place switch { Location.Kitchen => "91d6aa", Location.Studio => "f59978", _ => "83b4f3" };
        // The bedroom stands higher than the two rooms below it.
        float rise = place == Location.Bedroom ? 3.8f : 1.15f;
        Disc(root, Milk, new(0, -rise/2 - 0.1f, 0), new(9.4f, rise, 9.4f));
        Disc(root, Wood, new(0, -0.28f, 0), new(9.86f, 0.23f, 9.86f));
        Box(root, "ffe0a1", new(0, 2.45f, -5), new(10, 5, 0.4f));
        Box(root, Wood, new(0, 0.18f, -4.7f), new(10, 0.4f, 0.22f));
        Box(root, Honey, new(0, 4.65f, -4.7f), new(10, 0.45f, 0.35f));
        for (int i = 0; i < 13; i++)
            Box(root, i % 2 == 0 ? "f2ba74" : "efb16b", new(0, -0.15f, i * 0.8f - 4.8f), new(10, 0.29f, 0.795f));
        Disc(root, Milk, new(0, 0, 0.24f), new(6.6f, 0.012f, 4.3f));
        Disc(root, accent, new(0, 0.005f, 0.24f), new(6.3f, 0.014f, 4));
        for (int side = -1; side <= 1; side += 2)
        {
            Disc(root, Honey, new(side * 4.76f, 2.4f, -4.68f), new(0.55f, 5, 0.55f));
            var pos = new Vector3(side * 3.13f, 2.7f, -4.78f);
            Orb(root, Wood, pos, new(2.1f, 2.1f, 0.3f));
            Orb(root, Blue, pos + Vector3.Back * 0.08f, new(1.81f, 1.81f, 0.32f));
            Box(root, Milk, pos + Vector3.Back * 0.24f, new(0.09f, 1.85f, 0.12f));
            Box(root, Milk, pos + Vector3.Back * 0.24f, new(1.85f, 0.09f, 0.12f));
        }
        switch (place)
        {
            case Location.Bedroom:
                var bed = root.GetNode<Node3D>("Bed");
                Box(bed, Wood, new(0, 0.36f, 0), new(3.35f, 0.55f, 1.48f));
                Orb(bed, Green, new(-1.6f, 1.03f, 0), new(0.38f, 2, 1.65f));
                Orb(bed, Milk, new(-1, 0.84f, 0), new(1.1f, 0.55f, 1.42f));
                Orb(bed, Blue, new(0.58f, 0.68f, 0), new(2.67f, 0.65f, 1.91f));
                var lamp = root.GetNode<Node3D>("Lantern");
                Table(lamp, 1.45f);
                Disc(lamp, Wood, new(0, 1.12f, 0), new(0.16f, 0.84f, 0.16f));
                Orb(lamp, "ffca4b", new(0, 1.67f, 0), new(1.04f, 0.82f, 1.04f));
                break;
            case Location.Kitchen:
                var door = root.GetNode<Node3D>("MeadowDoor");
                Orb(door, Wood, new(0, 1.3f, 0), new(1.83f, 2, 0.24f));
                Box(door, Wood, new(0, 0.65f, 0), new(1.83f, 1.3f, 0.23f));
                Orb(door, Honey, new(0.54f, 1, 0.14f), Vector3.One * 0.22f);
                var sink = root.GetNode<Node3D>("Sink");
                Disc(sink, Milk, new(0, 0.48f, 0), new(1.35f, 0.96f, 1.35f));
                Orb(sink, Blue, new(0, 0.96f, 0), new(1.85f, 0.42f, 1.35f));
                Disc(sink, Green, new(0, 1.45f, -0.4f), new(0.14f, 0.9f, 0.14f));
                Orb(sink, Green, new(0, 1.86f, -0.16f), new(0.52f, 0.19f, 0.91f));
                Table(root.GetNode<Node3D>("Table"), 2.3f);
                break;
            case Location.Studio:
                var easel = root.GetNode<Node3D>("Easel");
                foreach (int side in new[] { -1, 1 })
                    Box(easel, Wood, new(0.57f * side, 1.5f, 0), new(0.15f, 3.2f, 0.16f)).Rotation = Vector3.Back * (side * 0.26f);
                Box(easel, Honey, new(0, 1.67f, 0.16f), new(2.52f, 1.85f, 0.2f));
                Box(easel, Milk, new(0, 1.67f, 0.27f), new(2.3f, 1.62f, 0.05f));
                Orb(easel, "ffbf32", new(0.43f, 1.99f, 0.31f), new(0.68f, 0.68f, 0.05f));
                Table(root.GetNode<Node3D>("Stool"), 1.1f);
                var paints = root.GetNode<Node3D>("Paints");
                string[] colors = ["eb4b45", Blue, Green];
                for (int i = 0; i < 3; i++)
                    Disc(paints, colors[i], new((i-1)*0.54f, 0.32f, 0), new(0.48f, 0.64f, 0.48f));
                break;
        }
    }

    private void Table(Node3D root, float width)
    {
        Disc(root, Wood, new(0, 0.35f, 0), new(0.55f, 0.7f, 0.55f));
        Disc(root, Honey, new(0, 0.72f, 0), new(width, 0.17f, width * 0.71f));
    }

    private void Pots(Node3D root)
    {
        for (int i = 1; i <= 4; i++)
        {
            var pot = root.GetNode<Node3D>("Pot" + i);
            Disc(pot, "c5673d", new(0, 0.46f, 0), new(1.35f, 0.92f, 1.35f));
            Disc(pot, "f18a5a", new(0, 0.9f, 0), new(1.54f, 0.21f, 1.54f));
            Disc(pot, "814731", new(0, 1, 0), new(1.35f, 0.03f, 1.35f));
            if (i == 1) Prop(pot, "bush", Vector3.Up, 0.94f);
        }
    }

    private void Orchard(Node3D root)
    {
        var bench = root.GetNode<Node3D>("Bench");
        Box(bench, Honey, new(0, 0.6f, 0), new(2.73f, 0.2f, 0.91f));
        Box(bench, Wood, new(0, 1.04f, -0.41f), new(2.73f, 0.68f, 0.21f));
        for (int side = -1; side <= 1; side += 2)
        {
            Box(bench, Wood, new(side, 0.28f, 0), new(0.2f, 0.56f, 0.66f));
            var tree = root.GetNode<Node3D>(side < 0 ? "AppleTree" : "PearTree");
            Prop(tree, "tree", Vector3.Zero, 0.86f);
            for (int j = 0; j < 5; j++)
            {
                float angle = j * Mathf.Pi * 0.4f;
                Orb(tree, side < 0 ? "e94732" : "ffce43", new(Mathf.Cos(angle)*0.94f, 3.03f + Mathf.Sin(angle)*0.58f, 1.25f),
                    new(0.45f, side < 0 ? 0.45f : 0.65f, 0.45f));
            }
        }
    }

    public void Bridge(Node3D root, Vector3[] path, Location from)
    {
        if (from is Location.Pots or Location.Orchard) return;
        for (int i = 0; i < path.Length-1; i++)
        {
            var a = path[i];
            var b = path[i+1];
            var mid = (a+b)/2;

            var chord = new Vector2(b.X - a.X, b.Y - a.Y);
            float slope = chord.Angle();
            float depth = 0.095f / Mathf.Cos(slope);
            var plank = Box(root, from == Location.Studio ? Green : i%2 == 0 ? "e6a054" : "e9ad66",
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

    public void Spring(Node3D root)
    {
        Orb(root, Blue, new(0, 0.12f, 0), new(5.1f, 0.4f, 3.1f));
        for (int i = -2; i <= 2; i++)
            Orb(root, "929bb0", new(i, 0.51f, -1.12f), new(1.61f, 1.88f-0.44f*Mathf.Abs(i), 1.21f));
        Orb(root, "6ad7fa", new(0, 0.87f, -0.66f), new(1.18f, 1.63f, 1.02f));
        Prop(root, "flower", new(1.74f, 0.18f, 0.85f), 1.1f);
    }
}
