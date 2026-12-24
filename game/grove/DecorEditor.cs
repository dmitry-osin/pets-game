using Godot;
using Pets.Rules;
using System;
using System.Linq;

namespace Pets;

internal sealed class DecorEditor
{
    private readonly Node3D _root=new() { Name="Keepsakes" };
    private readonly ToySets _toys;
    private readonly Node3D?[] _models=new Node3D?[GardenLayout.End];
    private readonly Spot[] _points=new Spot[GardenLayout.End];
    private readonly Vector3[] _bases=new Vector3[GardenLayout.End];
    private RewardLedger _book=RewardLedger.Empty;
    private bool _night;
    private int _from=-1;
    private int _hover=-1;
    private Vector2 _cursor,_origin;
    internal bool Visible { set=>_root.Visible=value; }
    private bool _held;
    private bool _drag;
    private Ornament _kind;
    private long _owner;
    private float _snap;
    private Node3D? _moving;
    private Vector3 _offset;
    private float _remaining;
    internal bool Editing { get; private set; }
    internal Action<string,InputMethod>? Learned;
    internal bool Replacing => HasSelection && _from<0 && GardenLayout.Full(_book,_kind);
    internal bool HasSelection => _kind!=default;
    internal int Hover => _hover;

    internal DecorEditor(Node3D tree)
    {
        tree.AddChild(_root);
        _toys=new(_root);
        // Keep a central aisle at the nest and reserve the right foreground.
        for(int i=0;i<30;i++)
        {
            int row=i<20 ? i/4 : (i-20)/2;
            int side=i%2==0 ? -1 : 1;
            float x=i>=20 ? 3.18f : i%4<2 ? 1.98f : 4.42f;
            if(side>0) x-=1.59f;
            _bases[i]=new(side*(x+.15f*Mathf.Sin(3+row*4+side)),0,1.85f+row*1.04f+(i>=20?.2f:0));
        }
    }

    internal Vector3 Base(int i) => _root.ToGlobal(_bases[i]);
    internal Vector2 Point(int i) => new(_points[i].X,_points[i].Y);
    internal Placement At(int spot) => Array.Find(_book.Places,p=>p.Spot==spot);

    internal void Update(RewardLedger book,bool evening,float dt)
    {
        if (_remaining>0 && _moving!=null)
        {
            _remaining=Mathf.Max(0,_remaining-dt);
            _moving.Position=_offset+Vector3.Up*(_remaining*1.2f);
        }
        if (ReferenceEquals(book,_book) && evening==_night) return;
        var old=_book;
        _book=book;
        _night=evening;
        for(int i=0;i<_models.Length;i++)
        {
            var next=At(i);
            var prior=Array.Find(old.Places,p=>p.Spot==i);
            if (prior.Kind!=next.Kind)
            {
                if(_models[i]==_moving) _moving=null;
                _models[i]?.QueueFree();
                _models[i]=null;
                if (next.Kind==default) continue;
                long owner=next.Kind.Owner;
                var color=owner==0 ? LeafColor.Spring : book.Grants[owner-1].Color;
                var model=PersonalFlower.Model(_root,_toys,next.Kind.Item,color);
                model.Position=_bases[i];
                model.Name="Placed"+i;
                _models[i]=model;
                if (Editing)
                {
                    if (_moving!=null) _moving.Position=_offset;
                    _moving=model;
                    _offset=_bases[i];
                    _remaining=.22f;
                }
            }
            if(next.Kind.Item==7)
            {
                bool on=evening!=next.Switched;
                var glass=_models[i]!.GetNode<MeshInstance3D>("Bulb");
                ((StandardMaterial3D)glass.MaterialOverride).EmissionEnergyMultiplier=on ? 2.4f : .07f;
                var light=glass.GetNodeOrNull<OmniLight3D>("Glow");
                if(light==null)
                {
                    light=new() { Name="Glow",OmniRange=1.36f,LightColor=new("ffd06e") };
                    glass.AddChild(light);
                }
                light.LightEnergy=on ? .63f : 0;
            }
        }
    }

    internal void Project(Camera3D camera,Vector2 size,float unit)
    {
        _snap=54*unit;
        for(int i=0;i<_points.Length;i++)
        {
            var p=camera.UnprojectPosition(Base(i)+Vector3.Up*.34f);
            bool off=p.X<40*unit || p.X>size.X-40*unit || p.Y<52*unit || p.Y>size.Y-(Editing ? 149 : 30)*unit;
            _points[i]=new(i,p.X,p.Y,off);
        }
    }

    internal int Hit(Vector2 at)
    {
        if (Editing && HasSelection && Target(at) is var target && target>=0) return target;
        return Closest(at);
    }

    private int Closest(Vector2 at)
    {
        int spot=-1;
        float d=_snap*.78f;
        foreach(var p in _points)
        {
            if(p.Blocked || !Editing && _models[p.Id]==null) continue;
            float distance=at.DistanceTo(Point(p.Id));
            if(distance<d) { d=distance; spot=p.Id; }
        }
        return spot;
    }

