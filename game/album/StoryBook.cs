using Godot;
using Pets.Rules;
using Pets.Storage;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Pets;

// A modal reader shared by the gallery, finishing portrait and tree. Its host stays on its own page.
public partial class StoryBook : Control
{
    private WorldStage _world=null!;
    private WorldSession _session=null!;
    private SaveCoordinator _saves=null!;
    private ChangeDirector _change=null!;
    private Control _clock=null!;
    private Action<string> _cue=null!;
    private LifeState Life=>_session.State.Life!;
    private BookShelf Shelf=>Life.Shelf ?? new([]);
    private VisitorsBook Friends=>VisitorsBook.For(Life);
    private long Latest=>Life.Story.Generation-(Life.Egg==null ? 0 : 1);
    private bool Portal=>_world.Album.Opened && _world.Album.Pictures.State.Candidate==null ||
        Life.Visitors?.Reading>0 || _change.Reading;
    private bool Direct=>!_world.Album.Opened;
    private readonly PictureReads<StoryVolume?[]> _loads=new();
    private readonly PictureReads<ArtReadResult[]> _images=new();
    private Task<StoryVolume?[]>? _loading;
    private Task<ArtReadResult[]>? _pictures;
    private StoryVolume?[] _volumes=[];
    private StoryVolume? _volume;
    private long _top,_reopen;
    private int _page,_index,_down;
    private bool _replace;
    private long _resume;
    private readonly NameFlowers _names=new() { Butterfly=true, Visible=false, MouseFilter=MouseFilterEnum.Ignore };
    private Vector2 _press;
    private readonly PageGesture _gesture=new();
    private readonly PageWheel _wheel=new();
    private readonly StoryPaper _paper=new();
    private MemoryPlayer? _player;
    private float _elapsed;
    private bool _full;
    private Spread? Current=>_volume?.Pages[_page];
    private MemoryFrame? Photo=>Mode==3 ? _volume!.Photos[_index] : null;
    public int Mode {get; private set;}
    public int Action=>Photo?.Action ?? -1;
    public bool Playing=>_player?.Playing==true;
    internal void HoldGreeting(float seconds)
    {
        if(Action==0) _player?.HoldForVoice(seconds);
    }
    public bool Loading=>_loading!=null || _pictures!=null;
    public long Generation=>_volume?.Story.Generation ?? 0;
    internal Texture2D? Treat { get; private set; }
    public string Caption=>_volume?.Caption ?? "";
    public int First=>Current?.Photos[0].Action ?? -1;
    public int ArtCount=>_volume?.Photos.Count(x=>x.Action==37) ?? 0;
    internal float U=>Mathf.Min(Size.X/1340,Size.Y/830);
    internal Vector2 At(float x,float y)=>Size*.5f+new Vector2(x,y)*U;

    internal void Bind(WorldStage world,WorldSession session,SaveCoordinator saves,ChangeDirector change,
        Control clock,Action<string> cue)
    {
        AddChild(_names);
        _resume=session.State.Life?.Shelf?.Active ?? 0;
        _world=world; _session=session; _saves=saves; _change=change; _clock=clock; _cue=cue;
        Hide();
    }

    private void Load(long top)
    {
        _top=top;
        var state=_session.State;
        var store=_session.Stories!;
        int count=(int)Math.Min(top,Direct ? 1 : 3);
        _volumes=[];
        _loading=_loads.Read(()=>Enumerable.Range(0,count).Select(i=>store.Volume(state,top-i)).ToArray());
        _volume=null;
        Mode=1;
        Images();
    }

