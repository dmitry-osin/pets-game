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
    private GroveArt _art = null!;
    private readonly List<ShaderMaterial> _memories = [];
    private readonly Node3D[] _twigs = new Node3D[3];
    private Node3D _crown = null!;
    private Node3D _blooms = null!;
    private float _time;
    public int Stage { get; private set; }
    public bool Lit { get; private set; }
    public int Memories => _flowers.Count;
    public bool Evening { get; set; }

    internal void Build(ToySets toys)
    {
        _crown = GetNode<Node3D>("Crown");
        _blooms = _crown.GetNode<Node3D>("Flowers");
        string[] names = ["Blossom","Dew","Star"];
        for (int i=0;i<3;i++)
        {
            _twigs[i] = GetNode<Node3D>(names[i]);
            _twigs[i].Hide();
        }
        _art = new GroveArt(_twigs);
        foreach (var center in new Vector3[] { new(-2.51f,3.23f,.84f),new(-1.58f,3.69f,1.12f),
            new(-.85f,3.49f,1.32f),new(.87f,3.64f,1.31f),new(1.77f,3.37f,1.17f),new(2.5f,3.27f,.95f) })
            _art.Flower(_blooms,"ffab96",.62f).Position=center;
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

    private StandardMaterial3D? _wood;
    private bool _highlight;
    internal bool Highlight
    {
        get => _highlight;
        set
        {
            if (_highlight==value) return;
            _highlight=value;
            if (_wood!=null) _wood.EmissionEnabled=value;
            foreach (var material in _memories)
                material.SetShaderParameter("glow",value ? 1.05f : Evening ? .78f : .18f);
        }
    }

    private void BuildBough()
    {
        if (_wood!=null) return;
        _wood=new StandardMaterial3D { AlbedoColor=new("9f572d"),Emission=new("ffc045") };
        var stem=GetNode<Node3D>("Memory");
        for (int i=0;i<7;i++)
        {
            var a=stem.GetNode<Node3D>($"Bud{i}").Position;
            var b=stem.GetNode<Node3D>($"Bud{i+1}").Position;
            var below=new Vector3(0,-.08f,-.09f);
            var twig=_art.Stem(stem,a+below,b+below,.6f);
            twig.MaterialOverride=_wood;
        }
    }

    internal Vector3 Seat(int i) => GetNode<Node3D>($"Memory/Bud{i}").GlobalPosition;

    internal void RestoreBranch(LifeState life, int day, int selected=0)
    {
        long count=life.Story.Generation-1;
        int branch=selected!=0 ? selected : VisitorsBook.BranchOf(life.Egg!=null && count>0 ? count : count+1);
        foreach (var flower in _flowers.Values)
        {
            flower.Node.Hide();
            flower.Node.QueueFree();
        }
        _flowers.Clear();
        _memories.Clear();
        var story=life.Story;
        if (count>0) BuildBough();
        for (long i=(branch-1L)*8+1;i<=Math.Min(count,branch*8L);i++)
        {
            var grant=life.Rewards!.Grants[i-1];
            ShowMemory(MemorySlot.For(grant.Offer.Story,10,grant.Color,true));
        }
        Present(story.ProfileId.ToString(),story.Generation,day,(int)life.Color,life.Readiness.Ready,false,
            selected==0 && life.Egg==null && branch==VisitorsBook.BranchOf(story.Generation));
        if (selected!=0)
        {
            _blooms.Hide();
            foreach (var tip in _twigs) tip.Hide();
        }
        Highlight=false;
    }

    public void Present(string profile, long generation, int day, int color, bool ready, bool flew) =>
        Present(profile,generation,day,color,ready,flew,true);

    private void Present(string profile,long generation,int day,int color,bool ready,bool flew,bool current)
    {
        var growth = Growth.At(day,generation);
        Stage = (int)growth.Tree;
        _crown.Scale = Vector3.One*(growth.Tree switch
        {
            WonderStage.Sapling => .59f,
            WonderStage.Bloom => .79f,
            _ => 1f
        });
        _blooms.Visible = growth.Tree != WonderStage.Sapling && generation==1 && !flew;
        foreach (var tip in _twigs) tip.Visible = growth.Tree == WonderStage.Branches;
        Lit = ready && !flew && growth.Tree == WonderStage.Branches;
        _art.Animate(_time,Lit);
        bool lights = growth.Tree >= WonderStage.Fireflies;
        foreach (var mote in _lights) mote.Visible = lights;
        SetProcess(lights);
        if (!current) return;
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
        BuildBough();
        var branch = GetNode<Node3D>("Memory");
        var seat = branch.GetNode<Node3D>($"Bud{slot.Index}");
        var flower = new Node3D();
        seat.AddChild(flower);
        _flowers[slot.Story] = (flower,slot.Bloom);
        string tint = slot.Color switch { LeafColor.Spring=>"d5ff62",LeafColor.Summer=>"58efbd",_=>"ffac40" };
        bool bud=slot.Bloom==MemoryBloom.Bud;
        var part=_art.Flower(flower,tint,bud ? 1f : .65f,bud);
        if (slot.Bloom==MemoryBloom.Permanent)
            _memories.Add((ShaderMaterial)part.MaterialOverride);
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
        if (Stage==(int)WonderStage.Branches) _art.Animate(_time,Lit);
        foreach (var material in _memories) material.SetShaderParameter("glow",Highlight ? 1.05f : Evening ? .78f : .18f);
    }
}
