using Godot;
using Pets.Rules;
using System;
using System.Runtime.InteropServices;

namespace Pets;

// The paper keeps its own resolution. Window changes only affect the projection.
public partial class CanvasView : MeshInstance3D
{
    internal const int Width = DraftHistory.Width, Height = DraftHistory.Height;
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
    private DraftHistory? _history;
    private bool _refresh;
    private Action<int,int,Ink> _paint = null!;
    internal DraftHistory History => _history ??= new DraftHistory();
    internal Guid Version => _history?.Id ?? Guid.Empty;
    private byte[] _pixels = [];
    private Image? _image;
    private ImageTexture? _texture;
    private Span<uint> Pixels => MemoryMarshal.Cast<byte, uint>(_pixels.AsSpan());

    public override void _Ready()
    {
        _paint = Paint;
        MaterialOverride = _paper;
        SetProcess(false);
    }

    internal static float Radius(PaintTool tool) => DraftHistory.Radius(tool);

    internal static Vector2 UV(StrokePoint point) => new(point.U, point.V);

    public void Apply(StrokeData stroke)
    {
        History.Push(stroke);
        Refresh();
    }

    internal Texture2D Preview()
    {
        // A dot and the finish click may be received before the next render tick.
        if (IsProcessing() || _texture == null)
        {
            if (_texture == null) Refresh();
            Upload();
        }
        return _texture!;
    }

    internal void NewSheet()
    {
        _history = new DraftHistory();
        Refresh();
    }

    internal void Restore(DraftSnapshot draft)
    {
        _history = new(draft);
        Refresh();
    }

    internal void Refresh()
    {
        _refresh = true;
        SetProcess(true);
    }

    internal void Mark(PaintTool tool, StrokePoint from, StrokePoint to) =>
        History.Mark(tool,from,to,_paint);

    private void Paint(int start, int count, Ink ink)
    {
        if (_pixels.Length == 0) Refresh();
        if (!_refresh) Pixels.Slice(start,count).Fill(Colors[(int)ink].ToAbgr32());
        SetProcess(true);
    }

    private void RefreshPixels()
    {
        _refresh = false;
        if (_pixels.Length == 0) _pixels = new byte[Width * Height * 4];
        Span<uint> colors = stackalloc uint[Colors.Length];
        for (int i=0; i<Colors.Length; i++) colors[i] = Colors[i].ToAbgr32();
        var target = Pixels;
        var source = History.Pixels;
        for (int i=0; i<source.Length; i++) target[i] = colors[source[i]];
    }

    // One upload per dirty frame, including a final dot immediately before a pause.
    public override void _Process(double delta) => Upload();

    private void Upload()
    {
        SetProcess(false);
        if (_refresh) RefreshPixels();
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
        if (_history == null || u is < 0 or >= 1 || v is < 0 or >= 1) return -1;
        var ink = _history.InkAt((int)(u*Width), (int)(v*Height));
        return ink == Ink.Sponge ? -1 : (int)ink;
    }
}
