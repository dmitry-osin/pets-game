using System;
using System.Collections.Generic;
using System.Numerics;

namespace Pets.Rules;

public sealed record DraftReference(Guid Id, bool AtEasel);
public readonly record struct InkRun(int Start, int Length);
public sealed record PaintChange(Ink Ink, InkRun[] Runs);
public sealed record DraftSnapshot(Guid Id, PaintTool Brush, PaintTool Tool, byte[] Basis,
    PaintChange[] Changes, int Cursor);

// A single mask accumulates the live stroke. The immutable log stores covered spans,
// including eraser passes. Revisiting a pixel many times still costs one span.
public sealed class DraftHistory
{
    public const int Width = 1440, Height = 800, Limit = 50;
    private readonly List<PaintChange> _changes = [];
    private readonly byte[] _pixels = new byte[Width * Height];
    private readonly byte[] _mask = new byte[Width * Height];
    private byte[] _basis = [];
    private bool _shared;
    private int _first = Width * Height, _end;
    private DraftSnapshot? _snapshot;
    private Ink _pending;
    public PaintTool Brush { get; private set; } = new();
    public PaintTool Tool { get; private set; } = new();
    public int Cursor { get; private set; }
    public PaintChange? LastChange { get; private set; }
    public bool CanRedo => Cursor < _changes.Count;
    public Ink InkAt(int x, int y) => (Ink)_pixels[y * Width + x];
    public ReadOnlySpan<byte> Pixels => _pixels;
    public Guid Id { get; private set; }

    public DraftHistory(DraftSnapshot? saved = null)
    {
        if (saved != null)
        {
            Id = saved.Id;
            _basis = saved.Basis;
            _shared = true;
            _changes.AddRange(saved.Changes);
            Cursor = saved.Cursor;
            Brush = saved.Brush;
            Tool = saved.Tool;
            _snapshot = saved;
        }
        Replay();
    }

    private void Changed()
    {
        Id = Guid.NewGuid();
        _snapshot = null;
    }

    public void Choose(PaintTool tool)
    {
        if (Tool == tool) return;
        Tool = tool;
        if (tool.Ink != Ink.Sponge) Brush = tool;
        Changed();
    }

    public static float Radius(PaintTool tool) =>
        (tool.Size switch { 0 => 6, 1 => 15, _ => 31 }) * (tool.Ink == Ink.Sponge ? 1.65f : 1);

