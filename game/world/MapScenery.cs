using Godot;
using Pets.Rules;
using System.Collections.Generic;
using static Pets.ToySets;

namespace Pets;

// Only visual props live in the diorama. Use the same toy geometry as the playable sets.
internal sealed class MapScenery
{
    internal static readonly Vector2 GroveRadius = new(7.65f, 8);
    private readonly OrchardView _orchard = null!;
    private readonly PotView[] _pots = new PotView[4];
    private readonly ToySets _toys;
    private readonly Node3D _land;
    private readonly List<Node3D> _trees = [];
    private readonly Node3D _can, _waterfall, _foam;
    private readonly Node3D _ball, _basket, _cup, _picnic = null!;
    private readonly Node3D _house;

    internal MapScenery(SubViewport stage)
    {
        _house = stage.GetNode<Node3D>("House");
        _land = stage.GetNode<Node3D>("Ground");
        _toys = new ToySets(_house.GetNode<Node3D>("Interior"));
        var grove = stage.GetNodeOrNull<Node3D>("Grove");
        Garden(grove != null);
        if (grove != null)
        {
            Island(grove, GroveRadius.X, GroveRadius.Y);
            var tree = new WonderTree { Name = "WonderTree", Position = new(0, .2f, -2.35f), Scale = Vector3.One * 1.65f };
            grove.AddChild(tree);
            GroveView.Tree(tree, _toys);
            Path(new(16,-11), new(11,-10), new(8,-5));
            Path(new(16,-10), new(19,-4), new(16,5));
        }
        _waterfall = Model(_land,"garden/spring",new(1,.17f,16.3f),1.85f);
        _waterfall.GetNode<Node3D>("LeftPath").Hide();
        _waterfall.GetNode<Node3D>("RightPath").Hide();
        _foam = _waterfall.GetNode<Node3D>("Foam");
        _can = Model(_land, "garden/can", Vector3.Zero, 2.3f);
        CanView.TintGauge(_can);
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
            if (place == Location.Orchard) _orchard = (OrchardView)props;
            else for (int i=0;i<4;i++) _pots[i] = props.GetNode<PotView>("Pot"+(i+1));
            stage.GetNode<Node3D>(place.ToString()).AddChild(props);
            props.Scale = Vector3.One * (place == Location.Orchard ? 1.56f : 1.43f);
            props.Position = new(0,0.22f,4.35f);
            if (place == Location.Orchard)
            {
                // Leave a gap between the pear crown and the cap of the house.
                props.Position += Vector3.Left*1.52f;
                // The island is domed. Lift the cloth clear of the grass and keep it inside the rim.
                var blanket = (Node3D)props.GetNode("Bench").FindChild("Blanket",true,false);
                blanket.Position += new Vector3(-.72f,.063f,0);
                _picnic = Model(props,"care/basket",new(2.14f,.105f,-1.42f),1.2f);
                _picnic.Name = "PicnicBasket";
                foreach (string name in new[] { "AppleTree", "PearTree" })
                {
                    var tree = props.GetNode<Node3D>(name);
                    tree.Position = new(tree.Position.X*.81f,tree.Position.Y,tree.Position.Z-.96f);
                    _trees.Add(tree);
                }
            }
        }
        Prop(pots, "flower", new(2,0.16f,4.1f), 1.4f);
        Prop(pots, "flower", new(3.2f,0.16f,3.8f), 1.2f);
        Prop(meadow, "fence", new(0,0.1f,-4.1f), 2.45f);
        Prop(meadow, "bush", new(4.5f,0,-3.3f), 2.45f);
        Prop(meadow, "mushroom", new(-4.4f,0,-3), 2.3f);
        _ball = Model(meadow,"ball/red_ball",Vector3.Zero,2.8f);
        _basket = Model(meadow,"care/basket",new(2.7f,0.23f,-1.2f),2.65f);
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
        CollectionView.Pattern(_ball.GetNode<MeshInstance3D>("StarBall"),(int)preview.Wear.Ball);
        _ball.Position = new(-2.65f+preview.Ball.X*.58f,1.52f,.58f+preview.Ball.Z*.88f);
        preview.Furnish(_house);
        for (int i=0; i<4; i++) _pots[i].Render(preview.Garden.At(i));
        _orchard.Render(preview.Orchard);
        preview.FillBasket(_picnic);
        _basket.Visible = !preview.KitchenSeen;
        _cup.Visible = preview.CupAtHome && _basket.Visible && preview.Cup.Portions > 0;
        if (_cup.Visible) preview.FillCup(_cup);
        if (_basket.Visible) preview.FillBasket(_basket);
        var can = preview.Can;
        _can.Visible = can.Site != GardenSite.Outside && !can.Selected;
        if (!_can.Visible) return;
        _can.Position = can.Site switch
        {
            GardenSite.Pots => new(-12.15f,.34f,12),
            GardenSite.Orchard => new(-20,.34f,-10.65f),
            _ => _waterfall.Position + new Vector3(can.Docked ? 2.8f : -3.9f,.23f,3.8f)
        };
        for (int i = 0; i < 4; i++)
        {
            _can.GetNode<MeshInstance3D>($"Drop{i}").Transparency = i < can.Portions ? 0 : .82f;
            _can.GetNode<Node3D>($"Shine{i}").Visible = i < can.Portions;
        }
        CanView.SetLevel(_can.GetNode<Node3D>("Water"),can.Portions/(double)WaterFill.Capacity);
    }

    internal void Animate(float age)
    {
        for (int i = 0; i < _trees.Count; i++)
            _trees[i].Rotation = new(0,0,0.021f*Mathf.Sin(age*1.6f+i));
        _foam.Scale = Vector3.One*(1 + .045f*Mathf.Sin(age*7));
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

    private void Garden(bool hasGrove)
    {
        _toys.Disc(_land,"7ca834",new(0,-0.51f,0),new(245,0.9f,245));
        _toys.Orb(_land,"ffdb8d",new(0,-0.09f,-1),new(22,0.49f,16));
        _toys.Orb(_land,"a5cb43",new(0,0.05f,-1),new(20,0.37f,14));
        Path(new(-16,-11),new(-11,-9),new(-8,3));
        Path(new(-16,10),new(-6,13),new(0,5.08f));
        Path(new(16,6),new(10,2.6f),new(3,3.6f));
        for (int i = -10; i <= 10; i++)
            Tree(i*5, -31+Mathf.Sin(i*2.2f)*3, 1.55f+Mathf.Cos(i)*0.43f);
        for (int side = -1; side <= 1; side+=2)
        for (int i = -4; i <= 5; i++)
        {
            float gap = side < 0 && i is -2 or -1 ? 5 : 0;
            Tree(side*(27+gap+Mathf.Cos(i*2.8f)*2),i*6.4f,1.28f+0.36f*Mathf.Sin(i*3.5f));
        }
        for (int i = -7; i <= 7; i++)
        {
            Prop(_land,"bush",new(i*4.4f,0,25.9f+Mathf.Cos(i)*2),3.7f+Mathf.Sin(i));
            Prop(_land,"flower",new(i*4.4f+0.6f,0,22.2f+Mathf.Cos(i)*2),1.85f);
        }
        if (!hasGrove)
            for (int i = 0; i < 3; i++) Tree(13+i*3.9f,-16+i%2*4,1.56f-i*0.16f);
        for (int i = 0; i < 4; i++)
            _toys.Orb(_land,"ffe0ab",new(0,0.24f,1.12f+1.29f*i),new(3.2f-i*0.32f,0.29f,1.18f));
        for (int i = 0; i < 10; i++)
        {
            float angle = i*0.28f+0.32f;
            Prop(_land,"flower", new(Mathf.Cos(angle)*8.86f,0,Mathf.Sin(angle)*5.25f-1),1.25f+0.29f*Mathf.Cos(i*2));
        }
        _toys.Orb(_land,"ffe8ac",new(1,-.03f,16.3f),new(14.4f,.4f,9.3f));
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
}
