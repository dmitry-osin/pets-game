using Godot;
using Pets.Storage;
using Pets.Rules;
using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Pets;

public partial class PageView : TextureRect
{
    internal static readonly Vector2 Back = new(115,913), Previous = new(68,532), Next = new(1532,532), Studio = new(1120,806);
    internal Vector2 Tab => new(_pages ? 1512 : 1240,335);
    internal Texture2D? Origin { get; set; }
    internal static readonly Vector2 Hearts = new(1512,710);
    internal ArtworkCatalog Catalog { get; set; } = ArtworkCatalog.Empty;
    internal bool Enlarged { get; set; }
    internal Control? Clock { get; set; }
    internal bool Filtered { get; set; }
    internal static Vector2 CenterOf(int i) => new(i < 2 ? 480 : 1120,i%2 == 0 ? 293 : 705);
    internal int Hit(Vector2 p)
    {
        for (int i=0; i<_works.Length; i++)
        {
            var offset = (p-CenterOf(i)).Abs();
            if (offset.X <= 280 && offset.Y <= 172) return i;
        }
        return -1;
    }
    internal PictureState Pictures { get; set; }
    private readonly Texture2D _wishes = GD.Load<Texture2D>("res://ui/wishes.svg");
    internal static Vector2 Badge(int slot,Location room) =>
        CenterOf(slot)+new Vector2(((int)room-1)*106,136);

    internal (int Slot,Location Room)? BadgeAt(Vector2 point)
    {
        for (int i=0; i<_works.Length; i++)
        for (int j=0; j<3; j++)
            if (Pictures.In((Location)j)==_works[i] && point.DistanceTo(Badge(i,(Location)j))<=49)
                return (i,(Location)j);
        return null;
    }

    private void RoomBadge(int slot,Location room)
    {
        At(Badge(slot,room));
        Dot(Vector2.Down*3,40,new("975421"));
        Dot(Vector2.Zero,39,Honey);
        Dot(Vector2.Zero,34,Cream);
        if (room==Location.Kitchen)
            DrawTextureRectRegion(_wishes,new(-30,-30,60,60),new(256,0,256,256));
        else if (room==Location.Studio)
        {
            At(Badge(slot,room)+new Vector2(3,3),0,.57f);
            Palette();
        }
        else
        {
            DrawRect(new(-23,-10,45,19),new("69bdf3"));
            Pill(new(-22,-19),new(-22,16),7,Ink);
            Pill(new(22,-6),new(22,16),7,Ink);
            Pill(new(-21,9),new(22,9),6,Ink);
            Dot(new(-12,-10),8,Colors.White);
        }
    }

    internal Guid Work(int i) => _works[i];
    internal int Count => _works.Length;
    // The pause button keeps its physical size even in a small window.
    internal float Unit
    {
        get
        {
            float fit = Mathf.Min(Size.X/1600,Size.Y/1000);
            if (Clock == null) return fit;
            float room = Size.X/2 + Clock.OffsetLeft - 4;
            return room > 0 ? Mathf.Min(fit,room/(Gallery.Paper.Size.X/2+12)) : fit;
        }
    }
    internal Vector2 Screen(Vector2 p) => Size/2+(p-Center)*Unit;
    internal Vector2 Local(Vector2 p) => Center+(p-Size/2)/Unit;

    private static readonly Vector2 Center = new(800,500);
    private static readonly Color[] Fabric = [new("ff9294"),new("80cf6d"),new("76bfee"),new("ba96ef")];
    private static readonly Color Cream = new("fff9da"), Honey = new("ffaf18"), Ink = new("814128");
    private readonly Texture2D _heart = GD.Load<Texture2D>("res://album/heart.svg");
    private readonly Texture2D _back = GD.Load<Texture2D>("res://ui/return-leaf.svg");
    private readonly Texture2D _leaf = GD.Load<Texture2D>("res://ui/page-leaf.svg");
    private readonly Texture2D?[] _images = new Texture2D?[4];
    private Guid[] _works = [];
    private bool _pages, _invitation, _prev, _next;
    private float _time, _turn;
    private readonly PictureReads<byte[]?[]> _reads = new();
    private Task<byte[]?[]>? _loading;