    private void Images()
    {
        _pictures=null;
        _paper.Clear();
        if(Mode==1)
        {
            foreach(var v in _volumes)
                if(v!=null) _paper.Prepare(this,v.Cover(Shelf.For(v.Story.Generation).Cover));
        }
        else if(Mode==2)
            foreach(var f in Current!.Photos) _paper.Prepare(this,f);
        else if(Mode==3) _paper.Prepare(this,Photo);
        var store=_session.Art;
        if(store==null) return;
        var ids=Mode switch
        {
            1=>_volumes.Select(v=>v?.Cover(Shelf.For(v.Story.Generation).Cover)?.Drawing ?? default),
            2=>Current!.Photos.Select(f=>f.Drawing),
            3=>new[]{Photo!.Drawing},
            _=>Array.Empty<Guid>()
        };
        var requested=ids.Where(id=>id!=Guid.Empty).Distinct().ToArray();
        if(requested.Length!=0) _pictures=_images.Read(()=>requested.Select(store.Read).ToArray());
    }

    public override void _Process(double delta)
    {
        Size=GetViewportRect().Size;
        Visible=Mode!=0 || Portal;
        if(!Visible || _saves.Blocked) return;
        if(_resume>0 && Mode==0)
        {
            _reopen=Math.Min(_resume,Latest);
            _resume=0;
            long top=Direct ? _reopen : Latest-(Latest-_reopen)/3*3;
            Load(top);
        }
        if(_names.Visible)
        {
            _names.Size=Size;
            _names.Age+=(float)delta;
            _names.Bounce=Mathf.Max(0,_names.Bounce-(float)delta);
            _names.QueueRedraw();
        }
        if(_loading is { IsCompleted:true } load)
        {
            _loading=null;
            _volumes=load.IsCompletedSuccessfully ? load.Result : [];
            var selected=Direct ? _volumes.FirstOrDefault() : _volumes.FirstOrDefault(v=>v?.Story.Generation==_reopen);
            _reopen=0;
            if(selected!=null) Open(selected);
            else Images();
        }
        if(_pictures is { IsCompleted:true } images)
        {
            _pictures=null;
            if(images.IsCompletedSuccessfully)
                foreach(var art in images.Result) _paper.SetPicture(art,Mode==3);
        }
        if(Mode==3 && !Loading)
        {
            _elapsed+=(float)delta;
            if(_elapsed>=.5f && _player==null && (Photo!.Drawing==Guid.Empty || Photo.Day>0))
            {
                _player=new MemoryPlayer(this,Photo!,_full);
                if(Action==0) _cue("N23");
            }
            _player?.Step((float)delta);
        }
        QueueRedraw();
    }

    private void Open(StoryVolume volume)
    {
        _volume=volume;
        Treat=volume.Complete || volume.Likes.FoodDiscovered ? _world.PantryPanel.Picture(volume.Likes.Food) : null;
        SpreadAt(volume.Find(Shelf.For(Generation).Page));
    }

    private void Remember(BookShelf shelf)
    {
        if(shelf==Life.Shelf) return;
        _session.ChangeLife(w=>w with { Life=w.Life! with { Shelf=shelf } });
    }

    private void SpreadAt(int page)
    {
        Stop();
        Mode=2;
        _page=page;
        var anchor=Shelf.For(Generation).Page;
        if(!Current!.Photos.Any(p=>p.Id==anchor)) anchor=Current.Photos[0].Id;
        Remember(Shelf.Remember(Generation,anchor) with { Active=Generation });
        Images();
    }

    private void ShowPhoto(int i,bool full=false)
    {
        Stop();
        Mode=3;
        var photos=_volume!.Photos;
        _index=(i+photos.Length)%photos.Length;
        _page=_volume.Find(Photo!.Id);
        Remember(Shelf.Remember(Generation,Photo.Id));
        _full=full;
        Images();
    }

    private void Stop()
    {
        if(_player!=null && Action==0) _cue("");
        _player?.Close();
        _player=null;
        _elapsed=0;
    }

    public override void _ExitTree()
    {
        _loads.Clear();
        _images.Clear();
    }

    private void Back()
    {
        if(_names.Visible) { _names.Hide(); _cue(""); return; }
        if(_replace) { _replace=false; return; }
        if(Mode==3) { SpreadAt(_page); return; }
        if(Mode==2)
        {
            Remember(Shelf with { Active=0 });
            _volume=null;
            if(!Direct) { Mode=1; Images(); return; }
        }
        if(Life.Shelf is { Active:>0 } shelf) Remember(shelf with { Active=0 });
        Mode=0;
        _reopen=0;
        _loading=null;
        _pictures=null;
        _volumes=[];
        _paper.Clear();
    }

