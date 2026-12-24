using Godot;
using Pets.Rules;
using System;

namespace Pets;

public partial class ChangeDirector : Control
{
    private const int Confirm=4, BackButton=5, Save=6, Keep=7, Touch=8, Gift=9;
    private WorldStage _world=null!;
    private WorldSession _session=null!;
    private WonderTree _tree=null!;
    private SaveCoordinator _saves=null!;
    private Action<string> _cue=null!;
    private BranchPicker _picker=null!;
    private ChangeStage? _stage;
    private LifeState Life => _session.State.Life!;
    private LifePhase _shown;
    private BranchChoice Branch => Life.Change?.Branch ?? BranchChoice.None;
    private Guid? _keep;
    private bool _canPick,_hinted,_adviseBranch;
    internal bool Steered=>_stage?.Flight.Steered==true;
    private RewardView? _rewards;
    private CollectionView _collection=null!;
    private DecorEditor _garden=null!;
    internal bool Reading=>Life.Phase==LifePhase.StoryEnd && _rewards?.Reading==true;
    internal DecorEditor Garden => _garden;
    internal float ScaleUnit=>Unit;
    public long Visitor=>_rewards?.Visitor ?? 0;
    public int Hover=>_rewards?.Hover ?? -1;
    public int OutfitCode=>_rewards?.OutfitCode ?? 0;
    private int _down;
    private Vector2 _press;
    private float _age;
    private readonly Vector2[] _trail=new Vector2[14];
    private int _length;
    private Texture2D? _picture;
    private Texture2D _hand=null!;
    private float Unit => Mathf.Min(Size.X/1100,Size.Y/740);
    private bool Draft => _session.State.Draft is { } d && _keep!=d.Id;
    internal bool Active => Life.Phase is >= LifePhase.Cocoon and <= LifePhase.StoryEnd;
    internal bool Previewing => _canPick && Branch!=BranchChoice.None;
    public double Seconds { get; private set; }
    public bool Landed => _stage?.Flight.Landed==true;
    public bool Boxes => _shown==LifePhase.Boxes;
    public bool Waving => _stage?.Flight.Wave>0;
    public int TrailLength => _length;
    public int Selected => (int)Branch;
    private bool Offering => Life.Phase==LifePhase.FreeFlight && Seconds>=FlightDirector.Delay;

    internal void Bind(WorldStage world,WorldSession session,WonderTree tree,SaveCoordinator saves,Action<string> cue)
    {
        _world=world;
        _session=session;
        _tree=tree;
        _saves=saves;
        _cue=cue;
        _picker=new(tree);
        _garden=new(tree);
        _collection=new(world);
        _collection.Apply(Life.Rewards?.Wear ?? default);
        _garden.Update(Life.Rewards ?? RewardLedger.Empty,tree.Evening,0);
        _hand=new AtlasTexture { Atlas=GD.Load<Texture2D>("res://ui/hand.svg"),Region=HandView.Tile(HandView.Shape.Stroke) };
        Size=GetViewport().GetVisibleRect().Size;
        Hide();
    }

    internal void InGarden(bool enabled)
    {
        _canPick=enabled;
        if (Life.Rewards is { } rewards)
        {
            _garden.Update(rewards,_tree.Evening,0);
            _collection.Apply(rewards.Wear);
        }
        Size=GetViewport().GetVisibleRect().Size;
        Visible=Previewing;
        if (Visible)
        {
            if(_adviseBranch)
            {
                _adviseBranch=false;
                _cue("N13");
            }
            if (Draft && _picture==null && _world.Easel.Actions>0)
                _picture=_world.Easel.GetNode<CanvasView>("Canvas").Preview();
            if (!Draft) _picture=null;
            _age+=(float)GetProcessDeltaTime();
            QueueRedraw();
        }
    }

    internal void Begin()
    {
        _canPick=false;
        Hide();
        if (!_saves.Writing) Enter();
    }

    private void Enter()
    {
        CancelPress();
        _shown=Life.Phase;
        Seconds=0;
        _hinted=false;
        if (_stage==null)
        {
            _world.Pet.Hide();
            _stage=new ChangeStage(this,_world,_tree,_picker.Tip(Branch),Life);
            _rewards=new(this,_session,_world,_stage,_tree,_garden,_collection,_cue);
            Show();
        }
        _stage.Enter(_shown);
        _stage.Pose(_shown,0,_age,0);
        _cue(_shown switch
        {
            LifePhase.Cocoon=>"M04", LifePhase.MagicNight=>"M05", LifePhase.Reveal=>"M06",
            LifePhase.Orbit=>"M07", _=>"M"
        });
        _rewards!.Enter(_shown);
        if (_shown>=LifePhase.FreeFlight)
        {
            var id=Life.Story;
            _tree.Present(id.ProfileId.ToString(),id.Generation,_session.State.Pet.Day,(int)Life.Color,true,true);
            _world.Map.GetNode<WonderTree>("Diorama/Grove/WonderTree").Present(
                id.ProfileId.ToString(),id.Generation,_session.State.Pet.Day,(int)Life.Color,true,true);
        }
    }

