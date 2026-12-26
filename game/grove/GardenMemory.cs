using Godot;
using Pets.Rules;
using System;

namespace Pets;

public partial class GardenMemory : Control
{
    private WorldStage _world=null!;
    private WorldSession _session=null!;
    private SaveCoordinator _saves=null!;
    private WonderTree _tree=null!;
    private DecorEditor _decor=null!;
    private ButterflyVisitors _friends=null!;
    private readonly Camera3D _close = new() { Fov=32 };
    private Camera3D _view=null!;
    private VisitorsBook _initial=null!;
    private WorldHud _hud=null!;
    private int _down, _hover, _page=-1;
    private long _reading, _replace;
    private bool _locked, _available, _toys;
    private bool _hasToys;
    private bool ToyButton => Life.Phase==LifePhase.Living && _hasToys;
    private Vector2 _press;
    private Vector3 _destination;
    private float _age, _visit;
    private PetName _name;
    private bool _unavailable;
    private LifeState Life => _session.State.Life!;
    private VisitorsBook Book => Life.Visitors ?? _initial;
    private RewardLedger Items => Life.Rewards!;
    private float U => Mathf.Min(Size.X/1100,Size.Y/740);
    private int Last => VisitorsBook.BranchOf(Life.Story.Generation-1);
    public string Caption
    {
        get
        {
            if (_unavailable) return "…";
            var name=_name!=PetName.None ? _name : Life.Shelf?.For(Reading).LateName ?? PetName.None;
            return name==PetName.None ? "Бабочка" : PetNames.Caption(name);
        }
    }
    public int Friends => _friends.Count;
    public long Guest => Book.Guest;
    public long Reading => Book.Reading;
    public int Branch => Book.Branch;
    public bool Highlighted => _tree.Highlight;
    internal bool Modal => Book.Branch!=0 || Book.Reading!=0;

    internal void Bind(WorldStage world,WorldSession session,SaveCoordinator saves,WonderTree tree,DecorEditor decor)
    {
        _world=world;
        _session=session;
        _saves=saves;
        _tree=tree;
        _decor=decor;
        _initial=VisitorsBook.For(Life);
        _friends=new(tree,world.Pet);
        _hasToys=Items.Owns(1) || Items.Owns(2) || Items.Owns(3);
        _hud=world.GetNode<WorldHud>("../WorldHud");
        world.AddChild(_close);
        if (Items.Editing && Book.Garden) _decor.Open(default);
    }

    private void Publish(VisitorsBook book,RewardLedger? items=null)
    {
        _session.ChangeLife(s=>s with { Life=Life with { Visitors=book,Rewards=items ?? Items } });
    }

    private void Lock(bool locked)
    {
        if (_locked==locked) return;
        _locked=locked;
        if (locked) _world.Pointer.Interrupt();
        _world.ProcessMode=_hud.ProcessMode=locked ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        _hud.Visible=!locked;
        _world.GetNode<CanvasLayer>("Loupe").Visible=!locked;
        _world.GetNode<CanvasLayer>("Wish").Visible=!locked;
    }

