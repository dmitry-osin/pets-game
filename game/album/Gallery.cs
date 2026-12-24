using Godot;
using Pets.Rules;
using Pets.Storage;
using System;
using System.Threading.Tasks;

namespace Pets;

public partial class Gallery : Control
{
    internal static readonly Rect2 Paper = new(188,94,1224,680);
    internal bool Between { get; set; }
    internal static readonly Vector2 Heart = new(800,907), Previous = new(68,434), Next = new(1532,434);
    private static readonly Color Cream = new("fff6d8");
    private readonly Texture2D _house = GD.Load<Texture2D>("res://ui/home.svg");
    internal static readonly Vector2 House = new(992,907), Replace = new(608,907), Remove = new(416,907);
    internal bool OnWall { get; set; }
    internal Texture2D Pet => _corner.GetTexture();
    public Vector2 HousePoint() => _view.Screen(House);
    public Vector2 ReplacePoint() => _view.Screen(Replace);
    public Vector2 RemovePoint() => _view.Screen(Remove);
    private readonly Texture2D _heart = GD.Load<Texture2D>("res://album/heart.svg");
    private readonly Texture2D _leaf = GD.Load<Texture2D>("res://ui/page-leaf.svg");
    private readonly StyleBoxFlat _wood = new();
    private readonly LeafFace.Shape _left = new("LookLeft"), _up = new("LookUp"), _smile = new("Smile");
    private readonly LeafGaze.LookPose _pose = new();
    private SubViewport _corner = null!;
    private PageView _view = null!;
    private Texture2D? _picture;
    private readonly PictureReads<ArtReadResult> _reads = new();
    private Task<ArtReadResult>? _pending;
    private Guid _id;
    private bool _favorite, _multiple;
    private Vector2 _from, _look;
    private readonly Vector2[] _strokes = new Vector2[3];
    private float _age, _pulse;

    internal bool Multiple => _multiple;
    public bool Loaded => Visible && _pending == null;
    public bool Missing => Loaded && _picture == null;
    public string Artwork => _id.ToString();
    public Rect2 ImageRect() => new(_view.Screen(Paper.Position),Paper.Size*_view.Unit);
    public Vector2 HeartPoint() => _view.Screen(Heart);
    public Vector2 NextPoint() => _view.Screen(Next);

    public override void _Ready()
    {
        _view = GetNode<PageView>("../Picture");
        Resized += QueueRedraw;
        _corner = GetNode<SubViewport>("Corner");
        var model = _corner.GetNode<Node3D>("Leaf/Model");
        foreach (MeshInstance3D part in model.FindChildren("*","MeshInstance3D",true,false))
        {
            _left.Bind(part);
            _up.Bind(part);
            _smile.Bind(part);
        }
        model.FindChildren("*","Skeleton3D",true,false)[0].AddChild(_pose);
        SetProcess(false);
    }

    internal void Present(Guid id, ArtStore? store, bool favorite, bool multiple, Vector2 from)
    {
        _favorite = favorite;
        _multiple = multiple;
        if (Visible && _id == id)
        {
            _pulse = .35f;
            QueueRedraw();
            return;
        }
        _from = from;
        _id = id;
        _picture = null;
        _pending = store == null ? null : _reads.Read(() => store.Read(id));
        _age = _pulse = 0;
        Array.Clear(_strokes);
        _corner.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        Show();
        SetProcess(true);
        QueueRedraw();
    }

    internal void Dismiss()
    {
        Hide();
        SetProcess(false);
        _corner.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _picture = null;
        _reads.Clear();
        _pending = null;
    }

