using Godot;
using Pets.Rules;
using System;

namespace Pets;

// The existing dollhouse camera is borrowed only while the normal world is paused by the album.
public partial class PlacementView : Control
{
    private enum Hit { None, Back, Card, Room, Confirm }
    private Album _album = null!;
    private Gallery _gallery = null!;
    private WorldStage _world = null!;
    private SubViewport _stage = null!;
    private Camera3D _lens = null!;
    private readonly PictureFrame[] _frames = new PictureFrame[3];
    private readonly Texture2D _book = GD.Load<Texture2D>("res://ui/album.svg");
    private Texture2D? _work;
    private Texture2D? _old;
    private Vector3 _wide;
    private Vector2 _cursor, _extent;
    private Hit _pressed;
    private Location? _room, _zoomRoom;
    private float _zoom, _age, _finish;
    private bool _toWorld;
    private RoomPictures Pictures => _album.Pictures;
    private float Unit => Mathf.Min(Size.X/1600,Size.Y/1000);
    public int Selected => Pictures.State.Room is Location room ? (int)room : -1;
    public Vector2 BackPoint() => new(108*Unit,Size.Y-104*Unit);
    public Vector2 ConfirmPoint() => new(Size.X*.5f,Size.Y-101*Unit);
    public Vector2 CardPoint() => new(262*Unit,Size.Y*.42f);
    public Vector2 RoomPoint(int room) => Project(_frames[room].GetParent<Node3D>().GlobalPosition+new Vector3(0,2.65f,-2));
    public Vector2 FramePoint(int room) => Project(_frames[room].GlobalPosition);
    private Vector2 Project(Vector3 point) => _lens.UnprojectPosition(point)*Size/(Vector2)_stage.Size;

    public override void _Ready()
    {
        _album = GetParent<Album>();
        _gallery = GetNode<Gallery>("../Gallery");
        _world = _album.GetParent<WorldStage>();
        SetProcess(false);
    }

    internal void Present()
    {
        _stage = _world.House.PreparePlacement();
        _lens = _stage.GetNode<Camera3D>("Camera");
        _wide = _lens.Position;
        _work = _world.Map.Preview.Drawing(Pictures.State.Candidate);
        var house = _stage.GetNode<Node3D>("House");
        for (int i=0; i<3; i++)
            _frames[i] = house.GetNode<PictureFrame>($"Interior/{(Location)i}Set/Frame");
        _extent = Size;
        _zoom = _age = _finish = 0;
        _zoomRoom = null;
        _pressed = Hit.None;
        _old = null;
        if (Pictures.State.Room is Location room) ShowWork(room);
        Show();
        SetProcess(true);
        MoveCamera();
    }

    private void ShowWork(Location room)
    {
        _zoomRoom = room;
        var state = Pictures.State;
        _old = state.In(room)==state.Candidate ? null : _world.Map.Preview.Drawing(state.In(room));
        _frames[(int)room].Display(state.Candidate,_work);
    }

    private void Back()
    {
        if (Pictures.State.Room is Location room)
        {
            var id = Pictures.State.In(room);
            _frames[(int)room].Display(id,_world.Map.Preview.Drawing(id));
            Pictures.Overview();
            _album.RecordPictures();
            return;
        }
        bool studio = Pictures.State.FromStudio;
        Pictures.Cancel();
        Exit(studio);
    }

    private void Confirm()
    {
        _toWorld = Pictures.State.FromStudio || Pictures.State.Editing != null;
        if (!Pictures.Confirm()) return;
        Pictures.Edit(null);
        _album.RecordPictures(true);
        _finish = .68f;
    }

    private void Exit(bool toWorld)
    {
        SetProcess(false);
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        Hide();
        _old = _work = null;
        _album.EndPlacement(toWorld);
    }

    private Location? PickRoom(Vector2 p)
    {
        float unit = Size.Y/_lens.Size;
        for (int i=0; i<3; i++)
        {
            var offset = (p-RoomPoint(i)).Abs()/unit;
            if (offset.X<5.29f && offset.Y<3.35f) return (Location)i;
        }
        return null;
    }

    private Hit Target(Vector2 p)
    {
        if (_finish>0) return Hit.None;
        if (p.DistanceTo(BackPoint())<91*Unit) return Hit.Back;
        if (Selected>=0)
            return _zoom==1 && _work!=null && p.DistanceTo(ConfirmPoint())<96*Unit ? Hit.Confirm : Hit.None;
        if (_zoom>0) return Hit.None;
        if (new Rect2(CardPoint()-new Vector2(157,102)*Unit,new Vector2(314,204)*Unit).HasPoint(p)) return Hit.Card;
        return PickRoom(p)!=null ? Hit.Room : Hit.None;
    }

    internal void Interrupt() => _pressed = Hit.None;

    internal bool Interactive(Vector2 at) => Target(at)!=Hit.None;

    public override void _Notification(int what)
    {
        if (what==NotificationPaused || what==NotificationWMWindowFocusOut) _pressed = Hit.None;
    }