    internal void Clear()
    {
        _reads.Clear();
        _loading = null;
        _works = [];
        Array.Clear(_images);
        Origin = null;
        Catalog = ArtworkCatalog.Empty;
    }

    internal void Display(bool pages, bool invitation, bool prev, bool next, ArtStore? store, Guid[] works)
    {
        _pages = pages;
        _invitation = invitation;
        _prev = prev;
        _next = next;
        if (_works.AsSpan().SequenceEqual(works))
        {
            QueueRedraw();
            return;
        }
        Array.Clear(_images);
        _works = works;
        _reads.Clear();
        // The worker only sees immutable ids and bytes. A new spread replaces the pending result.
        _loading = works.Length == 0 || store == null ? null :
            _reads.Read(() => Array.ConvertAll(works, id => store.Read(id).Preview));
        QueueRedraw();
    }

    internal void Tick(float seconds, float turn)
    {
        if (_loading is { IsCompleted: true } pending)
        {
            _loading = null;
            if (pending.IsCompletedSuccessfully)
            {
                var data = pending.Result;
                for (int i=0; i<data.Length; i++)
                    if (data[i] is { } pixels) _images[i] = Picture(pixels,5);
            }
            else GD.PushWarning("Unable to read drawing previews.");
            QueueRedraw();
        }
        if (_turn != turn || _invitation) QueueRedraw();
        _time = seconds;
        _turn = turn;
    }

    internal static ImageTexture Picture(byte[] data,int divisor)
    {
        var buffer = new byte[data.Length*4];
        var pixels = MemoryMarshal.Cast<byte,uint>(buffer.AsSpan());
        Span<uint> colors = stackalloc uint[CanvasView.Colors.Length];
        for (int i=0; i<colors.Length; i++) colors[i] = CanvasView.Colors[i].ToAbgr32();
        for (int i=0; i<data.Length; i++) pixels[i] = colors[data[i]];
        using var image = Image.CreateFromData(CanvasView.Width/divisor,CanvasView.Height/divisor,false,Image.Format.Rgba8,buffer);
        return ImageTexture.CreateFromImage(image);
    }

    private void At(Vector2 p,float angle=0,float scale=1) =>
        DrawSetTransform(Screen(p),angle,Vector2.One*(Unit*scale));

    public override void _Draw()
    {
        if (Unit <= 0) return;
        if (_pages && _turn < .45f)
        {
            if (_invitation) PaintSun();
            for (int i=0; i<_works.Length; i++) Frame(i);
            if (!Enlarged && _prev) Arrow(Previous,true);
            if (!Enlarged && _next) Arrow(Next,false);
        }
        if (_pages && !Catalog.Favorites.IsEmpty)
        {
            At(Hearts);
            Pill(new(-57,6),new(4,6),132,new("913651"));
            Pill(new(-57,0),new(4,0),129,new("f97991"));
            Pill(new(-57,-6),new(4,-6),112,Filtered ? Cream : new("ffb9c9"));
            DrawTextureRect(_heart,new(-52,-53,98,98),false);
        }
        At(Tab);
        Pill(new(-57,6),new(4,6),132,new("904b23"));
        Pill(new(-57,0),new(4,0),129,new("ffac24"));
        Pill(new(-57,-6),new(4,-6),112,new("ffdc61"));
        Palette();
        At(Back);
        DrawTextureRect(_back,new(-103,-57,206,114),false);
        if (Origin != null) DrawTextureRect(Origin,new(6,-33,64,64),false);
    }

    private void Arrow(Vector2 at,bool flip)
    {
        At(at);
        DrawTextureRect(_leaf,new(-61,-61,flip ? -122 : 122,122),false);
    }

    private void Dot(Vector2 p,float r,Color color) => DrawCircle(p,r,color,true,-1,true);

    private void Pill(Vector2 a,Vector2 b,float w,Color color)
    {
        DrawLine(a,b,color,w,true);
        Dot(a,w/2,color);
        Dot(b,w/2,color);
    }

    private void Palette()
    {
        Dot(new(-8,2),48,new("a46137"));
        Dot(new(-8,-3),46,Cream);
        Dot(new(4,11),10,new("ca813b"));
        for (int i=0; i<5; i++)
        {
            var p = new Vector2(-8,-3)+Vector2.FromAngle(2.1f+i*.79f)*31;
            Dot(p,10,CanvasView.Colors[i]);
            Dot(p-new Vector2(3,3),3,Colors.White);
        }
        PaintPalette.Brush(this,new(12,33),79,1,CanvasView.Colors[5]);
    }

