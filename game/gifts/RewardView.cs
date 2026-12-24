using Godot;
using Pets.Rules;
using System;

namespace Pets;

internal sealed class RewardView
{
    private readonly ChangeDirector _c;
    private readonly WorldSession _session;
    private readonly CollectionView _collection;
    private readonly DecorEditor _garden;
    private readonly Action<string> _cue;
    private readonly WorldStage _world;
    private readonly ChangeStage _stage;
    private readonly PortraitDirector _portrait;
    private LifeState Life=>_session.State.Life!;
    private RewardLedger Book { get; set; }=RewardLedger.Empty;
    private float U=>_c.ScaleUnit;
    private Vector2 Size=>_c.Size;
    private bool _reading,_shelf;
    private int _try=-1,_down;
    private float _time,_hold,_quiet;
    private LifePhase _shown;
    private Vector2 _press;
    private RewardOffer? _pressedOffer;
    internal bool Reading=>_reading;
    private bool Garden=>_shown==LifePhase.StoryEnd && !_reading;
    private int Gift=>Book.Grants[^1].Item;
    internal long Visitor=>_portrait.Visitor;
    internal int Hover=>_garden.Hover;
    internal int OutfitCode=>(int)_collection.Wear.Ball+(_collection.Wear.Quilt ? 4 : 0)+
        (_collection.Wear.Rug ? 8 : 0)+(_collection.Wear.Lamp ? 16 : 0);

    internal RewardView(ChangeDirector c,WorldSession session,WorldStage world,ChangeStage stage,WonderTree tree,
        DecorEditor garden,CollectionView collection,Action<string> cue)
    {
        _c=c;
        _session=session;
        _world=world;
        _stage=stage;
        _garden=garden;
        _collection=collection;
        _cue=cue;
        _portrait=new(stage,garden,tree,Life);
    }

    internal void Enter(LifePhase phase)
    {
        Book=Life.Rewards ?? RewardLedger.Empty;
        _time=0;
        _shown=phase;
        _reading=phase==LifePhase.StoryEnd && !Book.Editing;
        _shelf=false;
        _garden.Close();
        _garden.Update(Book,WorldClock.PhaseAt(_session.State.ActiveSeconds)==DayPhase.Evening,0);
        if(Book.Editing) _garden.Open(default);
        _collection.Apply(Book.Wear);
        if(phase==LifePhase.Boxes)
        {
            var ball=_world.Layout.Resolve(Location.Meadow).Ball!;
            // The meadow is offset from the camera while the grove is active.
            ball.Position=new(_session.State.Ball.X,ball.Radius,_session.State.Ball.Z);
            _world.Map.Preview.Walls(_session.State.Pictures);
            _world.Album.Restore(_session.State.Album,_session.State.Pictures);
            _cue("N18");
        }
        if(phase==LifePhase.Gift) _cue("M08");
        if(phase==LifePhase.Seed) _cue("N19");
        if(phase==LifePhase.PersonalFlower) _cue("N20");
    }

    internal void Tick(float dt)
    {
        Book=Life.Rewards ?? RewardLedger.Empty;
        _time+=dt;
        _garden.Update(Book,WorldClock.PhaseAt(_session.State.ActiveSeconds)==DayPhase.Evening,dt);
        if (!Garden || _garden.Editing || _shelf || _try>=0 || _down!=0) _quiet=0;
        else if ((_quiet+=dt)>=5)
        {
            _session.OfferEgg();
            return;
        }
        if(Garden && !_garden.Editing && _down>=50 && (_hold+=dt)>.38f)
        {
            int from=_down-50;
            _down=0;
            Edit(_garden.At(from).Kind,from);
        }
        _portrait.Frame(Life,_time,dt,_c,Garden,_reading,_garden.Editing);
        if(_try>=0) _collection.Frame(_stage.Lens,_try);
        _garden.Project(_stage.Lens,Size,U);
    }

    internal Vector2 Point(int id)
    {
        var mid=Size*.5f;
        Vector2 Bottom(float x)=>new(mid.X+x*U,Size.Y-92*U);
        return id switch
        {
            >=20 and <=22=>mid+Vector2.Right*(id-21)*284*U,
            23=>Bottom(-164),24=>Bottom(164),25=>_portrait.SeedPoint,26=>Bottom(_garden.Editing ? 443 : 198),
            27=>Bottom(-377),28=>Bottom(377),29=>Bottom(0),
            >=30 and <=36=>mid+new Vector2(id<34 ? (id-31.5f)*186 : (id-35)*186,id<34 ? -106 : 76)*U,
            >=37 and <=39=>Bottom(-270+(id-37)*125),40=>Bottom(164),41=>Bottom(327),
            42=>Bottom(-439),43=>Bottom(73),44=>Bottom(255),
            >=50 and <80=>_garden.Point(id-50),
            _=>Bottom(-210)
        };
    }