    internal void Handle(InputEvent input)
    {
        if (_finish>0) return;
        if (input.IsCanceled()) _pressed = Hit.None;
        else if (input.IsActionPressed("cancel") || input.IsActionPressed("back") || input.IsActionPressed("album"))
        {
            _pressed = Hit.None;
            Back();
        }
        else if (input is InputEventMouse mouse)
        {
            _cursor = mouse.Position;
            if (input.IsActionPressed("primary"))
            {
                _pressed = mouse is InputEventMouseButton {DoubleClick:true} ? Hit.None : Target(_cursor);
                _room = PickRoom(_cursor);
            }
            if (!input.IsActionReleased("primary")) return;
            var press = _pressed;
            _pressed = Hit.None;
            var hit = Target(_cursor);
            if (press == Hit.Back && hit == Hit.Back)
            {
                if (Selected<0 && Pictures.State.FromStudio) _world.Pointer.Pages?.ProtectReturn(_cursor);
                Back();
            }
            else if (press == Hit.Confirm && hit == Hit.Confirm) Confirm();
            else if (hit == Hit.Room && PickRoom(_cursor) is Location room &&
                (press==Hit.Card || press==Hit.Room && _room==room))
            {
                Pictures.Preview(room,Pictures.State.Candidate!.Value);
                ShowWork(room);
                _album.RecordPictures();
            }
        }
    }

    private void MoveCamera()
    {
        float t = Mathf.SmoothStep(0,1,_zoom);
        var focus = _zoomRoom.HasValue ? _frames[(int)_zoomRoom].GlobalPosition : Vector3.Zero;
        var close = focus + _lens.Basis.Z*40 - Vector3.Up*.46f;
        _lens.Position = _wide.Lerp(close,t);
        _lens.Size = Mathf.Lerp(Mathf.Max(23.5f,31*Size.Y/Size.X),Mathf.Max(5.2f,8.7f*Size.Y/Size.X),t);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_extent!=Size)
        {
            _extent = Size;
            _stage.Size = (Vector2I)(Size*Mathf.Min(1,1600/Size.Y));
            _pressed = Hit.None;
        }
        _age += dt;
        if (_finish>0)
        {
            _finish -= dt;
            if (_finish<=0) { Exit(_toWorld); return; }
        }
        else _zoom = Mathf.MoveToward(_zoom,Selected>=0 ? 1 : 0,dt/.57f);
        MoveCamera();
        QueueRedraw();
    }

    private void Card(Vector2 center,float scale,Texture2D? image)
    {
        var rect = new Rect2(center-new Vector2(135,75)*scale,new Vector2(270,150)*scale);
        DrawRect(rect.Grow(14*scale),new("a45322"));
        DrawRect(rect.Grow(9*scale),new("fff8d8"));
        if (image!=null) DrawTextureRect(image,rect,false);
    }

    public override void _Draw()
    {
        if (!Visible || Unit<=0) return;
        DrawTextureRect(_stage.GetTexture(),new(Vector2.Zero,Size),false);
        if (_zoom==0)
        {
            float u = Size.Y/_lens.Size;
            for (int i=0; i<3; i++)
            {
                var p = FramePoint(i);
                bool hovered = PickRoom(_cursor)==(Location)i;
                var r = new Vector2(1.38f,.94f)*u*_frames[i].Scale.X*(1+.045f*Mathf.Sin(5*_age+i));
                DrawRect(new Rect2(p-r,2*r),hovered ? new Color("adff54") : new Color("ffed74"),false,5*Unit,true);
                FinishDrawing.Star(this,p-r,Unit*13);
                FinishDrawing.Star(this,p+r,Unit*13);
            }
            Card(_pressed==Hit.Card ? _cursor : CardPoint(),Unit,_work);
        }
        if (_finish>0)
        {
            float t = 1-_finish/.68f;
            Vector2 start = FramePoint((int)_zoomRoom!.Value);
            Vector2 goal = new(115*Unit,Size.Y-108*Unit);
            if (_old!=null)
            {
                DrawTextureRect(_book,new(goal-Vector2.One*72*Unit,Vector2.One*144*Unit),false);
                Card(start.Lerp(goal,t),Unit*(1-t),_old);
            }
            for (int i=0; i<18; i++)
            {
                var p = _old==null ? start : start.Lerp(goal,t);
                p += Vector2.FromAngle(i*2.39f+t)*Unit*(65+i*7)*Mathf.Sin(Mathf.Pi*t);
                FinishDrawing.Star(this,p,Unit*17*Mathf.Sin(Mathf.Pi*t));
            }
            return;
        }
        FinishDrawing.Badge(this,BackPoint(),74*Unit,FinishIcon.Return);
        if (_zoom==1 && Selected>=0 && _work!=null)
            FinishDrawing.Badge(this,ConfirmPoint(),81*Unit,FinishIcon.Done);
        DrawTextureRect(_gallery.Pet,new(Size-new Vector2(450,263)*Unit,new Vector2(400,250)*Unit),false);
    }
}