    internal void Open(Ornament selected,int from=-1)
    {
        Editing=true;
        _owner=selected.Owner>0 ? selected.Owner : Array.FindLastIndex(_book.Grants,g=>g.Flower!=Guid.Empty)+1;
        Select(selected,from);
    }

    internal void Clear()
    {
        _held=_drag=false;
        _kind=default;
        _from=_hover=-1;
    }

    internal void Close() { Clear(); Editing=false; }

    private void Select(Ornament kind,int from=-1)
    {
        Clear();
        if(from<0 && _book.Available(kind)<=0) return;
        _kind=kind;
        _from=from;
    }

    internal void Down(int id,Vector2 at)
    {
        if(id is >=37 and <=39) Select(new(id-30,0));
        if(id==40) Select(new(0,_owner));
        if(id>=50 && !HasSelection && _models[id-50]!=null) Select(At(id-50).Kind,id-50);
        _held=HasSelection && (id>=50 || id is >=37 and <=40);
        _origin=_cursor=at;
    }

    private int Target(Vector2 at)
    {
        // Reserved and off-screen sites never snap through to a neighbour.
        int hit=Closest(at);
        if(hit>=0 && (!GardenLayout.Fits(_kind,hit) || hit==_from)) return -1;
        return GardenLayout.Nearest(_book,_kind,_from,_points,at.X,at.Y,_snap);
    }

    internal void Move(Vector2 at)
    {
        if(_held && _origin.DistanceTo(at)>8) _drag=true;
        _cursor=at;
        _hover=HasSelection ? Target(at) : -1;
    }

    internal RewardLedger Up(int id,int down,Vector2 at)
    {
        var g=_book;
        if(_held && (_drag || down>=50 && down==id && down-50!=_from))
        {
            int spot=Target(at);
            if(spot>=0) g=GardenLayout.Put(g,_kind,_from,spot);
            if(g!=_book) Learned?.Invoke(Replacing ? "H13" : "H12",_drag ? InputMethod.Drag : InputMethod.Click);
            Clear();
        }
        else if(id==down && id==41 && _from>=0) { g=GardenLayout.Remove(g,_from); Clear(); }
        else if(id==down && id is 43 or 44)
        {
            Clear();
            int length=Array.FindLastIndex(_book.Grants,grant=>grant.Flower!=Guid.Empty)+1;
            _owner=1+(_owner-1+(id==43 ? -1 : 1)+length)%length;
        }
        _held=_drag=false;
        return g;
    }

    internal bool Button(int id) => id switch
    {
        40=>_owner>0 && _book.Grants[_owner-1].Flower!=Guid.Empty,
        41=>_from>=0,
        43 or 44=>_book.Grants.Length>1 && _book.Grants[1].Flower!=Guid.Empty,
        _=>id is 26 or 37 or 38 or 39 or 42
    };

    internal void Draw(ChangeDirector c,float u) => Draw(c,u,c.Point);

    internal void Draw(Control c,float u,Func<int,Vector2> button)
    {
        foreach(var point in _points)
        {
            if(point.Blocked || !HasSelection || !GardenLayout.Allowed(_book,_kind,_from,point.Id)) continue;
            var at=Point(point.Id);
            var radius=(point.Id==_hover ? 32 : 22)*u;
            c.DrawCircle(at,radius,new Color("fff49163"));
            c.DrawArc(at,radius,0,Mathf.Tau,32,new("fffdab"),3*u,true);
        }
        if(_from>=0) c.DrawArc(Point(_from),31*u,0,Mathf.Tau,32,Colors.White,4*u,true);
        for(int i=37;i<=40;i++)
        {
            if(!Button(i)) continue;
            var p=button(i);
            var kind=i==40 ? new Ornament(0,_owner) : new Ornament(i-30,0);
            int count=_book.Available(kind);
            if (_kind==kind) c.DrawCircle(p,58*u,Colors.White);
            for(int j=Math.Min(2,count-1);j>=0;j--)
                BoxesView.Icon(c,p-Vector2.Up*(5*j*u),45*u,i==40 ? 9 : i-30);
            if(count==0)
            {
                BoxesView.Icon(c,p,45*u,i==40 ? 9 : i-30);
                c.DrawCircle(p,46*u,new Color("523d458e"));
            }
            if(i==40)
                c.DrawCircle(p+new Vector2(30,26)*u,16*u,new Color(PersonalFlower.ColorFor(_book.Grants[_owner-1].Color)));
            else
            {
                var label=p+new Vector2(32,-31)*u;
                c.DrawCircle(label,21*u,new Color("773b32"));
                c.DrawString(ThemeDB.FallbackFont,label+new Vector2(-20,9)*u,count.ToString(),
                    HorizontalAlignment.Center,40*u,(int)(25*u),Colors.White);
            }
        }
        if(_drag) BoxesView.Icon(c,_cursor,35*u,_kind.Owner==0 ? _kind.Item : 9);
    }
}