    internal void Tick(float dt, Camera3D? lens,bool free)
    {
        Size=GetViewportRect().Size;
        _age+=dt;
        _visit=Mathf.Max(0,_visit-dt);
        if (lens!=null)
        {
            _view=lens;
            lens.Fov=Book.Garden ? 40 : 32;
        }
        if (_world.Album.Opened)
        {
            Hide();
            _available=false;
            return;
        }
        bool shell=Life.Phase==LifePhase.Nest;
        bool living=Life.Phase==LifePhase.Living;
        bool grove=_world.Active==_world.Layout.Resolve(Location.Grove) && !_world.Map.Opened && !_world.Travel.InTransit;
        if (living) Lock(Modal);
        _available=shell || living && grove && (free || Modal || _down!=0);
        Visible=_available;
        if (!_available || Modal) _toys=false;
        if ((!living || !grove) && (!shell || !Book.Garden))
        {
            _tree.Highlight=false;
            _friends.Hide();
            if (shell) QueueRedraw();
            return;
        }
        if (_page!=Branch)
        {
            if (_page!=-1 || Branch!=0)
                _tree.RestoreBranch(Life,Math.Max(1,_session.State.Pet.Day),Branch);
            _page=Branch;
            _hover=0;
        }
        _view=lens ?? _world.Camera;
        if (Book.Garden)
        {
            var origin=_tree.GlobalPosition;
            _view.LookAtFromPosition(origin+new Vector3(0,10,12),origin+new Vector3(0,0,3.7f));
        }
        if (Branch>0)
        {
            var focus=(_tree.Seat(0)+_tree.Seat(7))*.5f;
            _close.LookAtFromPosition(focus+new Vector3(0,.39f,Math.Max(5.75f,11.4f*Size.Y/Size.X)),focus);
            _view=_close;
        }
        if (!_view.Current) _view.MakeCurrent();
        _tree.Highlight=_available && _hover==3;
        _decor.Update(Items,_tree.Evening,dt);
        _decor.Project(_view,Size,U);
        if (_reading!=Reading)
        {
            _reading=Reading;
            _replace=0;
            if (Reading!=0)
            {
                var entry=Items.Grants[Reading-1];
                var page=_session.Stories?.ReadEnd(entry);
                _unavailable=entry.Ending!=null && page==null;
                _name=page?.Name ?? PetName.None;
            }
        }
        float approach=Mathf.SmoothStep(0,.72f,Mathf.Min(_visit,5-_visit));
        if (Reading!=0)
        {
            _destination=_view.ProjectPosition(Size*.5f+new Vector2(-155,-15)*U,3.5f);
            approach=1;
        }
        _friends.Frame(Items,Book,_age,_destination,approach);
        QueueRedraw();
    }

    public Vector2 Point(int id)
    {
        var mid=Size*.5f;
        Vector2 Bottom(float x) => new(mid.X+x*U,Size.Y-92*U);
        return id switch
        {
            1 or 5=>Bottom(-430), 2 or 26=>Bottom(430),
            3=>(_view.UnprojectPosition(_tree.Seat(0))+_view.UnprojectPosition(_tree.Seat(7)))*.5f+Vector2.Up*18*U,
            4=>Bottom(0), 6=>new(77*U,Size.Y*.72f), 7=>new(Size.X-77*U,Size.Y*.72f),
            8=>CloudPosition(),
            9=>Bottom(-206), 10=>Bottom(185), 11=>Bottom(0),
            >=12 and <=19=>mid+new Vector2(((id-12)%4-1.5f)*177,((id-12)/4-.5f)*169)*U,
            >=20 and <=25=>_view.UnprojectPosition(_tree.Seat(id-20)),
            30 or 31=>_view.UnprojectPosition(_tree.Seat(id-24)),
            32=>Bottom(388),
            >=33 and <=36=>Bottom(-240+(id-33)*153),
            >=37 and <=39=>Bottom(-270+(id-37)*125),40=>Bottom(164),41=>Bottom(327),
            42=>Bottom(-439),43=>Bottom(73),44=>Bottom(255),
            >=50 and <80=>_decor.Point(id-50),
            _=>Vector2.Zero
        };
    }

    private Vector2 VisitorPosition() =>
        _view.UnprojectPosition(_friends.PositionOf(Book.Focus,_destination));

    private Vector2 CloudPosition()
    {
        var p=VisitorPosition();
        if (Branch==0) return p+Vector2.Up*168*U;
        return p+new Vector2(p.X<Size.X*.5f ? 228 : -228,-27)*U;
    }

