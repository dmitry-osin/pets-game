using Godot;
using Pets.Rules;
using System.Collections.Generic;

namespace Pets;

// A single face for the whole sequence. Only the fleece behind it changes silhouette.
internal sealed class ButterflyView
{
    internal Node3D Actor { get; } = new() { Name="FirstButterfly" };
    private readonly LeafPalette _leaf = new() { Name="Leaf", ButterflyFace=true, Position=new(.52f,-.96f,-.53f) };
    private readonly Node3D _thorax=new() { Name="Body" };
    private static readonly Vector3 Shoulder=new(0,-.41f,-.477f);
    private readonly Node3D[] _wings=[new(),new()];
    private readonly List<MeshInstance3D> _fleece=[];
    private readonly LeafFace.Shape _eyes=new("Blink"), _smile=new("Smile"), _mouth=new("Nibble");
    private readonly AnimationPlayer _clips;
    private readonly Node3D[] _hands = [new(),new()];
    private readonly ShaderMaterial _pattern = new() { Shader=GD.Load<Shader>("res://butterfly/Wing.gdshader") };

    internal ButterflyView(Node3D stage, LeafColor color)
    {
        stage.AddChild(Actor);
        var model=GD.Load<PackedScene>("res://leaf/leaf.glb").Instantiate<Node3D>();
        model.Name="Model";
        _leaf.AddChild(model);
        Actor.AddChild(_leaf);
        _leaf.SetVariant(color);
        _leaf.SetAge(10);
        _clips=model.GetNode<AnimationPlayer>("AnimationPlayer");
        foreach (MeshInstance3D part in model.FindChildren("*","MeshInstance3D",true,false))
        {
            string name=part.Name;
            if (name.StartsWith("Foot") || name.StartsWith("Plush")) _fleece.Add(part);
            if (!name.StartsWith("SoftFace")) continue;
            _eyes.Bind(part);
            _smile.Bind(part);
            _mouth.Bind(part);
        }
        var (paint,edge,light)=color switch
        {
            LeafColor.Spring=>("addc43","487336","ffdf54"),
            LeafColor.Summer=>("52d9b2","22797a","85ecfa"),
            _=>("ffad3b","b45339","ffda65")
        };
        _pattern.SetShaderParameter("base_tint",new Color(paint));
        _pattern.SetShaderParameter("edge_tint",new Color(edge));
        _pattern.SetShaderParameter("petals",new Color(light));
        Actor.AddChild(_thorax);
        var parts=GD.Load<PackedScene>("res://butterfly/butterfly.glb").Instantiate<Node3D>();
        var body=new ShaderMaterial { Shader=GD.Load<Shader>("res://butterfly/Velvet.gdshader") };
        body.SetShaderParameter("coat",new Color(paint));
        var honey=new StandardMaterial3D { AlbedoColor=new("ffcb69"), Roughness=.85f };
        var chest=Part("Thorax",_thorax,body,1);
        chest.Scale=new(1,1,1.88f);
        chest.Position=Vector3.Forward*.026f;
        for (int i=0;i<2;i++)
        {
            int side=2*i-1;
            var pivot=_wings[i];
            pivot.Name=i==0 ? "LeftWings" : "RightWings";
            Actor.AddChild(pivot);
            Part("Wing",pivot,_pattern,side);
            _thorax.AddChild(_hands[i]);
            _hands[i].Position=new(.134f*side,-.35f,.012f);
            Part("Hand",_hands[i],honey,side);
            Part("Foot",_thorax,honey,side).Position=new(.092f*side,-.80f,-.063f);
        }
        parts.Free();

        MeshInstance3D Part(string name,Node3D parent,Material material,int side)
        {
            var mesh=parts.GetNode<MeshInstance3D>(name).Mesh;
            var node=new MeshInstance3D { Name="Butterfly"+name+(side==-1 ? "L" : "R"), Mesh=mesh,
                MaterialOverride=material,Scale=new(side,1,1) };
            parent.AddChild(node);
            return node;
        }
    }

    internal void Crawl(bool moving)
    {
        _curling=false;
        if (moving) _clips.Play("Crawl");
        else _clips.Play("Idle",.35);
    }

    internal void Curl(float amount)
    {
        if (!_curling)
        {
            _clips.Play("CurlUp");
            _clips.Pause();
            _curling=true;
        }
        _clips.Seek(2.5*amount,true);
    }
    private bool _curling;

    internal void Pose(float growth,float spread,float flutter,float asleep,float yawn,float joy,float breath)
    {
        _eyes.Set(asleep);
        _mouth.Set(yawn);
        _smile.Set(joy);
        _leaf.Scale=Vector3.One*(1-.18f*growth+.016f*breath);
        _leaf.Position=new Vector3(.52f,-.96f,-.53f)*_leaf.Scale.X;
        foreach (var mesh in _fleece)
        {
            mesh.Visible=growth<1;
            mesh.Transparency=growth;
        }
        _pattern.SetShaderParameter("bloom",Mathf.SmoothStep(.35f,1,growth));
        _thorax.Visible=growth>0;
        // Grow the chest and the two wing roots around the same fixed shoulder.
        float size=Mathf.Max(.001f,growth);
        _thorax.Scale=Vector3.One*size;
        _thorax.Position=Shoulder*(1-size);
        for (int i=0;i<2;i++)
        {
            var wing=_wings[i];
            wing.Visible=growth>0;
            wing.Scale=Vector3.One*size*(.44f+.56f*spread);
            int side=i*2-1;
            wing.Position=Shoulder+Vector3.Right*(.068f*side*size);
            // Keep the leading edge behind the cheeks throughout the stroke.
            wing.Rotation=new(0,side*(.57f*(1-spread)+(.38f+.67f*flutter)*spread),0);
            _hands[i].Rotation=new(0,0,side*(-.46f+.29f*flutter));
        }
    }
}
