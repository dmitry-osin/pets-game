using Godot;
using Pets.Rules;

namespace Pets;

// Local coordinates are shared by the painted rim, pile, counter and hit test.
public partial class PantryTray : Control
{
    internal const float Width = 480;
    internal readonly Vector2 Center = new(240, 178);
    internal bool Berries { get; set; }
    internal Texture2D[] Icons { get; set; } = [];
    private readonly System.Collections.Generic.List<Pile> _piles = new(8);
    private sealed class Pile(FruitKind kind, PileSize size, string count)
    {
        public readonly FruitKind Kind = kind;
        public readonly PileSize Size = size;
        public readonly string Count = count;
        public Rect2 Bounds;
        public float Lift;
    }
    private FruitKind? _raised;
    private static readonly int[][] Rows = [[], [1], [2], [2,1], [3,2,1], [4,3,2,1]];

    internal void Fill(Pantry stock)
    {
        _piles.Clear();
        _raised = null;
        foreach (var kind in FruitLibrary.Kinds)
        {
            if ((FruitCatalog.Get(kind).Plant == FruitPlant.BerryBush) != Berries) continue;
            var count = stock.Count(kind);
            if (!count.IsZero) _piles.Add(new(kind, PileView.For(count), PileView.Label(count)));
        }
        int columns = _piles.Count switch { <= 3 => _piles.Count, <= 4 => 2, <= 6 => 3, _ => 4 };
        for (int i = 0; i < _piles.Count; i++)
        {
            float width = 412f / columns;
            float height = columns == _piles.Count ? 252 : 126;
            int row = i / columns;
            int inRow = Mathf.Min(columns, _piles.Count - row*columns);
            float x = Center.X + (i % columns - inRow*.5f)*width;
            _piles[i].Bounds = new(x, 64 + row*height, width, height);
        }
        QueueRedraw();
    }

    private Vector2 Local(Vector2 point) => (point - GlobalPosition) / Scale;
    internal bool Contains(Vector2 point) => new Rect2(0, -52, Width, 420).HasPoint(Local(point));
    internal string Label(FruitKind kind)
    {
        foreach (var pile in _piles)
            if (pile.Kind == kind) return pile.Count;
        return "0";
    }

    internal Vector2? Point(FruitKind kind)
    {
        foreach (var pile in _piles)
            if (pile.Kind == kind) return GlobalPosition + pile.Bounds.GetCenter()*Scale;
        return null;
    }

    internal FruitKind? Hit(Vector2 point)
    {
        var local = Local(point);
        foreach (var pile in _piles)
            if (pile.Bounds.HasPoint(local)) return pile.Kind;
        return null;
    }

    internal void Lift(FruitKind? raised)
    {
        if (_raised == raised) return;
        _raised = raised;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        bool moving = false;
        foreach (var pile in _piles)
        {
            float goal = _raised == pile.Kind ? 1 : 0;
            pile.Lift = Mathf.MoveToward(pile.Lift, goal, (float)delta * 7);
            moving |= pile.Lift != goal;
        }
        QueueRedraw();
        SetProcess(moving);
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
        foreach (var pile in _piles) DrawPile(pile);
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
        var icon = Icons[(int)(Berries ? FruitKind.Strawberry : FruitKind.Apple)];
        DrawTextureRect(icon, new(c - Vector2.One*35, Vector2.One*70), false);
    }

    private void DrawPile(Pile pile)
    {
        var bounds = pile.Bounds;
        var center = bounds.GetCenter();
        var rows = Rows[(int)pile.Size];
        float unit = Mathf.Min(bounds.Size.Y / 252, bounds.Size.X / 210);
        float side = unit * (rows.Length switch { 1 => 161, 2 => 121, 3 => 95, _ => 77 });
        side = Mathf.Min(side, (bounds.Size.X - 10) / (1 + (rows[0]-1)*.72f));
        float step = Mathf.Min(side*.72f, (bounds.Size.X - 10) / rows[0]);
        float bottom = center.Y + (rows.Length-1)*side*.223f - unit*28;
        float shadow = rows[0]*step*.48f;
        Box(new(center.X-shadow, bottom+side*.24f, 2*shadow, 24*unit), 12, new("94482035"));
        if (pile.Lift > 0)
        {
            Spark(center + new Vector2(-85,-43)*unit, 17*unit*pile.Lift);
            Spark(center + new Vector2(79,-61)*unit, 14*unit*pile.Lift);
        }
        for (int row = rows.Length-1; row >= 0; row--)
        for (int j = 0; j < rows[row]; j++)
        {
            float x = j - (rows[row]-1)*.5f;
            var at = new Vector2(center.X + x*step, bottom - row*side*.446f - pile.Lift*12*unit);
            DrawSetTransform(at, x*.16f);
            DrawTextureRect(Icons[(int)pile.Kind], new(Vector2.One*(-side/2), Vector2.One*side), false);
        }
        DrawSetTransform(Vector2.Zero);
        Counter(pile.Count, center + Vector2.Down*91*unit, unit, bounds.Size.X-12);
    }

    private void Counter(string count, Vector2 center, float unit, float available)
    {
        var font = ThemeDB.FallbackFont;
        const int size = 76;
        float width = font.GetStringSize(count, fontSize:size).X;
        float half = Mathf.Clamp(width*.25f+32, 54, available*.5f/unit-6);
        float scale = Mathf.Min(.5f, (2*half-38)/width);
        Vector2[] edge = new Vector2[32];
        for (int i = 0; i < edge.Length; i++)
        {
            float a = i*Mathf.Tau/edge.Length;
            edge[i] = new(half*Mathf.Cos(a), 34*Mathf.Sin(a)*(1-.55f*Mathf.Pow(Mathf.Abs(Mathf.Cos(a)),6)));
        }
        DrawSetTransform(center+Vector2.Down*(5*unit),0,Vector2.One*unit);
        DrawColoredPolygon(edge, new("a35523"));
        DrawSetTransform(center,0,Vector2.One*unit);
        DrawColoredPolygon(edge, new("ffce79"));
        DrawPolyline([.. edge,edge[0]], new("995028"), 4, true);
        DrawLine(new(half-2,0), new(half+12,6), new("995028"),6,true);
        DrawArc(new(0,half*2-27),half*2,4.51f,4.91f,24,new("ffeaab"),3,true);
        DrawSetTransform(center,0,Vector2.One*scale*unit);
        DrawString(font, new(-width/2,(font.GetAscent(size)-font.GetDescent(size))*.5f), count,
            fontSize:size,modulate:new("582b17"));
        DrawSetTransform(Vector2.Zero);
    }
}
