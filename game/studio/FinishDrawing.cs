using Godot;
using Pets.Rules;
using System;

namespace Pets;

internal enum FinishIcon { Book, House, Brush, Leaf, Clear, Return, Done }

public partial class FinishDrawing : Control
{
    [Export] public Texture2D House { get; set; } = null!;
    internal event Action<FinishChoice>? Chosen;
    internal event Action? ClearAccepted;
    public bool Clearing { get; private set; }
    private Texture2D? _picture;
    private Control _palette = null!;
    private Easel _easel = null!;
    private float _elapsed;
    private int _held = -1;
    private Vector2 _lastRelease;
    private ulong _guardUntil;
    private float Unit => Mathf.Min(Size.X/1.49f,Size.Y);
    private static readonly Color Cream = new("fffbd3"), Edge = new("733c29");

    public override void _Ready()
    {
        _palette = GetNode<Control>("../Palette");
        _easel = GetNode<Easel>("../..");
        SetProcess(false);
    }

    internal void Present(Texture2D picture,bool clearing)
    {
        _picture = picture;
        Clearing = clearing;
        _elapsed = 0;
        _held = -1;
        _palette.Hide();
        Show();
        SetProcess(true);
        QueueRedraw();
    }

    internal void Dismiss()
    {
        _held = -1;
        _picture = null;
        _palette.Show();
        Hide();
        SetProcess(false);
    }

