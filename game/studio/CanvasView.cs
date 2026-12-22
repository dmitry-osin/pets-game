using Godot;
using Pets.Rules;
using System;
using System.Runtime.InteropServices;

namespace Pets;

// The paper keeps its own resolution. Window changes only affect the projection.
public partial class CanvasView : MeshInstance3D
{
    internal const int Width = 1440, Height = 800;
    internal static readonly Color[] Colors =
    [
        new("ee3145"), new("ff8220"), new("ffcf0a"), new("45bf52"),
        new("2985ee"), new("9147db"), new("94482b"), new("231e32"), new("fffbed")
    ];
    private readonly StandardMaterial3D _paper = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = Colors[(int)Ink.Sponge]
    };
    private byte[] _pixels = [];
    private Image? _image;
    private ImageTexture? _texture;
    private Span<uint> Pixels => MemoryMarshal.Cast<byte, uint>(_pixels.AsSpan());

    public override void _Ready()
    {
        MaterialOverride = _paper;
        SetProcess(false);
    }

    internal static float Radius(PaintTool tool) =>
        (tool.Size switch { 0 => 6, 1 => 15, _ => 31 }) * (tool.Ink == Ink.Sponge ? 1.65f : 1);

    internal static Vector2 UV(StrokePoint point) => new(point.U, point.V);

    public void Apply(StrokeData stroke)
    {
        for (int i = 0; i < stroke.Points.Length; i++)
            Mark(stroke.Tool, stroke.Points[Math.Max(i - 1, 0)], stroke.Points[i]);
    }

    internal void Mark(PaintTool tool, StrokePoint from, StrokePoint to)
    {
        if (_pixels.Length == 0)
        {
            _pixels = new byte[Width * Height * 4];
            Pixels.Fill(Colors[(int)Ink.Sponge].ToAbgr32());
        }
        var scale = new Vector2(Width, Height);
        var b = UV(to) * scale;
        var a = to.Start ? b : UV(from) * scale;
        var ink = Colors[(int)tool.Ink].ToAbgr32();
        // Sweep short capsules to bound the raster work on long diagonal moves.
        int pieces = Math.Max(1, Mathf.CeilToInt(a.DistanceTo(b) / 42));
        for (int i = 0; i < pieces; i++)
            Capsule(a.Lerp(b, (float)i / pieces), a.Lerp(b, (float)(i + 1) / pieces), Radius(tool), ink);
        SetProcess(true);
    }

    private void Capsule(Vector2 a, Vector2 b, float radius, uint ink)
    {
        var pixels = Pixels;
        int x0 = Math.Max(0, (int)(Math.Min(a.X, b.X) - radius));
        int x1 = Math.Min(Width, Mathf.CeilToInt(Math.Max(a.X, b.X) + radius));
        int y0 = Math.Max(0, (int)(Math.Min(a.Y, b.Y) - radius));
        int y1 = Math.Min(Height, Mathf.CeilToInt(Math.Max(a.Y, b.Y) + radius));
        var axis = b - a;
        float inverse = 1 / Math.Max(.0001f, axis.LengthSquared());
        for (int y = y0; y < y1; y++)
        for (int x = x0; x < x1; x++)
        {
            var point = new Vector2(x + .5f, y + .5f) - a;
            float t = Math.Clamp(point.Dot(axis) * inverse, 0, 1);
            if ((point - axis * t).LengthSquared() <= radius * radius)
                pixels[y * Width + x] = ink;
        }
    }

    // One upload per dirty frame, including a final dot immediately before a pause.
    public override void _Process(double delta)
    {
        SetProcess(false);
        if (_image == null)
        {
            _image = Image.CreateFromData(Width, Height, false, Image.Format.Rgba8, _pixels);
            _paper.AlbedoColor = Godot.Colors.White;
            _paper.AlbedoTexture = _texture = ImageTexture.CreateFromImage(_image);
            return;
        }
        _image.SetData(Width, Height, false, Image.Format.Rgba8, _pixels);
        _texture!.Update(_image);
    }

    public int InkAt(float u, float v)
    {
        if (_pixels.Length == 0 || u is < 0 or >= 1 || v is < 0 or >= 1) return -1;
        uint value = Pixels[(int)(v * Height) * Width + (int)(u * Width)];
        for (int i = 0; i < (int)Ink.Sponge; i++)
            if (value == Colors[i].ToAbgr32()) return i;
        return -1;
    }
}
