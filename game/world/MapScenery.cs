using Godot;
using Pets.Rules;
using System.Collections.Generic;
using static Pets.ToySets;

namespace Pets;

// Only visual props live in the diorama. Use the same toy geometry as the playable sets.
internal sealed class MapScenery
{
    private readonly ToySets _toys;
    private readonly Node3D _land;
    private readonly List<Node3D> _trees = [];
    private readonly MeshInstance3D[] _ripples = new MeshInstance3D[6];
    private readonly Node3D[] _apples = new Node3D[3];
    private readonly Node3D _ball, _basket, _cup;
    private readonly DirectionalLight3D _sun;
    private readonly Node3D _house;

    internal MapScenery(SubViewport stage)
    {
        _house = stage.GetNode<Node3D>("House");
        _land = stage.GetNode<Node3D>("Ground");
        _sun = stage.GetNode<DirectionalLight3D>("Sun");
        _toys = new ToySets(_house.GetNode<Node3D>("Interior"));
        Garden();
        var meadow = stage.GetNode<Node3D>("Meadow");
        var orchard = stage.GetNode<Node3D>("Orchard");
        var pots = stage.GetNode<Node3D>("Pots");
        Island(orchard, 7.7f, 8.3f);
        Island(pots, 7.8f, 7.8f);
        Island(meadow, 7.85f, 9.8f);
        foreach (var place in new[] { Location.Orchard, Location.Pots })
        {
            var set = GD.Load<PackedScene>($"res://garden/{place}.tscn").Instantiate<Node3D>();
            var props = set.GetNode<Node3D>("Scenery");
            set.RemoveChild(props);
            set.Free();
            if (place == Location.Orchard) _toys.Orchard(props);
            else _toys.Pots(props);
            stage.GetNode<Node3D>(place.ToString()).AddChild(props);
            props.Scale = Vector3.One * (place == Location.Orchard ? 1.56f : 1.43f);
            props.Position = new(0,0.22f,4.35f);
            if (place == Location.Orchard)
            {
                foreach (string name in new[] { "AppleTree", "PearTree" })
                {
                    var tree = props.GetNode<Node3D>(name);
                    tree.Position = tree.Position with { X = tree.Position.X * 0.81f };
                    _trees.Add(tree);
                    foreach (var child in tree.GetChildren())
                    {
                        if (child is not MeshInstance3D fruit) continue;
                        fruit.Position += new Vector3(0,0.92f,0.83f);
                        fruit.Scale *= 1.56f;
                    }
                }
            }
        }
        Prop(pots, "flower", new(2,0.16f,4.1f), 1.4f);
        Prop(pots, "flower", new(3.2f,0.16f,3.8f), 1.2f);
        Prop(meadow, "fence", new(0,0.1f,-4.1f), 2.45f);
        Prop(meadow, "bush", new(4.5f,0,-3.3f), 2.45f);
        Prop(meadow, "mushroom", new(-4.4f,0,-3), 2.3f);
        _ball = Model(meadow,"ball/red_ball",Vector3.Zero,4.3f);
        _basket = Model(meadow,"care/basket",new(2.7f,0.23f,-1.2f),2.65f);
        for (int i = 0; i < 3; i++)
            _apples[i] = Model(meadow,"care/apple",new(2.7f+(i-1)*1.07f,i==1 ? 2.44f : 2,-1.2f),2.5f);
        _cup = Model(meadow,"care/cup",new(4.41f,0.88f,1.76f),2.85f);
    }

    internal static Node3D Model(Node3D root, string file, Vector3 at, float size)
    {
        var prop = GD.Load<PackedScene>("res://"+file+".glb").Instantiate<Node3D>();
        root.AddChild(prop);
        prop.Position = at;
        prop.Scale = Vector3.One * size;
        return prop;
    }

    internal void Refresh(WorldPreview preview)
    {
        _sun.LightColor = preview.Phase == DayPhase.Evening ? new("ffa777") : new("fff1d2");
        _sun.LightEnergy = preview.Phase switch { DayPhase.Morning => 0.83f, DayPhase.Day => 0.99f, _ => 0.55f };
        preview.LightWindows(_house, inside:true);
        _ball.Position = new(-3.89f+preview.Ball.X*0.38f,2.01f,-0.65f+preview.Ball.Z*0.72f);
        preview.Kitchen(_house);
        _basket.Visible = !preview.KitchenSeen;
        _cup.Visible = preview.CupAtHome && _basket.Visible && preview.Cup.Portions > 0;
        for (int i = 0; i < 3; i++) _apples[i].Visible = _basket.Visible && i < preview.Apples;
    }

    internal void Animate(float age)
    {
        for (int i = 0; i < _trees.Count; i++)
            _trees[i].Rotation = new(0,0,0.021f*Mathf.Sin(age*1.6f+i));
        for (int i = 0; i < _ripples.Length; i++)
            _ripples[i].Scale = new(0.82f+0.74f*Mathf.Sin(age*3+i*1.8f),0.065f,0.22f);
    }