    internal void Interrupt()
    {
        _held = -1;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_elapsed >= 1.05f) SetProcess(false);
        QueueRedraw();
    }

    public Vector2 ButtonPoint(int index)
    {
        float offset = index < 4 ? index - 1.5f : index - 4.5f;
        return new(Size.X*.5f + Unit*.258f*offset,Size.Y*.785f);
    }

    private int Hit(Vector2 point)
    {
        for (int i = Clearing ? 4 : 0; i < (Clearing ? 6 : 4); i++)
            if (point.DistanceTo(ButtonPoint(i)) < Unit*.118f) return i;
        return -1;
    }

    internal bool RepeatedClick(InputEventMouseButton press)
    {
        bool repeated = _guardUntil != 0 && (press.DoubleClick || Time.GetTicksMsec() <= _guardUntil)
            && press.Position.DistanceTo(_lastRelease) <= 7;
        _guardUntil = 0;
        return repeated;
    }

    internal bool Handle(InputEvent input)
    {
        if (input.IsActionPressed("back") || input.IsActionPressed("cancel"))
        {
            Dismiss();
            return true;
        }
        if (input.IsCanceled())
        {
            Interrupt();
            return true;
        }
        if (input is InputEventKey) return !input.IsAction("pause");
        if (input is not InputEventMouse mouse) return false;
        int target = Hit(mouse.Position);
        if (input.IsActionPressed("primary"))
        {
            _held = _elapsed >= .26f ? target : -1;
            QueueRedraw();
            return target >= 0;
        }
        if (input.IsActionReleased("primary") && _held >= 0)
        {
            bool confirm = _held == target;
            Interrupt();
            if (confirm)
            {
                _lastRelease = mouse.Position;
                _guardUntil = Time.GetTicksMsec() + 300;
                Accept(target);
            }
            return true;
        }
        return _held >= 0;
    }

    private void Accept(int index)
    {
        if (index >= 2) Dismiss();
        if (index == 4) ClearAccepted?.Invoke();
        else if (index < 4) Chosen?.Invoke((FinishChoice)index);
    }

    public override void _Draw()
    {
        if (_picture == null) return;
        float u = Unit;
        float t = Mathf.SmoothStep(0,.35f,_elapsed);
        // Leave blank paper under the lifted picture without changing the editable texture.
        var source = _easel.PaperRect();
        DrawRect(source,CanvasView.Colors[(int)Ink.Sponge]);
        DrawRect(new Rect2(Vector2.Zero,Size),new Color(.14f,.055f,.095f,.56f*t));
        var size = new Vector2(.90f,.50f)*u;
        var center = Size * new Vector2(.5f,.355f) - Vector2.Down*u*.045f*Mathf.Sin(t*Mathf.Pi);
        var rect = new Rect2(source.Position.Lerp(center-size/2,t),source.Size.Lerp(size,t));
        Frame(rect,u);
        if (_elapsed < 1.05f) Stars(rect,u);
        float pop = Mathf.SmoothStep(.07f,.29f,_elapsed);
        if (pop < .02f) return;
        for (int i = Clearing ? 4 : 0; i < (Clearing ? 6 : 4); i++)
        {
            var p = ButtonPoint(i);
            float r = u*.102f*pop*(i==_held ? .9f : 1);
            Badge(this,p,r,(FinishIcon)i);
            if (i==1) DrawTextureRect(House,new Rect2(p-Vector2.One*r*.815f,Vector2.One*r*1.63f),false);
        }
    }

    private void Frame(Rect2 rect, float u)
    {
        void Border(float grow,float drop,Color color)
        {
            var frame = rect.Grow(u*grow);
            frame.Position += Vector2.Down*(drop*u);
            DrawRect(frame,color);
        }
        Border(.031f,.019f,new Color(0,0,0,.24f));
        Border(.028f,.01f,Edge);
        Border(.027f,0,new Color("ffd87a"));
        Border(.02f,0,new Color("de8940"));
        Border(.01f,0,Cream);
        DrawTextureRect(_picture!,rect,false);
        foreach (var corner in Corners)
        {
            var at = rect.GetCenter() + (rect.Size*.5f + Vector2.One*u*.014f)*corner;
            DrawCircle(at,u*.009f,Edge);
            DrawCircle(at-Vector2.Down*u*.002f,u*.008f,new Color("ffcd49"));
            DrawCircle(at-Vector2.One*u*.003f,u*.003f,Cream);
        }
    }

    private static readonly Vector2[] Corners = [new(-1,-1),new(1,-1),new(-1,1),new(1,1)];

    private void Stars(Rect2 rect, float u)
    {
        for (int i=0;i<24;i++)
        {
            float t = (_elapsed-(i%5)*.064f)/.79f;
            if (t is <= 0 or >= 1) continue;
            var direction = Vector2.FromAngle(i*Mathf.Tau/24);
            var border = direction / Mathf.Max(Mathf.Abs(direction.X),Mathf.Abs(direction.Y));
            var p = rect.GetCenter() + rect.Size*.5f*border + u*(direction*.102f+Vector2.Up*.055f)*t;
            Star(this,p,u*(.013f+.006f*(i%3))*Mathf.Sin(Mathf.Pi*t));
        }
    }

    internal static void Star(Control c,Vector2 p,float r)
    {
        // Subpixel stars degenerate when the first or last animation sample rounds to zero.
        if (r < .75f) return;
        var x = Vector2.Right*r;
        var y = Vector2.Down*r;
        c.DrawCircle(p,r,new Color(1,.8f,.14f,.26f),true,-1,true);
        c.DrawColoredPolygon([p-y,p+x*.25f-y*.24f,p+x,p+x*.25f+y*.24f,
            p+y,p-x*.25f+y*.24f,p-x,p-x*.25f-y*.24f],Cream);
    }

    internal static void Badge(Control c,Vector2 p,float r,FinishIcon icon)
    {
        var tint = icon switch
        {
            FinishIcon.Done or FinishIcon.Return => new Color("6dc72e"),
            FinishIcon.Clear => new Color("ef7751"),
            FinishIcon.Book => new Color("8bd8ef"),
            FinishIcon.House => new Color("ffcf76"),
            FinishIcon.Brush => new Color("fdb5b0"),
            _ => new Color("fff096")
        };
        Vector2 At(float x,float y) => p+new Vector2(x,y)*r;
        void Disk(float y,float scale,Color color) => c.DrawCircle(At(0,y),r*scale,color,true,-1,true);
        Disk(.085f,1,Edge);
        Disk(.038f,1,new Color("dc833d"));
        Disk(0,1,new Color("ffe198"));
        Disk(0,.926f,Cream);
        Disk(0,.88f,tint.Darkened(.22f));
        Disk(-.05f,.82f,tint);
        Disk(-.12f,.705f,tint.Lightened(.19f));
        void Path(Vector2[] points,float width,Color color)
        {
            c.DrawPolyline(points,color,r*width,true);
            foreach (var a in points) c.DrawCircle(a,r*width/2,color,true,-1,true);
        }
        switch (icon)
        {
            case FinishIcon.Done:
                Path([At(-.48f,0),At(-.14f,.36f),At(.51f,-.3f)],.23f,new Color("368826"));
                Path([At(-.48f,-.07f),At(-.14f,.29f),At(.51f,-.37f)],.23f,Cream);
                break;
            case FinishIcon.Brush:
                c.DrawCircle(At(.19f,.36f),r*.24f,new Color("e44034"));
                PaintPalette.Brush(c,At(-.38f,.63f),r*1.45f,2,new Color("e44034"));
                break;
            case FinishIcon.Book:
                for (int side=-1;side<=1;side+=2)
                {
                    float d = side;
                    Path([At(0,.44f),At(.28f*d,.34f),At(.6f*d,.32f)],.145f,new Color("86435b"));
                    Path([At(.6f*d,.32f),At(.6f*d,-.37f)],.145f,new Color("b54343"));
                    c.DrawColoredPolygon([At(0,.36f),At(.25f*d,.27f),At(.56f*d,.26f),
                        At(.56f*d,-.47f),At(.25f*d,-.45f),At(0,-.34f)],Cream);
                    for (int i=0;i<3;i++)
                        Path([At(.14f*d,-.17f+i*.133f),At(.44f*d,-.225f+i*.133f)],.044f,new Color("d8a873"));
                }
                Path([At(0,-.34f),At(0,.365f)],.041f,new Color("eab374"));
                c.DrawColoredPolygon([At(.29f,-.46f),At(.45f,-.47f),At(.45f,-.11f),At(.37f,-.19f),At(.29f,-.11f)],new Color("ec4942"));
                break;
            case FinishIcon.Leaf:
                c.DrawColoredPolygon([At(-.48f,.36f),At(-.51f,.02f),At(-.42f,-.25f),At(-.2f,-.38f),
                    At(.62f,-.6f),At(.52f,.06f),At(.31f,.37f),At(-.06f,.49f)],new Color("469a34"));
                c.DrawColoredPolygon([At(-.48f,.36f),At(-.51f,.02f),At(-.42f,-.25f),At(-.2f,-.38f),
                    At(.62f,-.6f),At(.02f,.06f)],new Color("85ce30"));
                Path([At(-.6f,.54f),At(-.21f,.14f),At(.4f,-.37f)],.077f,Cream);
                Path([At(-.19f,-.17f),At(-.21f,.14f),At(.18f,.15f)],.052f,Cream);
                break;
            case FinishIcon.Clear:
                c.DrawColoredPolygon([At(-.43f,-.57f),At(.21f,-.57f),At(.45f,-.33f),
                    At(.45f,.56f),At(-.43f,.56f)],Cream);
                c.DrawColoredPolygon([At(.21f,-.57f),At(.21f,-.33f),At(.45f,-.33f)],new Color("ddaa6d"));
                Path([At(-.19f,-.18f),At(.19f,.21f)],.13f,new Color("da4930"));
                Path([At(-.19f,.21f),At(.19f,-.18f)],.13f,new Color("da4930"));
                break;
            case FinishIcon.Return:
                Path([At(-.4f,-.13f),At(.22f,-.13f),At(.38f,.01f),At(.39f,.21f),At(.25f,.37f),At(.06f,.37f)],.17f,Cream);
                Path([At(-.16f,-.43f),At(-.48f,-.13f),At(-.16f,.14f)],.17f,Cream);
                break;
        }
    }
}
