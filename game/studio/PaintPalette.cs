using Godot;
using Pets.Rules;

namespace Pets;

public partial class PaintPalette : Control
{
    private TextureButton _back = null!;
    private int _brush = 1;
    private Ink _paint = Ink.Red;
    internal PaintTool Tool { get; private set; } = new();
    public int Thickness => Tool.Size;
    public int InkIndex => (int)Tool.Ink;
    private float Unit => Mathf.Min(Size.X / 17, Size.Y * .098f);
    private static readonly Color Cream = new("fffbd3"), Brown = new("864226");

    public override void _Ready()
    {
        _back = GetNode<TextureButton>("Back");
        Resized += Arrange;
        Arrange();
    }

    private void Arrange()
    {
        _back.Size = Vector2.One * Unit * 1.42f;
        _back.Position = ToolPoint(14) - _back.Size / 2;
    }

    public Vector2 ToolPoint(int index)
    {
        float offset = index < 3 ? -.18f : index < 11 ? 0 : .18f;
        if (index == 14) offset = .94f;
        return new(Size.X * .5f + Unit * (index - 7.35f + offset), Size.Y * .912f);
    }

    internal int Hit(Vector2 point)
    {
        for (int i = 0; i < 14; i++)
        {
            var d = (point - ToolPoint(i)).Abs();
            if (d.X <= Unit * .5f && d.Y <= Unit * .8f) return i;
        }
        return -1;
    }

    internal void Choose(int index)
    {
        if (index < 3) _brush = index;
        else if (index < 11) _paint = (Ink)(index - 3);
        Tool = index < 11 ? new(_paint, _brush) : new(Ink.Sponge, index - 11);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float u = Unit;
        var a = ToolPoint(0);
        var b = ToolPoint(13);
        void Board(float y, float thickness, string color)
        {
            var shift = Vector2.Down * (u * y);
            Pill(this, a + shift, b + shift, u * thickness, new Color(color));
        }
        Board(.08f, 1.42f, "723c27");
        Board(.035f, 1.39f, "c27536");
        Board(-.04f, 1.34f, "ffe599");
        Board(-.008f, 1.22f, "efac56");
        Board(.035f, 1.06f, "f4bb69");
        for (int i = 0; i < 14; i++)
        {
            var center = ToolPoint(i);
            bool selected = i < 3 ? Tool.Ink != Ink.Sponge && i == _brush
                : i < 11 ? i - 3 == InkIndex : Tool.Ink == Ink.Sponge && i - 11 == Thickness;
            if (selected)
            {
                DrawCircle(center, u * .506f, new Color("ffa209"), true, -1, true);
                DrawCircle(center, u * .457f, Cream, true, -1, true);
            }
            if (i is >= 3 and < 11)
                Swatch(center, CanvasView.Colors[i - 3], u);
            else if (i < 3)
                Brush(this, center + new Vector2(-.21f, selected ? .29f : .52f) * u, u, i, CanvasView.Colors[(int)_paint]);
            else
                Sponge(this, center + Vector2.Up * (selected ? .14f * u : 0), u, i - 11);
        }
    }

    private void Swatch(Vector2 p, Color ink, float u)
    {
        void Spot(Vector2 offset, float r, Color color) => DrawCircle(p + u * offset, u * r, color, true, -1, true);
        Spot(new(0,.026f), .398f, Brown);
        Spot(Vector2.Zero, .36f, ink.Darkened(.26f));
        Spot(new(0,-.045f), .317f, ink);
        Spot(new(-.082f,-.11f), .21f, ink.Lightened(.11f));
        Spot(new(-.14f,-.175f), .067f, new Color(1,1,1,.78f));
        Spot(new(-.025f,-.229f), .029f, Cream);
    }

    private static void Pill(CanvasItem item, Vector2 a, Vector2 b, float width, Color color)
    {
        item.DrawLine(a, b, color, width, true);
        item.DrawCircle(a, width / 2, color, true, -1, true);
        item.DrawCircle(b, width / 2, color, true, -1, true);
    }

    private static void Brush(CanvasItem item, Vector2 tip, float u, int size, Color ink)
    {
        var dir = new Vector2(.42f,-.91f) * u;
        void Band(float start, float end, float width, Color color, float shift = 0)
        {
            var p = tip + Vector2.Right * (shift * u);
            Pill(item, p + dir * start, p + dir * end, width * u, color);
        }
        float w = .123f + .084f * size;
        Band(.3f, 1.08f, .183f, Brown);
        Band(.31f, 1.08f, .139f, new Color("fa6551"));
        Band(.59f, 1.06f, .035f, new Color("ffd694"), -.033f);
        Band(.12f, .36f, w, new Color("75372a"));
        Band(.095f,.226f,w*.96f,ink);
        Band(.02f,.114f,w*.58f,ink);
        Band(.37f,.54f,w*.94f,new Color("587697"));
        Band(.39f,.525f,w*.81f,new Color("b1e3e3"));
        Band(.389f,.524f,w*.25f,Cream,-w*.22f);
    }

    private static void Sponge(CanvasItem item, Vector2 center, float u, int size)
    {
        u *= .69f + .21f * size;
        var along = new Vector2(.18f,-.065f) * u;
        void Layer(float offset, Color color)
        {
            var p = center + Vector2.Down * (offset * u);
            Pill(item, p - along, p + along, .382f * u, color);
        }
        Layer(.12f, new Color("21665d"));
        Layer(.062f, new Color("46bca7"));
        Layer(.01f, new Color("d78020"));
        Layer(-.086f, new Color("ffe252"));
        foreach (var p in Holes)
            item.DrawCircle(center + u * p, .041f * u, new Color("e49d25"), true, -1, true);
    }

    private static readonly Vector2[] Holes = [new(-.19f,0), new(-.07f,-.13f), new(.08f,-.06f), new(.19f,-.2f)];

    internal static void Cursor(CanvasItem item, Vector2 point, PaintTool tool, float scale, float u)
    {
        var color = CanvasView.Colors[(int)tool.Ink];
        float radius = CanvasView.Radius(tool) * scale;
        item.DrawCircle(point, radius, new Color(color,.46f), true, -1, true);
        item.DrawCircle(point, radius, new Color("724837"), false, 1.8f, true);
        item.DrawCircle(point, radius + 1.5f, Colors.White, false, 1.3f, true);
        var tip = point + new Vector2(.42f,-.91f) * (radius + 2);
        if (tool.Ink == Ink.Sponge) Sponge(item, tip + new Vector2(.2f,-.29f) * u, u, tool.Size);
        else Brush(item, tip, u, tool.Size, color);
    }
}