    internal void Tick(float dt)
    {
        Size=GetViewport().GetVisibleRect().Size;
        if (_saves.Writing && (_shown!=Life.Phase || _shown>=LifePhase.Boxes)) return;
        if (_shown!=Life.Phase) Enter();
        _age+=dt;
        Seconds+=dt;
        _stage!.Pose(_shown,(float)Seconds,_age,dt);
        if (_shown>=LifePhase.FreeFlight) _rewards!.Tick(dt);
        if (_shown>=LifePhase.Boxes) { QueueRedraw(); return; }
        if (!_hinted)
        {
            string key=_shown switch
            {
                LifePhase.Cocoon when Seconds>6.8=>"N14",
                LifePhase.WaitShell when Seconds>3=>"N15",
                LifePhase.Reveal when Seconds>7.3=>"N16",
                LifePhase.WaitFlight when Seconds>3=>"N17",
                _=>""
            };
            if (key.Length>0) { _cue(key); _hinted=true; }
        }
        if (_shown==LifePhase.FreeFlight)
        {
            if (_stage.Flight.Speed>2.8f)
            {
                _length=Math.Min(_length+1,_trail.Length);
                Array.Copy(_trail,0,_trail,1,_length-1);
                _trail[0]=_stage.Point;
            }
            else if (_length>0) _length--;
        }
        if (!_saves.Writing && Seconds>=Transformation.Duration(_shown)) Step(ChangeTrigger.Elapsed);
        QueueRedraw();
    }

    private void Step(ChangeTrigger trigger)
    {
        var story=Life.Story;
        _session.ChangeLife(s=>Transformation.Advance(s,story,_shown,trigger,Seconds));
        CancelPress();
    }

    public Vector2 Point(int id) => id switch
    {
        >=1 and <=3=>_world.Camera.UnprojectPosition(_picker.Tip((BranchChoice)id)),
        Confirm=>new Vector2(Size.X*.5f+238*Unit,Size.Y-113*Unit),
        Gift=>Size-new Vector2(114,113)*Unit,
        BackButton=>new Vector2(Size.X*.5f-238*Unit,Size.Y-113*Unit),
        Save or Keep=>new Vector2(Size.X*.5f+(id==Save ? -100 : 100)*Unit,Size.Y-120*Unit),
        Touch=>_stage!.Point,
        >=20=>_rewards!.Point(id),
        10 or 11=>_stage!.Flight.Seat(id-10),
        _=>Vector2.Zero
    };

    private int Hit(Vector2 at)
    {
        bool Near(int id,float r=69) => at.DistanceTo(Point(id))<r*Unit;
        if (Active)
        {
            if (Offering && Near(Gift)) return Gift;
            if (_shown is LifePhase.WaitShell or LifePhase.WaitFlight or LifePhase.FreeFlight &&
                Near(Touch,_shown==LifePhase.FreeFlight ? 96 : 180)) return Touch;
            return 0;
        }
        if (!_canPick || Life.Phase!=LifePhase.Living || !_world.Pointer.PageFree ||
            _world.Pointer.CapturedId!=0 || _world.Travel.InTransit || _world.Map.Opened) return 0;
        if (Previewing)
        {
            if (Near(BackButton)) return BackButton;
            if (Draft && _picture!=null && Near(Save)) return Save;
            if (Draft && Near(Keep)) return Keep;
            if (!Draft && Near(Confirm)) return Confirm;
        }
        return _picker.Hit(_world.Camera,at,51*Unit);
    }

    internal void CancelPress() => _down=0;
    internal void Interrupt() { CancelPress(); _rewards?.Interrupt(); }
    internal bool Back(InputEvent input)
    {
        if (!input.IsActionPressed("back") && !input.IsActionPressed("cancel")) return false;
        bool held=_down!=0;
        CancelPress();
        if(_shown>=LifePhase.Boxes) return _saves.Writing || _rewards!.Back();
        if (!Previewing) return held;
        if (!_saves.Writing) Select(BackButton);
        return true;
    }

    internal bool Handle(InputEventMouse mouse)
    {
        if (Life.Phase!=LifePhase.Living && !Active) return false;
        // A hover while publishing editor entry must not discard the selected gift.
        if(Active && _saves.Writing)
        {
            if(mouse is InputEventMouseMotion) return false;
            CancelPress();
            _rewards?.Release();
            return true;
        }
        if(_shown>=LifePhase.Boxes) return _rewards!.Handle(mouse);
        var at=mouse.Position;
        if (mouse is InputEventMouseMotion)
        {
            if (_down!=0 && at.DistanceTo(_press)>22*Unit) _down=-1;
            if (_shown==LifePhase.FreeFlight) _stage!.Flight.Follow(at,Size);
            return false;
        }
        int hit=Hit(at);
        if (mouse.IsActionPressed("primary"))
        {
            _press=at;
            _down=mouse is InputEventMouseButton { DoubleClick:true } || _saves.Writing ? 0 : hit;
            return Active || hit!=0;
        }
        if (!mouse.IsActionReleased("primary")) return Active;
        int down=_down;
        CancelPress();
        if (down>0 && hit==down && at.DistanceTo(_press)<22*Unit && !_saves.Writing)
            Select(hit);
        return Active || down!=0;
    }