    private static int Flower(int i)=>i<6 ? 20+i : 24+i;
    private long First => (Branch-1L)*8+1;
    private int Hit(Vector2 at)
    {
        bool Near(int id,float radius=60)=>at.DistanceTo(Point(id))<radius*U;
        if (_replace!=0)
        {
            for(int i=0;i<8;i++) if(Near(12+i,69)) return 12+i;
            return Near(5) ? 5 : 0;
        }
        if (Reading!=0) return Near(5) ? 5 : Near(11) ? 11 : 0;
        if (_decor.Editing)
        {
            if (Near(26)) return 26;
            for(int id=37;id<=44;id++)
                if(_decor.Button(id) && Near(id,id>=43 ? 33 : 54)) return id;
            int seat=_decor.Hit(at);
            return seat<0 ? 0 : 50+seat;
        }
        if (Life.Egg!=null && !Book.Garden) return Near(1) ? 1 : 0;
        if (_visit>.55f && _visit<4.2f && Near(8,68)) return 8;
        if (Branch>0)
        {
            if(Near(5)) return 5;
            if(Branch>1 && Near(6)) return 6;
            if(Branch<Last && Near(7)) return 7;
            for(int i=0;i<8 && First+i<Life.Story.Generation;i++)
                if(Near(Flower(i),Mathf.Min(49,Point(20).DistanceTo(Point(21))*.49f/U))) return Flower(i);
            return 0;
        }
        if (Book.Garden)
        {
            var egg=_tree.GetNode<Node3D>("Nest").GlobalPosition+Vector3.Up*.65f;
            if(Near(2) || at.DistanceTo(_view.UnprojectPosition(egg))<41*U) return 2;
            if(Near(4)) return 4;
            if(Near(9)) return 9;
            if(Near(10)) return 10;
        }
        if (ToyButton)
        {
            if(Near(32)) return 32;
            if(_toys)
                for (int i=0;i<4;i++)
                    if ((i==0 || Items.Owns(i)) && Near(i+33)) return i+33;
        }
        var a=_view.UnprojectPosition(_tree.Seat(0));
        var b=_view.UnprojectPosition(_tree.Seat(7));
        if (at.DistanceTo(Geometry2D.GetClosestPointToSegment(at,a,b))<47*U) return 3;
        int spot=_decor.Hit(at);
        return spot>=0 && _decor.At(spot).Kind!=default ? 50+spot : 0;
    }

    internal void Dismiss()
    {
        Hide();
        _friends.Hide();
        _available=false;
    }

    internal void Cancel()
    {
        _down=0;
        _hover=0;
        if (_decor.Editing) _decor.Clear();
    }

    internal bool Handle(InputEvent input,Rect2 pause)
    {
        if (!_available || _world.Album.Opened || input.IsActionPressed("pause")) return false;
        if (_saves.Writing && input is InputEventMouseButton && (Modal || Book.Garden))
        {
            _down=0;
            return !pause.HasPoint(((InputEventMouseButton)input).Position);
        }
        if (input.IsActionPressed("back") || input.IsActionPressed("cancel"))
        {
            if (_toys) { _toys=false; return true; }
            if (!Modal && !Book.Garden) return false;
            if (!_saves.Writing) Select(5);
            return true;
        }
        if (Branch!=0 && input is not InputEventMouseButton { ButtonIndex: MouseButton.Left })
        {
            if (input.IsActionPressed("previous_place") || input.IsActionPressed("wheel_previous"))
            { if (!_saves.Writing && Branch>1 && Reading==0) Select(6); return true; }
            if (input.IsActionPressed("next_place") || input.IsActionPressed("wheel_next"))
            { if (!_saves.Writing && Branch<Last && Reading==0) Select(7); return true; }
        }
        if (input is not InputEventMouse mouse) return Modal || Book.Garden;
        var at=mouse.Position;
        if (pause.HasPoint(at)) { _down=0; return false; }
        int id=Hit(at);
        if (mouse is InputEventMouseMotion)
        {
            _hover=id;
            if(_decor.Editing) _decor.Move(at);
            return _down!=0 || Modal || Book.Garden;
        }
        if(input.IsActionPressed("primary"))
        {
            _down=_saves.Writing || mouse is InputEventMouseButton { DoubleClick:true } ? 0 : id;
            if (id is <32 or >36) _toys=false;
            _press=at;
            if (_decor.Editing && _down>0) _decor.Down(id,at);
        }
        if(input.IsActionReleased("primary"))
        {
            int down=_down;
            _down=0;
            if (down!=0 && !_saves.Writing)
            {
                if (_decor.Editing)
                {
                    var changed=_decor.Up(id,down,at);
                    if (changed!=Items) Publish(Book,changed);
                    if (down==id && id is 26 or 42) Select(id);
                }
                else if (down==id && at.DistanceTo(_press)<22*U) Select(id);
                return true;
            }
        }
        return id!=0 || Modal || Book.Garden;
    }