    private bool CanTurn(int step)=>Mode switch
    {
        1=>!Direct && (step>0 ? _top>3 : _top<Latest),
        2=>_page+step>=0 && _page+step<_volume!.Pages.Length,
        3=>_volume!.Photos.Length>1,
        _=>false
    };

    private void Turn(int step)
    {
        if(_names.Visible || _replace || !CanTurn(step)) return;
        if(Mode==1) Load(_top-3*step);
        else if(Mode==2) SpreadAt(_page+step);
        else ShowPhoto(_index+step);
    }

    private void Heart(long replace=0)
    {
        var friends=Friends;
        if(replace==0 && friends.Hearts.Length==8 && !friends.Hearts.Contains(Generation))
        { _replace=true; return; }
        _replace=false;
        var next=friends.Heart(Generation,replace);
        _session.ChangeLife(w=>w with { Life=w.Life! with { Visitors=next } });
    }

    public Vector2 Point(int id)=>id switch
    {
        1=>new(116*U,65*U), 2=>At(-569,323), 3=>At(-606,0), 4=>At(606,0),
        5=>At(525,316), 6=>At(414,320), 7=>At(0,320), 8=>At(0,0),
        9=>At(265,-239),
        >=51 and <=55=>_names.Center((NameFlowers.Action)(id-50)),
        >=10 and <=12=>At((id-10-(_volumes.Length-1)*.5f)*352,4),
        >=20 and <=23=>At((id-20)%2==0 ? -259 : 259, Current!.Photos.Length<=2 ? 12 : (id-20)/2*247-109),
        >=30 and <=37=>At((id-33.5f)*105,-334),
        >=40 and <=47=>At(((id-40)%4-1.5f)*212,((id-40)/4-.5f)*199),
        _=>Vector2.Zero
    };

    private int Hit(Vector2 at)
    {
        bool Inside(int id,float x,float y)
        {
            var p=(at-Point(id))/U;
            return Mathf.Abs(p.X)<x && Mathf.Abs(p.Y)<y;
        }
        if(Mode==0) return Portal && Inside(1,100,46) ? 1 : 0;
        if(_names.Visible) return _names.Hit(at) is {} action && (int)action is >=1 and <=5 ? (int)action+50 : 0;
        if(Inside(2,53,53)) return 2;
        if(_replace)
        {
            for(int i=0;i<8;i++) if(Inside(40+i,83,83)) return 40+i;
            return 0;
        }
        if(Inside(3,53,62)) return 3;
        if(Inside(4,53,62)) return 4;
        if(Mode==1)
        {
            for(int i=0;i<_volumes.Length;i++) if(Inside(10+i,157,226)) return 10+i;
        }
        if(Mode==2)
        {
            if(_volume is { Complete:true, Name:PetName.None } && Inside(9,151,35)) return 9;
            if(Generation<Life.Story.Generation && Inside(5,55,55)) return 5;
            for(int i=0;i<8;i++) if(Inside(30+i,48,46)) return 30+i;
            for(int i=0;i<Current!.Photos.Length;i++) if(Inside(20+i,223,Current.Photos.Length<=2 ? 165 : 119)) return 20+i;
        }
        if(Mode==3)
        {
            if(Inside(6,140,45)) return 6;
            if(HasFull && Inside(7,155,45)) return 7;
            return Inside(8,483,260) ? 8 : 2;
        }
        return 0;
    }