    private void Select(int id)
    {
        var story=Life.Story;
        if (id==Touch)
        {
            if (_shown==LifePhase.FreeFlight) _stage!.Flight.Flap();
            else Step(_shown==LifePhase.WaitShell ? ChangeTrigger.Shell : ChangeTrigger.Butterfly);
            return;
        }
        if (id==Gift) { _session.ChangeLife(RewardLedger.Open); return; }
        if (id==Save) { _session.SaveBeforeChange(); return; }
        if (id==Keep) { _keep=_session.State.Draft?.Id; return; }
        if (id==Confirm)
        {
            var selected=Branch;
            _session.ChangeLife(s=>Transformation.Confirm(s,story,selected,_keep));
            return;
        }
        if (id==BackButton) _keep=null;
        var branch=id==BackButton ? BranchChoice.None : (BranchChoice)id;
        bool first=Life.Change==null;
        _session.ChangeLife(s=>Transformation.Preview(s,story,branch));
        if (first && Life.Change!=null) _adviseBranch=true;
        if (Life.Phase==LifePhase.Naming) { _canPick=false; Hide(); }
    }

    public override void _Notification(int what)
    {
        if (what==NotificationWMMouseExit) _stage?.Flight.Leave();
    }

    public override void _Draw()
    {
        if (_session==null || Unit<=0) return;
        void Badge(int id,FinishIcon icon) => FinishDrawing.Badge(this,Point(id),64*Unit,icon);
        if (Previewing)
        {
            var tip=Point(Selected);
            DrawArc(tip,49*Unit,0,Mathf.Tau,56,new("fffbb4"),4*Unit,true);
            BranchPicker.Sprinkle(this,Branch,tip,62*Unit,_age,Unit);
            Badge(BackButton,FinishIcon.Return);
            if (Draft)
            {
                if (_picture!=null)
                {
                    var rect=new Rect2(new Vector2(Size.X*.5f,Size.Y-308*Unit)-new Vector2(172,96)*Unit,
                        new Vector2(344,192)*Unit);
                    DrawRect(rect.Grow(9*Unit),new Color("a96c3d"));
                    DrawRect(rect.Grow(4*Unit),new Color("fffbed"));
                    DrawTextureRect(_picture,rect,false);
                    Badge(Save,FinishIcon.Book);
                }
                Badge(Keep,FinishIcon.Leaf);
            }
            else Badge(Confirm,FinishIcon.Done);
            return;
        }
        if (_stage==null) return;
        if (_shown>=LifePhase.Boxes) { _rewards!.Draw(); return; }
        if (_stage.Night>0) DrawRect(new Rect2(Vector2.Zero,Size),new Color(.12f,.1f,.45f,.37f*_stage.Night));
        if (_shown<LifePhase.Orbit)
        {
            float radius=_shown==LifePhase.Cocoon ? Mathf.Lerp(80,248,Mathf.SmoothStep(0,5,(float)Seconds)) : 248;
            BranchPicker.Sprinkle(this,Branch,_stage.Point,radius*Unit,_age,Unit*1.35f,
                _shown==LifePhase.Reveal ? (float)Seconds : 0);
            if (_hinted && _shown is LifePhase.WaitFlight or LifePhase.WaitShell)
                DrawTextureRect(_hand,new Rect2(_stage.Point+new Vector2(90,72+15*Mathf.Sin(3*_age))*Unit,
                    Vector2.One*116*Unit),false);
        }
        for (int i=0;i<_length;i++)
            DrawCircle(_trail[i],Unit*(8-i*.44f),new Color(1,.92f,.48f,.8f-i*.05f),true,-1,true);
        if (Offering) DrawGift(Point(Gift),Unit*.91f,new("e85867"));
    }

    private void DrawGift(Vector2 p,float u,Color color)
    {
        DrawCircle(p,67*u,new("fff6d8"),true,-1,true);
        DrawRect(new Rect2(p+new Vector2(-40,-20)*u,new Vector2(80,64)*u),color.Darkened(.13f));
        DrawRect(new Rect2(p+new Vector2(-47,-28)*u,new Vector2(94,22)*u),color);
        DrawRect(new Rect2(p+new Vector2(-9,-28)*u,new Vector2(18,72)*u),new Color("ffd455"));
        for (int side=-1;side<=1;side+=2)
            DrawArc(p+new Vector2(14*side,-37)*u,13*u,0,Mathf.Tau,24,new("ffb52e"),8*u,true);
    }
}
