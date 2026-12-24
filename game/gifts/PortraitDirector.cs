using Godot;
using Pets.Rules;

namespace Pets;

// Reconstruct the pose from the story, independently of later edits to the garden.
internal sealed class PortraitDirector
{
    private readonly GardenGuests _guests;
    private readonly ChangeStage _stage;
    private readonly DecorEditor _garden;
    private readonly Node3D _flower,_seed;
    private readonly Node3D _display=new() { Name="GiftModels" };
    private readonly Node3D[] _stock=new Node3D[3];
    private readonly Vector3 _tree;
    private readonly Vector3 _center;
    private readonly Node3D[] _dust=new Node3D[24];
    private Vector3 _destination;
    private float _visit,_lift;
    private Vector3 _departure;
    internal void Lift()
    {
        Visitor=0;
        _visit=0;
        _departure=_stage.Pet.Actor.GlobalPosition;
        _lift=1;
        _stage.Flight.Flap();
    }
    internal long Visitor { get; private set; }
    internal Vector2 SeedPoint => _stage.Lens.UnprojectPosition(_seed.GlobalPosition);

    internal PortraitDirector(ChangeStage stage,DecorEditor garden,WonderTree tree,LifeState life)
    {
        _stage=stage;
        _garden=garden;
        _tree=tree.GlobalPosition;
        _guests=new(stage.Lens.GetParent<Node3D>(),_tree,life);
        _center=_tree+new Vector3(0,0,3.98f);
        stage.Lens.GetParent().AddChild(_display);
        var toys=new ToySets(_display);
        _flower=PersonalFlower.Model(_display,toys,0,life.Color);
        _seed=new Node3D();
        _display.AddChild(_seed);
        toys.Orb(_seed,"ffc14a",Vector3.Zero,new(.6f,.87f,.62f));
        toys.Orb(_seed,"fff5a8",new(0,.09f,.23f),new(.25f,.46f,.19f));
        for(int i=-1;i<=1;i+=2)
            toys.Orb(_seed,"ace242",new(.14f*i,.44f,0),new(.46f,.22f,.19f)).Rotation=new(0,0,i*.65f);
        for(int i=0;i<3;i++) _stock[i]=PersonalFlower.Model(_display,toys,7+i);
        for(int i=0;i<_dust.Length;i++)
            _dust[i]=toys.Orb(_display,"fff499",Vector3.Zero,Vector3.One*.06f);
        _display.Hide();
    }

    internal void Invite(long owner,int spot)
    {
        _lift=0;
        Visitor=owner;
        _destination=_garden.Base(spot)+Vector3.Up*1.04f;
        _visit=4;
    }