    private void Island(Node3D zone, float width, float depth)
    {
        _toys.Orb(zone,"74a331",new(0,-0.12f,0),new(width*2.08f,0.42f,depth*2.08f));
        _toys.Orb(zone,"d6e36c",new(0,0.02f,0),new(width*2,0.35f,depth*2));
        _toys.Orb(zone,"98c541",new(0,0.15f,0),new(width*1.84f,0.34f,depth*1.84f));
        for (int i = 0; i < 8; i++)
        {
            var angle = 0.38f+0.34f*i;
            Prop(zone,"flower", new(Mathf.Cos(angle)*width*0.75f,0.1f,
                Mathf.Sin(angle)*depth*0.76f), 0.82f+i%3*0.28f);
        }
    }

    private void Garden()
    {
        _toys.Disc(_land,"7ca834",new(0,-0.51f,0),new(245,0.9f,245));
        _toys.Orb(_land,"ffdb8d",new(0,-0.09f,-1),new(22,0.49f,16));
        _toys.Orb(_land,"a5cb43",new(0,0.05f,-1),new(20,0.37f,14));
        Path(new(-16,-11),new(-11,-9),new(-8,3));
        Path(new(-16,10),new(-6,13),new(0,5.08f));
        Path(new(16,6),new(9,11),new(0,5.08f));
        for (int i = -10; i <= 10; i++)
            Tree(i*5, -31+Mathf.Sin(i*2.2f)*3, 1.55f+Mathf.Cos(i)*0.43f);
        for (int side = -1; side <= 1; side+=2)
        for (int i = -4; i <= 5; i++)
            Tree(side*(27+Mathf.Cos(i*2.8f)*2),i*6.4f,1.28f+0.36f*Mathf.Sin(i*3.5f));
        for (int i = -7; i <= 7; i++)
        {
            Prop(_land,"bush",new(i*4.4f,0,25.9f+Mathf.Cos(i)*2),3.7f+Mathf.Sin(i));
            Prop(_land,"flower",new(i*4.4f+0.6f,0,22.2f+Mathf.Cos(i)*2),1.85f);
        }
        for (int i = 0; i < 3; i++) Tree(13+i*3.9f,-16+i%2*4,1.56f-i*0.16f);
        for (int i = 0; i < 4; i++)
            _toys.Orb(_land,"ffe0ab",new(0,0.24f,1.12f+1.29f*i),new(3.2f-i*0.32f,0.29f,1.18f));
        for (int i = 0; i < 10; i++)
        {
            float angle = i*0.28f+0.32f;
            Prop(_land,"flower", new(Mathf.Cos(angle)*8.86f,0,Mathf.Sin(angle)*5.25f-1),1.25f+0.29f*Mathf.Cos(i*2));
        }
        Pond();
    }

    private void Path(Vector2 a, Vector2 control, Vector2 b)
    {
        for (int i = 0; i <= 23; i++)
        {
            float t = i/23f;
            Vector2 p = a.Lerp(control,t).Lerp(control.Lerp(b,t),t);
            _toys.Orb(_land,"f6bf7a",new(p.X,-0.09f,p.Y),new(2.35f,0.28f,2.35f));
        }
    }

    private void Tree(float x, float z, float size)
    {
        var tree = new Node3D { Position = new(x,0,z) };
        _land.AddChild(tree);
        Prop(tree,"tree",Vector3.Zero,size);
        Prop(_land,"bush",new(x-1,0,z+1.9f),1.5f*size);
        _trees.Add(tree);
    }

    private void Pond()
    {
        var water = new Node3D { Position = new(1,0,16.3f) };
        _land.AddChild(water);
        _toys.Orb(water,"ffe8ac",Vector3.Zero,new(15,0.45f,9.3f));
        _toys.Orb(water,"54cddd",new(0,0.1f,0),new(14.2f,0.48f,8.52f));
        _toys.Orb(water,"27a9cf",new(0,0.21f,0),new(11.9f,0.35f,6.7f));
        for (int side = -1; side<=1; side+=2)
        {
            Prop(water,"bush",new(side*5.7f,0,-2.36f),1.73f);
            Prop(water,"flower",new(side*4.74f,0.27f,-2.11f),1.44f);
            _toys.Disc(water,"6eaf38",new(side*3.4f,0.42f,1.85f),new(2.07f,0.09f,1.42f));
            Prop(water,"flower",new(side*3.4f,0.36f,1.85f),1.04f);
        }
        for (int i = 0; i < 6; i++)
        {
            _ripples[i] = _toys.Orb(water,"ddfffa",new(i*1.62f-4.1f,0.41f,1.65f*Mathf.Sin(i*2)),Vector3.One);
            Prop(water,"rocks",new((i<3?-1:1)*(4.7f+i%3),0,i%3*2.1f-2.2f),1.05f);
        }
    }
}