    private bool Enabled(int id)
    {
        if(_try>=0) return id is 5 or 26;
        if(_shelf) return id==5 || id is >=30 and <=36 && (id==30 || Book.Owns(id-30));
        if(_garden.Editing) return _garden.Button(id);
        return _shown switch
        {
            LifePhase.Boxes=>id==5 || id is >=20 and <=22,
            LifePhase.Gift=>_time>.45f && id is 23 or 24,
            LifePhase.Seed=>_time>1.55f && id==25,
            LifePhase.PersonalFlower=>_time>1.1f && id is 23 or 24,
            LifePhase.Portrait=>_time>1.3f && id==26,
            LifePhase.StoryEnd=>_reading ? id==5 : id is 27 or 28 or 29,
            _=>false
        };
    }

    private int Hit(Vector2 at)
    {
        for(int i=5;i<=44;i++)
        {
            if(!Enabled(i)) continue;
            float radius=i switch { >=20 and <=22=>124,25=>96,>=30 and <=36=>78,43 or 44=>32,_=>58 };
            if(at.DistanceTo(_c.Point(i))<=radius*U) return i;
        }
        if(_try>=0 || _shelf || !(Garden || _garden.Editing)) return 0;
        int spot=_garden.Hit(at);
        if(!_garden.Editing)
        {
            float near=at.DistanceTo(_stage.Point);
            if(near<42*U && (spot<0 || near<at.DistanceTo(_garden.Point(spot)))) return 8;
        }
        return spot<0 ? 0 : spot+50;
    }

    internal void Release()
    {
        _down=0;
        _pressedOffer=null;
    }

    internal void Interrupt()
    {
        Release();
        if(_garden.Editing) _garden.Clear();
    }

    internal bool Back()
    {
        bool selected=_garden.HasSelection;
        Interrupt();
        if(_try>=0) { _collection.Close(Book.Wear); _try=-1; }
        else if(_shelf) _shelf=false;
        else if(_garden.Editing)
        {
            if(!selected) { _garden.Close(); Publish(Book with { Editing=false }); }
        }
        else if(_reading) _reading=false;
        else if(_shown==LifePhase.Boxes) _session.ChangeLife(RewardLedger.Back);
        else return false;
        return true;
    }

    internal bool Handle(InputEventMouse mouse)
    {
        var at=mouse.Position;
        if (mouse is InputEventMouseButton) _quiet=0;
        if(mouse is InputEventMouseMotion)
        {
            if(_garden.Editing) _garden.Move(at);
            else if(at.DistanceTo(_press)>22*U) _down=0;
            return false;
        }
        int id=Hit(at);
        if(mouse.IsActionPressed("primary"))
        {
            _down=mouse is InputEventMouseButton { DoubleClick:true } ? 0 : id;
            _press=at;
            _pressedOffer=Book.Offer;
            _hold=0;
            if(_garden.Editing && _down>0) _garden.Down(id,at);
        }
        if(!mouse.IsActionReleased("primary")) return true;
        int down=_down;
        _down=0;
        if(_garden.Editing && down!=0)
        {
            var next=_garden.Up(id,down,at);
            if(next!=Book) Publish(next);
            if(id==down && id==26) { _garden.Close(); Continue(); }
            if(id==down && id==42) Back();
            return true;
        }
        if(down!=0 && down==id && at.DistanceTo(_press)<22*U) Select(id);
        return true;
    }

    private void Edit(Ornament kind,int from=-1)
    {
        _garden.Open(kind,from);
        _portrait.Frame(Life,_time,0,_c,Garden,_reading,true);
        _garden.Project(_stage.Lens,Size,U);
        Publish(Book with { Editing=true });
    }

    private void Publish(RewardLedger next) =>
        _session.ChangeLife(w=>w with { Life=w.Life! with { Rewards=next } });

    private void Continue()
    {
        if(_shown==LifePhase.Gift) _session.ChangeLife(RewardLedger.Store);
        else if(_shown==LifePhase.PersonalFlower) _session.ChangeLife(RewardLedger.Pose);
        else if(Book.Editing) Publish(Book with { Editing=false });
    }

    private void Preview(int item)
    {
        _try=item;
        var proposal=RewardLedger.Equip(_session.State,item);
        _collection.Preview(item,proposal.Life!.Rewards!.Wear);
    }