    private bool HasFull=>Action is 1 or >=52 and <=55;
    private void Select(int id)
    {
        switch(id)
        {
            case 1: Load(Life.Visitors?.Reading is >0 and var owner ? owner : Latest); break;
            case 2: Back(); break;
            case 3: Turn(-1); break;
            case 4: Turn(1); break;
            case 5: Heart(); break;
            case 6: Remember(Shelf.Choose(Generation,Photo!.Id)); break;
            case 7: ShowPhoto(_index,true); break;
            case 8: ShowPhoto(_index,_full); break;
            case 9:
                _names.Life=Life with { Phase=LifePhase.Naming,Name=PetName.None };
                _names.Candidate=PetName.None;
                _names.Size=Size;
                _names.Show();
                break;
            case >=51 and <=53:
                _names.Candidate=(PetName)(id-50);
                _names.Bounce=1;
                _cue($"N0{id-45}");
                break;
            case 54:
                Remember(Shelf.NameOnce(_volume!,_names.Candidate));
                Back();
                _reopen=Generation;
                Load(_top);
                break;
            case 55: Back(); break;
            case >=10 and <=12 when _volumes[id-10] is {} volume: Open(volume); break;
            case >=20 and <=23: ShowPhoto(Array.IndexOf(_volume!.Photos,Current!.Photos[id-20])); break;
            case >=30 and <=37:
                int page=Array.FindIndex(_volume!.Pages,p=>(int)p.Theme==id-30);
                if(page>=0) SpreadAt(page);
                break;
            case >=40 and <=47: Heart(Friends.Hearts[id-40]); break;
        }
    }

    public override void _Notification(int what)
    {
        if(what==NotificationPaused || what==NotificationWMWindowFocusOut) { _down=0; _gesture.Cancel(); }
    }

    public override void _Input(InputEvent input)
    {
        if(GetTree().Paused || _saves.Blocked || input.IsActionPressed("pause") || Mode==0 && !Portal) return;
        if(input is InputEventMouse mouse && _clock.GetGlobalRect().HasPoint(mouse.Position))
        { _down=0; _gesture.Cancel(); return; }
        if(Mode!=0 && (input.IsActionPressed("back") || input.IsActionPressed("cancel"))) Back();
        else if(Mode!=0 && (input.IsActionPressed("next_place") || input.IsActionPressed("previous_place") ||
            input.IsActionPressed("wheel_next") || input.IsActionPressed("wheel_previous")))
        {
            int dir=input.IsActionPressed("next_place") || input.IsActionPressed("wheel_next") ? 1 : -1;
            if(_wheel.Step(dir,Time.GetTicksMsec(),false)!=0) Turn(dir);
        }
        else if(input is InputEventMouse pointer)
        {
            var at=pointer.Position;
            int id=Hit(at);
            if(input.IsActionPressed("primary"))
            {
                _press=at;
                _down=id;
                _gesture.Begin(TargetKind.Background,Mode!=0 && !_replace);
            }
            if(Mode==0 && _down==0) return;
            if(input.IsActionReleased("primary"))
            {
                var d=(at-_press)/Size.X;
                _gesture.CheckAxis(d.X,d.Y);
                int step=_gesture.Update(d.X,0,true).Direction;
                if(step!=0) Turn(step);
                else if(_down!=0 && _down==id && d.Length()<.034f) Select(id);
                _down=0;
            }
        }
        else if(Mode==0) return;
        if(input is not InputEventMouseMotion) GetViewport().SetInputAsHandled();
    }

    public override void _Draw()
    {
        if(Mode==0) { _paper.Tab(this); return; }
        _paper.Begin(this);
        if(_names.Visible) { _paper.NamePrompt(this); return; }
        if(_replace) _paper.Replace(this,Friends.Hearts,Life.Rewards!);
        else if(Mode==1) _paper.Covers(this,_volumes,Shelf,_loading!=null);
        else if(Mode==2) _paper.Spread(this,_volume!,_page,Generation<Life.Story.Generation,
            Life.Visitors?.Hearts.AsSpan().Contains(Generation) ?? Generation<=8);
        else _paper.Enlarged(this,Photo!,_player?.Texture,HasFull,Shelf.For(Generation).Cover==Photo!.Id);
        _paper.Arrows(this,!_replace && CanTurn(-1),!_replace && CanTurn(1));
    }
}