    private void Select(int id)
    {
        if (_decor.Editing)
        {
            if (id!=26 && _decor.HasSelection) { _decor.Clear(); return; }
            _decor.Close();
            Publish(Book,Items with { Editing=false });
            return;
        }
        if (_replace!=0)
        {
            if (id>=12 && id<=19) Publish(Book.Heart(_replace,Book.Hearts[id-12]));
            _replace=0;
            return;
        }
        switch (id)
        {
            case 1: Publish(Book with { Garden=true }); break;
            case 2: Publish(Book with { Garden=false, Focus=0 }); _visit=0; break;
            case 3: Page(Last); break;
            case 4:
                _decor.Open(default);
                Publish(Book,Items with { Editing=true });
                break;
            case 5:
                if (Reading!=0) Publish(Book with { Reading=0 });
                else if (Branch>0) Page(0);
                else Select(2);
                break;
            case 6: Page(Branch-1); break;
            case 7: Page(Branch+1); break;
            case 8: Publish(Book with { Reading=Book.Focus }); _visit=0; break;
            case 9: _world.Album.OpenBetween(); break;
            case 10: Page(Last); break;
            case 11:
                if (Book.Hearts.Length==8 && !Book.Hearts.AsSpan().Contains(Reading)) _replace=Reading;
                else Publish(Book.Heart(Reading));
                break;
            case 32: _toys=!_toys; break;
            case >=33 and <=36:
                _session.ChangeLife(s=>RewardLedger.Equip(s,id-33));
                _toys=false;
                break;
            case >=50:
                var kind=_decor.At(id-50).Kind;
                if(kind.Item==7) Publish(Book,GardenLayout.Toggle(Items,id-50));
                if(kind.Owner>0) Invite(kind.Owner,_decor.Base(id-50)+Vector3.Up*1.14f);
                break;
            default:
                int i=id<26 ? id-20 : id-24;
                Invite(First+i,_tree.Seat(i)+new Vector3(0,-.52f,.7f));
                break;
        }
    }

    private void Page(int branch)
    {
        _visit=0;
        Publish(Book with { Branch=branch,Focus=0,Reading=0 });
    }

    private void Invite(long owner,Vector3 destination)
    {
        _visit=5;
        if (Branch>0)
        {
            // Reserve the upper row for flowers and both edges for the page arrows.
            float x=Mathf.Clamp(_view.UnprojectPosition(destination).X,400*U,Size.X-400*U);
            destination=_view.ProjectPosition(new(x,Size.Y*.71f),5.45f);
        }
        _destination=destination;
        Publish(Book.Invite(owner));
    }
    public override void _Draw()
    {
        if (!_available) return;
        var mid=Size*.5f;
        void Badge(int id,FinishIcon icon) => FinishDrawing.Badge(this,Point(id),U*49,icon);
        if (_replace!=0)
        {
            DrawRect(new Rect2(Vector2.Zero,Size),new Color("332034bc"));
            for(int i=0;i<8;i++) Portrait(Point(12+i),Book.Hearts[i],64);
            Badge(5,FinishIcon.Return);
            return;
        }
        if (Reading!=0)
        {
            var grant=Items.Grants[Reading-1];
            var ink=new Color("713d2e");
            var page=mid+Vector2.Right*163*U;
            DrawRect(new Rect2(mid-new Vector2(347,231)*U,new Vector2(694,462)*U),new Color("ffe6ad"),false,10*U,true);
            DrawCircle(page,158*U,new Color("fff0ccf5"));
            Portrait(page+Vector2.Up*61*U,Reading,57);
            BoxesView.Icon(this,page+Vector2.Left*55*U+Vector2.Down*47*U,44*U,grant.Item);
            BoxesView.Icon(this,page+Vector2.Right*55*U+Vector2.Down*47*U,44*U,9);
            DrawString(ThemeDB.FallbackFont,page+new Vector2(-131,124)*U,Caption,
                HorizontalAlignment.Center,262*U,(int)(25*U),ink);
            Badge(5,FinishIcon.Return);
            var p=Point(11);
            var tint=Book.Hearts.AsSpan().Contains(Reading) ? new Color("ec5074") : new Color("d2b89e");
            DrawCircle(p,51*U,new Color("fff3d4"));
            foreach (int side in new[]{-1,1}) DrawCircle(p+new Vector2(side*15,-11)*U,19*U,tint);
            DrawColoredPolygon([p+new Vector2(-32,-2)*U,p+new Vector2(32,-2)*U,p+Vector2.Down*32*U],tint);
            return;
        }
        if (_decor.Editing)
        {
            _decor.Draw(this,U,Point);
            Badge(26,FinishIcon.Done);
            Badge(42,FinishIcon.Return);
            if(_decor.Button(41)) Badge(41,FinishIcon.Clear);
            if(_decor.Button(43)) { Arrow(43,-1,28); Arrow(44,1,28); }
            return;
        }
        if (Life.Egg!=null && !Book.Garden) { Badge(1,FinishIcon.Leaf); return; }
        if (Branch>0)
        {
            Badge(5,FinishIcon.Return);
            if(Branch>1) Arrow(6,-1,47);
            if(Branch<Last) Arrow(7,1,47);
            DrawString(ThemeDB.FallbackFont,mid+new Vector2(-106,0)*U+Vector2.Down*(Size.Y*.5f-54*U),
                $"{Branch} / {Last}",HorizontalAlignment.Center,212*U,(int)(31*U),Colors.White);
            for (int i=0;i<8 && First+i<Life.Story.Generation;i++)
                if (Book.Focus==First+i || _hover==Flower(i))
                    DrawArc(Point(Flower(i)),46*U,0,Mathf.Tau,40,new("fff88a"),5*U,true);
        }
        else if (Book.Garden)
        {
            Badge(2,FinishIcon.Done);
            var egg=Point(2);
            DrawCircle(egg,43*U,new Color("78b143"));
            DrawCircle(egg,30*U,new Color("fff4d6"));
            DrawCircle(egg+Vector2.Up*12*U,23*U,new Color("fff4d6"));
            DrawCircle(egg+new Vector2(-7,6)*U,9*U,new Color("ffb735"));
            Badge(9,FinishIcon.Book);
            BoxesView.Icon(this,Point(4),53*U,12);
            BoxesView.Icon(this,Point(10),48*U,9);
        }
        else if (ToyButton)
        {
            BoxesView.Icon(this,Point(32),45*U,13);
            if (_toys)
            {
                for (int i=0;i<4;i++)
                {
                    if (i!=0 && !Items.Owns(i)) continue;
                    if ((int)Items.Wear.Ball==i) DrawCircle(Point(i+33),61*U,new Color("bdf469"));
                    BoxesView.Icon(this,Point(i+33),53*U,i);
                }
            }
        }
        if (_visit>.55f && _visit<4.2f && Book.Focus>0)
        {
            var p=Point(8);
            for (int i=0;i<10;i++)
            {
                var a=Vector2.Right.Rotated(.6f*_age+i*Mathf.Tau/10);
                FinishDrawing.Star(this,p+a*84*U,7*U);
            }
            DrawCircle(p+p.DirectionTo(VisitorPosition())*65*U,14*U,Colors.White);
            Portrait(p,Book.Focus,57);
        }
    }