    internal void Frame(LifeState life,float t,float dt,ChangeDirector panel,bool garden,bool reading,bool editing)
    {
        var phase=life.Phase;
        var lens=_stage.Lens;
        var actor=_stage.Pet.Actor;
        _display.Visible=phase>=LifePhase.Boxes;
        bool seed=phase==LifePhase.Seed && !editing;
        bool bloom=phase==LifePhase.PersonalFlower && !editing;
        bool photo=phase==LifePhase.Portrait || reading;
        _stage.Daisies.Visible=phase==LifePhase.FreeFlight;
        _garden.Visible=!(seed || bloom || photo);
        float approach=Mathf.SmoothStep(0,.72f,Mathf.Min(_visit,4-_visit));
        _guests.Update(garden || editing,t,life,Visitor,_destination,approach);
        _seed.Visible=seed;
        _flower.Visible=bloom || photo;
        var offer=life.Rewards?.Offer;
        for(int i=0;i<3;i++)
        {
            var toy=_stock[i];
            bool boxed=phase==LifePhase.Boxes && offer?.Boxes.Direct==true;
            bool won=phase==LifePhase.Gift && !editing && life.Rewards!.Grants[^1].Item==7+i;
            toy.Visible=boxed || won;
            if(!toy.Visible) continue;
            var p=boxed ? panel.Point(20+i) : panel.Size*.5f;
            float depth=3;
            float scale=lens.ProjectPosition(p+Vector2.Down*(boxed ? 123 : 194)*panel.ScaleUnit,depth)
                .DistanceTo(lens.ProjectPosition(p,depth));
            toy.GlobalPosition=lens.ProjectPosition(p,depth)-Vector3.Up*(.4f*scale);
            toy.Scale=Vector3.One*scale;
            toy.Rotation=new(0,.35f*Mathf.Sin(2*t),0);
        }
        var origin=_center;
        if(photo && life.Rewards!.Grants[^1].Photo is { Spot:>=0 } portrait)
            origin=_garden.Base(portrait.Spot)+Vector3.Right*.67f;
        for(int i=0;i<_dust.Length;i++)
        {
            var d=_dust[i];
            d.Visible=seed || bloom || photo;
            if(!d.Visible) continue;
            float angle=Mathf.Tau*i/_dust.Length+t*1.4f;
            float r=seed ? 2.6f-2.1f*Mathf.SmoothStep(0,1.8f,t) : 1.16f+.33f*Mathf.Sin(angle*3);
            d.Position=origin+new Vector3(r*Mathf.Cos(angle),1.2f+.72f*r*Mathf.Sin(angle),.19f*Mathf.Sin(angle*5));
            d.Scale=Vector3.One*(.04f+.021f*Mathf.Cos(4*angle));
        }
        actor.Visible=phase!=LifePhase.Boxes;
        if(garden || editing)
        {
            lens.LookAtFromPosition(_tree+new Vector3(0,10,12),_tree+new Vector3(0,0,3.7f));
            var pos=_tree+new Vector3(2.34f*Mathf.Sin(t),1.68f,1.9f+.48f*Mathf.Cos(t));
            _visit=Mathf.Max(0,_visit-dt);
            if (_visit==0) Visitor=0;
            if (Visitor==life.Story.Generation) pos=pos.Lerp(_destination,approach);
            if(_lift>0)
            {
                _lift=Mathf.Max(0,_lift-dt);
                pos=pos.Lerp(_departure,Mathf.SmoothStep(0,1,_lift))+Vector3.Up*(.64f*Mathf.Sin(Mathf.Pi*_lift));
            }
            actor.GlobalPosition=pos;
            actor.Scale=Vector3.One*.32f;
            return;
        }
        if(!seed && !bloom && !photo) return;
        var focus=origin+Vector3.Up*1.38f;
        lens.LookAtFromPosition(focus+new Vector3(0,1.09f,6.1f),focus);
        _seed.Position=_center+Vector3.Up*(1.12f+.07f*Mathf.Sin(4*t));
        _seed.Scale=Vector3.One*Mathf.Max(.001f,Mathf.SmoothStep(.6f,1.7f,t));
        float open=photo ? 1 : Mathf.SmoothStep(0,1.1f,t);
        _flower.Position=origin+Vector3.Right*(photo ? -.67f : 0);
        _flower.Scale=Vector3.One*Mathf.Max(.001f,open*1.59f);
        float arc=Mathf.Tau*Mathf.SmoothStep(0,1.8f,t);
        var land=photo ? new Vector3(.38f,1.61f,0) : new Vector3(0,1.74f,0);
        var above=new Vector3(1.16f*Mathf.Cos(arc),2.13f+.27f*Mathf.Sin(arc),.88f*Mathf.Sin(arc));
        actor.GlobalPosition=origin+(seed ? above : above.Lerp(land,open));
        actor.Scale=Vector3.One*(photo ? .49f : .37f);
        actor.Rotation=Vector3.Zero;
        _stage.Pet.Pose(1,bloom ? 1-.4f*open : 1,.09f*Mathf.Sin(4*t),0,0,1,0);
    }
}