    // Clipped endpoints are supplied by Stroke. Notify the display only for touched rows.
    public void Mark(PaintTool tool, StrokePoint from, StrokePoint to, Action<int,int,Ink>? paint = null)
    {
        _pending = tool.Ink;
        var b = new Vector2(to.U * Width, to.V * Height);
        var a = to.Start ? b : new Vector2(from.U * Width, from.V * Height);
        int pieces = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(a,b) / 42));
        for (int i = 0; i < pieces; i++)
            Capsule(Vector2.Lerp(a,b,(float)i/pieces), Vector2.Lerp(a,b,(float)(i+1)/pieces), Radius(tool), paint);
        if (_snapshot != null || Id == Guid.Empty) Changed();
    }

    private void Capsule(Vector2 a, Vector2 b, float radius, Action<int,int,Ink>? paint)
    {
        int x0 = Math.Max(0, (int)(Math.Min(a.X, b.X) - radius));
        int x1 = Math.Min(Width, (int)MathF.Ceiling(Math.Max(a.X, b.X) + radius));
        int y0 = Math.Max(0, (int)(Math.Min(a.Y, b.Y) - radius));
        int y1 = Math.Min(Height, (int)MathF.Ceiling(Math.Max(a.Y, b.Y) + radius));
        var axis = b - a;
        float inverse = 1 / Math.Max(.0001f, axis.LengthSquared());
        for (int y = y0; y < y1; y++)
        {
            int left = x1, right = x0;
            for (int x = x0; x < x1; x++)
            {
                var point = new Vector2(x + .5f, y + .5f) - a;
                float t = Math.Clamp(Vector2.Dot(point, axis) * inverse, 0, 1);
                if ((point - axis * t).LengthSquared() > radius * radius) continue;
                left = Math.Min(x,left);
                right = x+1;
            }
            if (right <= left) continue;
            int start = y * Width + left, length = right - left;
            _mask.AsSpan(start,length).Fill(1);
            _pixels.AsSpan(start,length).Fill((byte)_pending);
            _first = Math.Min(_first,start);
            _end = Math.Max(_end,start+length);
            paint?.Invoke(start,length,_pending);
        }
    }

    private PaintChange Pending()
    {
        List<InkRun> runs = [];
        for (int i = _first; i < _end;)
        {
            int skip = _mask.AsSpan(i,_end-i).IndexOf((byte)1);
            if (skip < 0) break;
            i += skip;
            int length = _mask.AsSpan(i,_end-i).IndexOf((byte)0);
            if (length < 0) length = _end-i;
            runs.Add(new(i,length));
            i += length;
        }
        return new(_pending, runs.ToArray());
    }

    public void Push(StrokeData stroke)
    {
        if (_end == 0)
            for (int i = 0; i < stroke.Points.Length; i++)
                Mark(stroke.Tool, stroke.Points[Math.Max(i-1,0)], stroke.Points[i]);
        if (_end == 0) return;
        // A periodic save may have captured the already visible prefix.
        var change = _snapshot?.Changes[^1] ?? Pending();
        _mask.AsSpan(_first, _end-_first).Clear();
        _first = _pixels.Length;
        _end = 0;
        _changes.RemoveRange(Cursor, _changes.Count-Cursor);
        if (Cursor == Limit)
        {
            if (_snapshot != null) _basis = _snapshot.Basis;
            else if (_shared || _basis.Length == 0)
            {
                _basis = Flatten(_basis, _changes[0]);
                _shared = false;
            }
            else Apply(_basis,_changes[0]);
            _changes.RemoveAt(0);
            Cursor--;
        }
        _changes.Add(change);
        Cursor++;
        if (_snapshot == null) Changed();
        else _shared = true;
    }

    private static byte[] Flatten(byte[] basis, PaintChange change)
    {
        var next = new byte[Width*Height];
        if (basis.Length == 0) Array.Fill(next, (byte)Ink.Sponge);
        else basis.CopyTo(next,0);
        Apply(next,change);
        return next;
    }

    private static void Apply(byte[] target, PaintChange change)
    {
        foreach (var run in change.Runs) target.AsSpan(run.Start, run.Length).Fill((byte)change.Ink);
    }

    private void Replay()
    {
        if (_basis.Length == 0) Array.Fill(_pixels, (byte)Ink.Sponge);
        else _basis.CopyTo(_pixels,0);
        for (int i=0; i<Cursor; i++) Apply(_pixels,_changes[i]);
    }

    public bool Undo()
    {
        if (Cursor == 0 || _end != 0) return false;
        LastChange = _changes[--Cursor];
        Replay();
        Changed();
        return true;
    }

    public bool Redo()
    {
        if (!CanRedo || _end != 0) return false;
        LastChange = _changes[Cursor++];
        Apply(_pixels,LastChange);
        Changed();
        return true;
    }

    public void ClearConfirmed()
    {
        _basis = [];
        _shared = false;
        LastChange = null;
        _changes.Clear();
        Array.Clear(_mask);
        _first = _pixels.Length;
        _end = Cursor = 0;
        Replay();
        Changed();
    }

    public DraftSnapshot Capture()
    {
        if (_snapshot != null) return _snapshot;
        if (Id == Guid.Empty) Changed();
        _shared = true;
        if (_end == 0) return _snapshot = new(Id,Brush,Tool,_basis,_changes.ToArray(),Cursor);
        // Never split an in-progress gesture in the live history just to save its prefix.
        int skip = Cursor == Limit ? 1 : 0;
        var basis = skip == 0 ? _basis : Flatten(_basis,_changes[0]);
        var actions = new PaintChange[Cursor+1-skip];
        _changes.CopyTo(skip,actions,0,Cursor-skip);
        actions[^1] = Pending();
        return _snapshot = new(Id,Brush,Tool,basis,actions,actions.Length);
    }
}
