using Godot;
using Pets.Rules;
using System;
using System.Collections.Generic;

namespace Pets;

// Both the playable tree and the map use the same anchors and projection of story state.
public partial class WonderTree : Node3D
{
    private readonly Dictionary<StoryId,(Node3D Node,MemoryBloom Bloom)> _flowers = [];
    private readonly List<MeshInstance3D> _lights = [];
    private readonly List<StandardMaterial3D> _petals = [];
    private readonly List<StandardMaterial3D> _memories = [];
    private readonly Node3D[] _twigs = new Node3D[3];
    private ToySets _toys = null!;
    private Node3D _crown = null!;
    private Node3D _blooms = null!;
    private float _time;
    public int Stage { get; private set; }
    public bool Lit { get; private set; }
    public int Memories => _flowers.Count;
    public bool Evening { get; set; }

    internal void Build(ToySets toys)
    {
        _toys = toys;
        _crown = GetNode<Node3D>("Crown");
        _blooms = _crown.GetNode<Node3D>("Flowers");
        string[] names = ["Blossom","Dew","Star"];
        for (int i=0;i<3;i++)
        {
            var tip = _twigs[i] = GetNode<Node3D>(names[i]);
            var anchor = new Vector3((i-1)*.92f,2.38f,.46f);
            var delta = anchor-tip.Position;
            var stem = toys.Orb(tip,"a86232",delta/2,new(.18f,delta.Length()+.17f,.18f));
            stem.Quaternion = new(Vector3.Up,delta.Normalized());
            for (int side=-1;side<=1;side+=2)
                toys.Orb(tip,"88cd45",new(.22f*side,-.23f,.04f),new(.43f,.2f,.15f)).RotationDegrees=new(0,0,24*side);
            switch (i)
            {
                case 0:
                    for (int j=0;j<6;j++)
                    {
                        float a = j*Mathf.Tau/6;
                        Petal(tip,"ff82a1",new(.24f*Mathf.Sin(a),.24f*Mathf.Cos(a),0),new(.28f,.42f,.18f)).Rotation=new(0,0,-a);
                    }
                    Petal(tip,"ffcf35",new(0,0,.14f),Vector3.One*.35f);
                    break;
                case 1:
                    Petal(tip,"9aeb52",new(-.12f,.09f,0),new(.36f,.81f,.25f)).RotationDegrees=new(0,0,35);
                    Petal(tip,"68bf2a",new(.2f,.045f,-.1f),new(.32f,.63f,.22f)).RotationDegrees=new(0,0,-40);
                    Petal(tip,"76eeff",new(.05f,-.03f,.16f),new(.31f,.42f,.29f));
                    break;
                case 2:
                    AddStar(tip);
                    break;
            }
            tip.Hide();
        }
        var light = new StandardMaterial3D { AlbedoColor=new("fff594"),EmissionEnabled=true,
            Emission=new("ffdf35"),EmissionEnergyMultiplier=1.6f };
        for (int i=0;i<12;i++)
        {
            var mote = toys.Orb(this,"fff39c",Vector3.Zero,Vector3.One*.045f);
            mote.MaterialOverride = light;
            mote.Hide();
            _lights.Add(mote);
        }
        SetProcess(false);
    }

    private void AddStar(Node3D tip)
    {
        var gold = new StandardMaterial3D { AlbedoColor = new("ffcc30"), Emission = new("ffb617"),
            CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        _petals.Add(gold);
        var star = new ImmediateMesh();
        star.SurfaceBegin(Mesh.PrimitiveType.Triangles, gold);
        for (int i = 0; i < 10; i++)
        {
            Vector3 a = Rim(i), b = Rim(i + 1), center = new(0, 0, .17f);
            star.SurfaceSetNormal((b - center).Cross(a - center).Normalized());
            star.SurfaceAddVertex(center);
            star.SurfaceAddVertex(a);
            star.SurfaceAddVertex(b);
        }
        star.SurfaceEnd();
        tip.AddChild(new MeshInstance3D { Mesh = star });

        static Vector3 Rim(int i)
        {
            float angle = i * Mathf.Tau / 10;
            return new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0) * (i % 2 == 0 ? .53f : .23f);
        }
    }

