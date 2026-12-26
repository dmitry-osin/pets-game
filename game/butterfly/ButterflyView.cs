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
    private readonly Node3D[] _wings=[new(),new()];
    private readonly List<MeshInstance3D> _fleece=[];
    private readonly LeafFace.Shape _eyes=new("Blink"), _smile=new("Smile"), _mouth=new("Nibble");
    private readonly AnimationPlayer _clips;
    private readonly string _paint, _edge, _light;

    internal ButterflyView(Node3D stage, ToySets toys, LeafColor color)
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
        (_paint,_edge,_light)=color switch
        {
            LeafColor.Spring=>("addc43","487336","ffdf54"),
            LeafColor.Summer=>("52d9b2","22797a","85ecfa"),
            _=>("ffad3b","b45339","ffda65")
        };
        Actor.AddChild(_thorax);
        for (int j=0;j<4;j++)
            toys.Orb(_thorax,j%2==0 ? _paint : "ffe598",new(0,-.34f-j*.16f,-.11f),Vector3.One*(.44f-j*.057f));
        for (int i=0;i<2;i++)
        {
            int side=2*i-1;
            var pivot=_wings[i];
            Actor.AddChild(pivot);
            pivot.Position=new(.12f*side,-.26f,-.27f);
            Wing(toys,pivot,side);
            for (int j=0;j<2;j++)
            {
                var paw=toys.Orb(_thorax,"ffbb52",new(side*.22f,-.41f-j*.23f,.008f),new(.105f,.25f,.12f));
                paw.Rotation=new(0,0,side*(j==0 ? 1.15f : .52f));
            }
        }
    }

    private void Wing(ToySets toys,Node3D pivot,int side)
    {
        void Oval(string color,float x,float y,float z,float w,float h,float angle=0)
        {
            var oval=toys.Orb(pivot,color,new(side*x,y,z),new(w,h,.084f));
            oval.Rotation=new(0,0,side*angle);
        }
        foreach (bool top in new[]{true,false})
        {
            float x=top ? .84f : .71f, y=top ? .54f : -.27f, a=top ? .72f : -.44f;
            float w=top ? 1.94f : 1.48f, h=top ? 1.02f : .95f;
            Oval(_edge,x,y,0,w,h,a);
            Oval(_paint,x,y,.048f,w-.13f,h-.13f,a);
            Oval(_light,x*.96f,y,.087f,w*.74f,h*.65f,a);
            for (int j=-1;j<=1;j++)
                Oval(_paint,x*.58f,y*.58f+j*.14f,.131f,w*.62f,.036f,a+j*.24f);
            for (int j=0;j<3;j++)
            {
                float t=j*Mathf.Tau/3+.21f;
                Oval("fff6cb",x+.15f+.125f*Mathf.Cos(t),y+.125f*Mathf.Sin(t),.163f,.24f,.15f,t);
            }
            Oval("ffa624",x+.15f,y,.20f,.149f,.149f);
            for (int j=0;j<3;j++)
            {
                var tip=Vector2.Right.Rotated(a+(j-1)*.25f);
                Oval("fff4b0",x+tip.X*w*.386f,y+tip.Y*w*.386f,.118f,.096f,.096f);
            }
        }
    }

    internal void Crawl(bool moving)
    {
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
        _thorax.Visible=growth>0;
        _thorax.Scale=Vector3.One*Mathf.Max(.001f,growth);
        for (int i=0;i<2;i++)
        {
            var wing=_wings[i];
            wing.Visible=growth>0;
            wing.Scale=Vector3.One*Mathf.Max(.001f,growth*(.36f+.64f*spread));
            wing.Rotation=new(0,(i*2-1)*(.57f*(1-spread)+flutter),0);
        }
    }
}