    private void Select(int id)
    {
        if(id==5) { Back(); return; }
        if(id==8) { _portrait.Lift(); return; }
        if(id is >=20 and <=22 && _pressedOffer!=null)
        {
            var offer=_pressedOffer;
            int roll=offer.Boxes.Direct ? 0 : Random.Shared.Next();
            _session.ChangeLife(w=>RewardLedger.Choose(w,offer,id-20,roll));
            return;
        }
        if(id==25) { _session.ChangeLife(RewardLedger.Bloom); return; }
        if(id==23) { Continue(); return; }
        if(id==24)
        {
            if(_shown==LifePhase.PersonalFlower) Edit(new(0,Life.Story.Generation));
            else if(Gift>=7) Edit(new(Gift,0));
            else Preview(Gift);
            return;
        }
        if(id==26)
        {
            if(_try>=0)
            {
                int item=_try;
                _try=-1;
                _session.ChangeLife(w=>{
                    var equipped=RewardLedger.Equip(w,item);
                    return _shown==LifePhase.Gift ? RewardLedger.Store(equipped) : equipped;
                });
                _collection.Close(Life.Rewards!.Wear);
            }
            else _session.ChangeLife(RewardLedger.Finish);
            return;
        }
        if(id==27) _shelf=true;
        if(id==28) Edit(default);
        if(id==29) _reading=true;
        if(id is >=30 and <=36) Preview(id-30);
        if(id>=50)
        {
            var kind=_garden.At(id-50).Kind;
            if(kind.Item==7) Publish(GardenLayout.Toggle(Book,id-50));
            if(kind.Owner>0) _portrait.Invite(kind.Owner,id-50);
        }
    }

    internal void Draw()
    {
        var mid=Size*.5f;
        void Badge(int id,FinishIcon icon,float r=53) => FinishDrawing.Badge(_c,_c.Point(id),U*r,icon);
        if(_try>=0) { Badge(5,FinishIcon.Return); Badge(26,FinishIcon.Done); return; }
        if(_shelf)
        {
            _c.DrawRect(new Rect2(Vector2.Zero,Size),new Color("31224b93"));
            for(int i=0;i<7;i++)
            {
                var p=Point(30+i);
                bool on=i<=3 ? (int)Book.Wear.Ball==i : i==4 ? Book.Wear.Quilt : i==5 ? Book.Wear.Rug : Book.Wear.Lamp;
                if(on) _c.DrawCircle(p,81*U,new Color("a6f958"));
                BoxesView.Icon(_c,p,69*U,i);
                if(!Enabled(i+30)) _c.DrawCircle(p,70*U,new Color("453855b8"));
            }
            Badge(5,FinishIcon.Return);
            return;
        }
        if(_garden.Editing)
        {
            _garden.Draw(_c,U);
            Badge(26,FinishIcon.Done);
            Badge(42,FinishIcon.Return);
            if(_garden.Button(41)) Badge(41,FinishIcon.Clear,42);
            if(_garden.Button(43))
            {
                for(int i=43;i<=44;i++)
                {
                    var p=Point(i);
                    _c.DrawCircle(p,27*U,new Color("fff3bc"));
                    float sign=i==43 ? -1 : 1;
                    _c.DrawColoredPolygon([p+new Vector2(13*sign,0)*U,p+new Vector2(-9*sign,14)*U,
                        p+new Vector2(-9*sign,-14)*U],new Color("834733"));
                }
            }
            return;
        }
        if(_shown==LifePhase.Boxes)
        {
            var plan=Book.Offer!.Boxes;
            _c.DrawRect(new Rect2(Vector2.Zero,Size),new Color(plan.Direct ? "31224b28" : "31224b78"));
            for(int i=0;i<3;i++) BoxesView.Box(_c,Point(20+i),U,i,plan);
            Badge(5,FinishIcon.Return);
        }
        if(_shown==LifePhase.Gift)
        {
            if(Gift<7) BoxesView.Icon(_c,mid,115*U,Gift);
            for(int i=0;i<18;i++)
            {
                var dir=Vector2.Right.Rotated(_time*.32f+i*Mathf.Tau/18);
                _c.DrawCircle(mid+dir*(144+17*Mathf.Sin(3*_time+i))*U,6*U,new Color("ffed94"));
            }
        }
        if(Enabled(23)) { Badge(23,FinishIcon.Book); Badge(24,FinishIcon.Leaf); }
        if(Enabled(26)) Badge(26,FinishIcon.Done);
        if(_reading)
        {
            _c.DrawRect(new Rect2(mid-new Vector2(341,254)*U,new Vector2(682,508)*U),new Color("ffebbb"),false,11*U,true);
            BoxesView.Icon(_c,mid+new Vector2(306,210)*U,63*U,Gift);
            Badge(5,FinishIcon.Return);
        }
        if(Garden)
        {
            BoxesView.Icon(_c,Point(27),56*U,13);
            BoxesView.Icon(_c,Point(28),56*U,12);
            Badge(29,FinishIcon.Book);
        }
    }
}