    private MeshInstance3D Petal(Node3D tip,string tint,Vector3 at,Vector3 scale)
    {
        var node = _toys.Orb(tip,tint,at,scale);
        var material = new StandardMaterial3D { AlbedoColor=new(tint),Emission=new(tint),Roughness=.65f };
        _petals.Add(material);
        node.MaterialOverride = material;
        return node;
    }

    public void Present(string profile, long generation, int day, int color, bool ready, bool flew)
    {
        var growth = Growth.At(day,generation);
        Stage = (int)growth.Tree;
        _crown.Scale = Vector3.One*(growth.Tree switch
        {
            WonderStage.Sapling => .59f,
            WonderStage.Bloom => .79f,
            _ => 1f
        });
        _blooms.Visible = growth.Tree != WonderStage.Sapling;
        foreach (var tip in _twigs) tip.Visible = growth.Tree == WonderStage.Branches;
        Lit = ready && !flew && growth.Tree == WonderStage.Branches;
        foreach (var material in _petals) material.EmissionEnabled = Lit;
        bool lights = growth.Tree >= WonderStage.Fireflies;
        foreach (var mote in _lights) mote.Visible = lights;
        SetProcess(lights);
        var slot = MemorySlot.For(new(Guid.Parse(profile),generation),day,(LeafColor)color,flew);
        ShowMemory(slot);
    }

    private void ShowMemory(MemorySlot slot)
    {
        if (slot.Bloom == MemoryBloom.None) return;
        if (_flowers.TryGetValue(slot.Story,out var current))
        {
            if (current.Bloom>=slot.Bloom) return;
            current.Node.Hide();
            current.Node.QueueFree();
        }
        var branch = GetNode<Node3D>("Memory");
        var seat = branch.GetNode<Node3D>($"Bud{slot.Index}");
        var flower = new Node3D { Position = new(0,.39f*slot.Branch,0) };
        seat.AddChild(flower);
        _flowers[slot.Story] = (flower,slot.Bloom);
        string tint = slot.Color switch { LeafColor.Spring=>"d5ff62",LeafColor.Summer=>"58efbd",_=>"ffac40" };
        var material = new StandardMaterial3D { AlbedoColor=new(tint),Emission=new(tint) };
        if (slot.Bloom == MemoryBloom.Permanent)
        {
            material.EmissionEnabled = true;
            _memories.Add(material);
        }
        if (slot.Bloom == MemoryBloom.Bud)
            _toys.Orb(flower,tint,Vector3.Zero,new(.22f,.36f,.22f)).MaterialOverride = material;
        else
        {
            for (int i=0;i<5;i++)
            {
                float a=i*Mathf.Tau/5;
                var petal = _toys.Orb(flower,tint,new(.155f*Mathf.Sin(a),.155f*Mathf.Cos(a),0),new(.18f,.31f,.16f));
                petal.Rotation = new(0,0,-a);
                petal.MaterialOverride = material;
            }
            _toys.Orb(flower,"ffce57",new(0,0,.09f),Vector3.One*.21f);
        }
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _time += (float)delta;
        for (int i=0;i<_lights.Count;i++)
        {
            float t = _time*.76f+i*2.39f;
            _lights[i].Position = new(2.72f*Mathf.Sin(t),1.88f+.76f*Mathf.Sin(t*1.76f+i),1.3f+.55f*Mathf.Cos(t));
            _lights[i].Scale = Vector3.One*(.04f+.021f*Mathf.Sin(t*4));
        }
        if (Lit)
        {
            float glow = .66f+.32f*Mathf.Sin(_time*3);
            foreach (var material in _petals) material.EmissionEnergyMultiplier = glow;
        }
        foreach (var material in _memories) material.EmissionEnergyMultiplier = Evening ? 1.1f : .45f;
    }
}