    private void Portrait(Vector2 p,long owner,float size) =>
        Portrait(this,p,owner,size*U,Items.Grants[owner-1].Color,U);

    internal static void Portrait(Control canvas,Vector2 p,long owner,float r,LeafColor color,float unit)
    {
        var tint=new Color(PersonalFlower.ColorFor(color));
        canvas.DrawCircle(p,r,Colors.White);
        for (int i=0;i<3;i++) canvas.DrawCircle(p+new Vector2(.53f-.35f*i,.12f)*r,(.22f+.055f*i)*r,tint);
        var face=p+new Vector2(-.37f,-.1f)*r;
        canvas.DrawCircle(face,.43f*r,new Color("ffdfaa"));
        foreach (int side in new[]{-1,1})
        {
            canvas.DrawCircle(face+new Vector2(.17f*side,-.04f)*r,.066f*r,new Color("562e21"));
            canvas.DrawCircle(face+new Vector2(.18f*side,-.42f)*r,.13f*r,tint);
        }
        canvas.DrawArc(face+Vector2.Down*.04f*r,r*.16f,.34f,2.8f,16,new("933733"),3*unit,true);
        canvas.DrawString(ThemeDB.FallbackFont,p+new Vector2(-r,.76f*r),owner.ToString(),HorizontalAlignment.Center,
            r*2,(int)(19*unit),new Color("694326"));
    }

    private void Arrow(int id,int direction,float radius)
    {
        var p=Point(id);
        float s=radius*U;
        DrawCircle(p,s,new Color("fff3bc"));
        DrawColoredPolygon([p+new Vector2(.52f*direction,0)*s,p+new Vector2(-.33f*direction,.5f)*s,
            p+new Vector2(-.33f*direction,-.5f)*s],new Color("834733"));
    }
}
