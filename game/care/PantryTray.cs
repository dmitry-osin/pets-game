using Godot;
using Pets.Rules;

namespace Pets;

// Local coordinates are shared by the painted rim, pile, counter and hit test.
public partial class PantryTray : Control
{
    internal const float Width = 480;
    internal readonly Vector2 Center = new(240, 178);
    internal bool Berries { get; set; }
    internal Texture2D? Icon { get; set; }
    internal string Count { get; private set; } = "";
    private PileSize _pile;
    private float _lift;
    private bool _raised;
    private static readonly int[][] Rows = [[], [1], [2], [2,1], [3,2,1], [4,3,2,1]];

    internal void Fill(PileSize pile, string count)
    {
        _pile = pile;
        Count = count;
        _lift = 0;
        _raised = false;
        QueueRedraw();
    }

    private Vector2 Local(Vector2 point) => (point - GlobalPosition) / Scale;
    internal bool Contains(Vector2 point) => new Rect2(0, -52, Width, 420).HasPoint(Local(point));
    internal bool Hit(Vector2 point) => _pile != PileSize.Hidden &&
        new Rect2(70, 45, 340, 280).HasPoint(Local(point));

    internal void Lift(bool raised)
    {
        if (_raised == raised) return;
        _raised = raised;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        float goal = _raised ? 1 : 0;
        _lift = Mathf.MoveToward(_lift, goal, (float)delta * 7);
        QueueRedraw();
        if (_lift == goal) SetProcess(false);
    }

    private void Box(Rect2 rect, int radius, Color color)
    {
        using var style = new StyleBoxFlat { BgColor = color, CornerDetail = 14 };
        style.SetCornerRadiusAll(radius);
        DrawStyleBox(style, rect);
    }

    private void Dot(Vector2 p, float r, Color color) => DrawCircle(p, r, color, true, -1, true);