    private void ReadPicture()
    {
        if (_pending is not { IsCompleted: true } read) return;
        _pending = null;
        if (!read.IsCompletedSuccessfully || read.Result.Image is not { } pixels) return;
        _picture = PageView.Picture(pixels,1);

        // Visit real marks, including isolated dots, without grading the picture.
        int last = pixels.Length-1;
        for (int i=0; i<_strokes.Length; i++)
        {
            int k = i*last/3;
            int stop = k+pixels.Length;
            while (k<stop && pixels[k%pixels.Length]==(byte)Ink.Sponge) k++;
            if (k==stop) break;
            k %= pixels.Length;
            _strokes[i] = new((float)(k%CanvasView.Width)/CanvasView.Width,
                (float)(k/CanvasView.Width)/CanvasView.Height);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool redraw = _pending != null || _age <= .27f || _pulse > 0;
        ReadPicture();
        _age += dt;
        _pulse = Mathf.Max(0,_pulse-dt);
        var mark = _strokes[(int)(_age/1.35f)%_strokes.Length];
        var target = new Vector2(.88f-.73f*mark.X,.87f-.63f*mark.Y);
        _look = _look.Lerp(target,1-Mathf.Exp(-6*dt));
        _up.Set(_look.Y);
        _left.Set(_look.X);
        _smile.Set(.76f+.22f*Mathf.Sin(_age*3));
        _pose.Aim = new(-_look.X*.37f,_look.Y*.6f);
        _pose.Lift = .6f+Mathf.Sin(_age*3)*.24f;
        _pose.Wiggle = new Vector2(Mathf.Sin(_age*9),Mathf.Cos(_age*8))*(.075f+.3f*_pulse);
        if (redraw) QueueRedraw();
    }

    private void Layer(float margin,float radius,float dy,Color color)
    {
        _wood.SetCornerRadiusAll((int)radius);
        _wood.BgColor = color;
        var rect = Paper.Grow(margin);
        rect.Position += Vector2.Down*dy;
        DrawStyleBox(_wood,rect);
    }

    private void DrawFrame()
    {
        Layer(48,38,12,new("542523"));
        Layer(47,37,2,new("8b411e"));
        Layer(43,34,-1,new("ffcc78"));
        Layer(39,30,3,new("dc8541"));
        Layer(33,26,0,new("f4aa56"));
        for (int i=0; i<5; i++)
        {
            float y = 12+i*5;
            DrawLine(new(196,94-y),new(1404,96-y),new("e89a4c"),2,true);
            DrawLine(new(196,774+y),new(1404,772+y),new("e89a4c"),2,true);
        }
        Layer(14,15,0,new("ac5626"));
        Layer(10,10,3,Cream);
        for (int i=0; i<4; i++)
        {
            Vector2 p = new(i%2==0 ? 164 : 1436,i<2 ? 72 : 796);
            DrawCircle(p,13,new("974c25"),true,-1,true);
            DrawCircle(p-Vector2.Down*2,11,new("ffca38"),true,-1,true);
            DrawCircle(p-new Vector2(3,5),4,Cream,true,-1,true);
        }
        if (_picture != null) DrawTextureRect(_picture,Paper,false);
        else if (Missing)
        {
            var c = Paper.GetCenter();
            DrawCircle(c,51,new("f1ab46"),true,-1,true);
            DrawLine(c-Vector2.Down*28,c+Vector2.Down*8,Cream,11,true);
            DrawCircle(c+Vector2.Down*25,7,Cream,true,-1,true);
        }
    }

    public override void _Draw()
    {
        float unit = _view.Unit;
        if (!Visible || unit <= 0) return;
        float t = Mathf.SmoothStep(0,.27f,_age);
        DrawRect(new(Vector2.Zero,Size),new Color(.095f,.047f,.08f,.67f*t));
        Vector2 center = Paper.GetCenter();
        float zoom = Mathf.Lerp(.41f,1,t);
        DrawSetTransform(_view.Screen(_from.Lerp(center,t))-center*unit*zoom,0,Vector2.One*(unit*zoom));
        DrawFrame();
        if (t < 1) return;
        if (_multiple)
        {
            DrawTextureRect(_leaf,new(7,373,-122,122),false);
            DrawTextureRect(_leaf,new(1471,373,122,122),false);
        }
        if (!Between)
        {
            FinishDrawing.Badge(this,House,68,FinishIcon.House);
            DrawTextureRect(_house,new(House-Vector2.One*54,Vector2.One*108),false);
        }
        if (OnWall)
        {
            FinishDrawing.Badge(this,Replace,68,FinishIcon.Book);
            FinishDrawing.Badge(this,Remove,68,FinishIcon.House);
            DrawRect(new(Remove-new Vector2(41,32),new(82,58)),new("99542a"));
            DrawRect(new(Remove-new Vector2(34,25),new(68,44)),Cream);
            var mark = Remove+new Vector2(33,21);
            DrawCircle(mark,27,new("e55343"),true,-1,true);
            DrawLine(mark-Vector2.Right*16,mark+Vector2.Right*16,Cream,8,true);
        }
        DrawCircle(Heart+Vector2.Down*6,71,new("773d25"),true,-1,true);
        DrawCircle(Heart,70,new("f8af47"),true,-1,true);
        DrawCircle(Heart-Vector2.Down*3,63,Cream,true,-1,true);
        float side = (_favorite ? 111 : 97)+15*Mathf.Sin(_pulse*Mathf.Pi/.35f);
        var tint = _favorite ? Colors.White : new Color(1,1,1,.38f);
        DrawTextureRect(_heart,new(Heart-Vector2.One*side/2,Vector2.One*side),false,tint);
        DrawSetTransform(_view.Screen(new(1300,987)),0,new Vector2(1,.11f)*unit);
        DrawCircle(Vector2.Zero,165,new Color(.15f,.08f,.03f,.42f),true,-1,true);
        DrawSetTransform(_view.Screen(Vector2.Zero),0,Vector2.One*unit);
        DrawTextureRect(_corner.GetTexture(),new(1100,758,400,250),false);
    }
}