    private void Border(float y,Color color)
    {
        DrawRect(new(-279,y-139,558,278),color);
        Pill(new(-248,y-139),new(248,y-139),62,color);
        Pill(new(-248,y+139),new(248,y+139),62,color);
    }

    private void Frame(int i)
    {
        var p = CenterOf(i);
        At(p,(i is 0 or 3 ? -.018f : .018f),1-_turn*_turn);
        Border(8,new("bd845c"));
        Border(0,Fabric[i]);
        bool hung = Pictures.Count(_works[i])>0;
        var rect = hung ? new Rect2(-207,-143,414,230) : new Rect2(-255,-142,510,284);
        DrawRect(rect.Grow(9),Cream);
        if (_images[i] is { } texture) DrawTextureRect(texture,rect,false);
        else if (_loading == null)
        {
            Dot(Vector2.Zero,37,Fabric[i]);
            Pill(new(0,-18),new(0,4),11,Cream);
            Dot(new(0,18),6,Cream);
        }
        for (int j=-12; j<=12; j++)
        {
            Pill(new(j*19-5,-160),new(j*19+5,-160),3,Cream);
            Pill(new(j*19-5,160),new(j*19+5,160),3,Cream);
        }
        Vector2 corner = new(i < 2 ? -248 : 248,i%2 == 0 ? -142 : 142);
        for (int j=0; j<5; j++) Dot(corner+Vector2.FromAngle(j*Mathf.Tau/5)*17,13,Cream);
        Dot(corner,13,Honey);
        if (Catalog.Favorites.Contains(_works[i]))
            DrawTextureRect(_heart,new(-corner-new Vector2(32,32),Vector2.One*64),false);
        if (hung && _turn == 0)
            for (int j=0; j<3; j++)
                if (Pictures.In((Location)j)==_works[i]) RoomBadge(i,(Location)j);
    }

    private void PaintSun()
    {
        At(new(1120,481));
        DrawRect(new(-236,-131,472,262),CanvasView.Colors[8]);
        float t = Mathf.Clamp(_time/2.5f,0,1);
        var tip = Vector2.FromAngle(t*Mathf.Tau)*65;
        if (t > 0) DrawArc(Vector2.Zero,65,0,t*Mathf.Tau,70,Honey,13,true);
        int rays = Mathf.Min(12,(int)(Mathf.Max(0,_time-2.5f)*9));
        for (int i=0; i<rays; i++)
        {
            var d = Vector2.FromAngle(i*Mathf.Tau/12);
            tip = d*111;
            Pill(d*85,tip,13,Honey);
        }
        if (rays == 12)
        {
            Dot(Vector2.Zero,63,new("ffda3e"));
            for (int side=-1; side<=1; side+=2)
            {
                Dot(new(side*23,-9),7,Ink);
                Dot(new(side*40,9),9,new("ff9062"));
            }
            DrawArc(new(0,4),26,.38f,2.77f,24,Ink,6,true);
            tip = new(143,76+Mathf.Sin(_time*5)*10);
        }
        if (rays < 12)
        {
            // A trail of light connects Leaf's movement with the magic brush.
            for (int i=0; i<17; i++)
            {
                float f = (_time*.85f+i/17f)%1;
                Vector2 pos = new Vector2(-685,74).Lerp(tip,f) - Vector2.Down*(92*Mathf.Sin(f*Mathf.Pi));
                float r = Mathf.Sin(f*Mathf.Pi)*(i%3 == 0 ? 9 : 5);
                if (r < .7f) continue;
                Dot(pos,r,Honey);
                Dot(pos,r*.56f,Cream);
            }
        }
        PaintPalette.Brush(this,tip,112,1,Honey);
        At(Studio);
        Pill(new(-56,8),new(56,8),120,new("39773b"));
        Pill(new(-56,0),new(56,0),119,new("90d531"));
        At(Studio-new Vector2(43,0),0,.87f);
        Palette();
        At(Studio+new Vector2(48,0));
        DrawTextureRect(_leaf,new(-54,-54,108,108),false);
    }
}