    public override void _Draw()
    {
        Box(new(-4, 9, 488, 370), 84, new("39211527"));
        Box(new(3, 10, 474, 362), 83, new("40251d40"));
        Box(new(0, 0, 480, 360), 82, new("834322"));
        Box(new(3, 2, 474, 350), 80, new("bf7234"));
        Box(new(6, 2, 468, 341), 77, new("ffdb88"));
        Box(new(20, 15, 440, 316), 63, new("9c5225"));
        Box(new(24, 21, 432, 304), 60, new("e5a056"));
        Box(new(31, 31, 418, 288), 53, new("fff4d8"));
        Color check = Berries ? new("fa81993d") : new("f7ad483d");
        for (int i = 0; i < 10; i++)
            DrawLine(new(60, 59+i*26), new(420, 59+i*26), check, 13);
        for (int i = 0; i < 14; i++)
            DrawLine(new(71+i*26, 47), new(71+i*26, 304), check, 13);
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < 17; i++)
                Weave(new(84+19*i, side == 0 ? 10 : 337), new(6, -6));
            for (int i = 0; i < 10; i++)
                Weave(new(side == 0 ? 13 : 467, 86+19*i), new(6, 6));
            for (int end = 0; end < 2; end++)
            for (int i = 1; i < 6; i++)
            {
                float a = (side + 2 * end + i/6f) * Mathf.Pi/2;
                var origin = new Vector2(side == end ? 398 : 82, end == 0 ? 268 : 80);
                Weave(origin + Vector2.Right.Rotated(a)*69, new Vector2(6,6).Rotated(a));
            }
        }
        Badge();
        if (_lift > 0)
        {
            Spark(new(89, 133), 19*_lift);
            Spark(new(380, 172), 15*_lift);
            Spark(new(355, 93), 10*_lift);
        }
        if (_pile == PileSize.Hidden) return;
        Apples();
        Counter();
    }

    private void Spark(Vector2 center, float r)
    {
        DrawSetTransform(center);
        Vector2[] star = [new(0,-r),new(.25f*r,-.23f*r),new(.8f*r,0),new(.25f*r,.23f*r),
            new(0,r),new(-.25f*r,.23f*r),new(-.8f*r,0),new(-.25f*r,-.23f*r)];
        DrawColoredPolygon(star, new("ffc12e"));
        Dot(Vector2.Zero, r*.31f, new("fffbd3"));
        DrawSetTransform(Vector2.Zero);
    }

    private void Weave(Vector2 center, Vector2 axis)
    {
        DrawLine(center-axis, center+axis, new("be713c"), 5, true);
        DrawLine(center-axis+Vector2.Right*3, center+axis+Vector2.Right*3, new("ffedac"), 3, true);
    }

    private void Badge()
    {
        var c = new Vector2(240, 8);
        Dot(c + Vector2.Down*4, 58, new("94552a"));
        Dot(c, 56, new("ffe399"));
        Dot(c, 50, Berries ? new("b44064") : new("517e36"));
        Dot(c, 46, Berries ? new("eb7893") : new("89be4a"));
        for (int i = 0; i < 24; i++)
            DrawArc(c, 41, i*Mathf.Tau/24, (i+.55f)*Mathf.Tau/24, 4, new("fff2cc"), 2, true);
        if (!Berries)
        {
            DrawTextureRect(Icon!, new(c - Vector2.One*35, Vector2.One*70), false);
            return;
        }
        for (int i = 0; i < 17; i++)
            Dot(c + new Vector2(0, -6 + 1.7f*i), 21-i*.92f, new("be2436"));
        for (int i = 0; i < 13; i++)
            Dot(c + new Vector2(-2, -5 + 1.65f*i), 19-i*.88f, new("fa4541"));
        Dot(c + new Vector2(-11, -9), 4, new("ff8774"));
        for (int i = 0; i < 5; i++)
        {
            var tip = c + Vector2.Up*16 + Vector2.Up.Rotated((i-2)*1.13f)*15;
            DrawLine(c + Vector2.Up*16, tip, new("388431"), 9, true);
            Dot(tip, 4.5f, new("388431"));
            DrawLine(c + Vector2.Up*19, tip, new("8dce3f"), 4, true);
        }
        for (int i = 0; i < 3; i++)
        for (int j = 0; j < 3-i; j++)
            Dot(c + new Vector2((j - 1 + .5f*i)*10, i*10-3), 2.2f, new("ffed9a"));
    }

    private void Apples()
    {
        var rows = Rows[(int)_pile];
        float side = rows.Length switch { 1 => 161, 2 => 121, 3 => 95, _ => 77 };
        float step = side*.72f;
        float bottom = 163 + (rows.Length-1)*step*.31f;
        float shadow = rows[0]*step*.48f;
        Box(new(240-shadow, bottom+step*.34f, 2*shadow, 24), 12, new("94482035"));
        for (int row = rows.Length-1; row >= 0; row--)
        for (int j = 0; j < rows[row]; j++)
        {
            float x = j - (rows[row]-1)*.5f;
            var at = new Vector2(240 + x*step, bottom - row*step*.62f - _lift*12);
            DrawSetTransform(at, x*.16f);
            DrawTextureRect(Icon!, new(Vector2.One*(-side/2), Vector2.One*side), false);
        }
        DrawSetTransform(Vector2.Zero);
    }

    private void Counter()
    {
        var font = ThemeDB.FallbackFont;
        const int size = 76;
        var width = font.GetStringSize(Count, fontSize:size).X;
        float scale = Mathf.Min(.5f, 304/width);
        float half = Mathf.Clamp(width*scale*.5f+32, 54, 190);
        var c = new Vector2(240,281);
        Vector2[] edge = new Vector2[32];
        for (int i = 0; i < edge.Length; i++)
        {
            float a = i*Mathf.Tau/edge.Length;
            edge[i] = c + new Vector2(half*Mathf.Cos(a), 34*Mathf.Sin(a)*(1-.55f*Mathf.Pow(Mathf.Abs(Mathf.Cos(a)),6)));
        }
        DrawSetTransform(Vector2.Down*5);
        DrawColoredPolygon(edge, new("a35523"));
        DrawSetTransform(Vector2.Zero);
        DrawColoredPolygon(edge, new("ffce79"));
        DrawPolyline([.. edge,edge[0]], new("995028"), 4, true);
        DrawLine(c+new Vector2(half-2,0), c+new Vector2(half+12,6), new("995028"),6,true);
        DrawArc(c+new Vector2(0,half*2-27),half*2,4.51f,4.91f,24,new("ffeaab"),3,true);
        DrawSetTransform(c,0,Vector2.One*scale);
        DrawString(font, new(-width/2,(font.GetAscent(size)-font.GetDescent(size))*.5f), Count,
            fontSize:size,modulate:new("582b17"));
        DrawSetTransform(Vector2.Zero);
    }
}
