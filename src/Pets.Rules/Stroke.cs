using System;
using System.Collections.Generic;

namespace Pets.Rules;

public enum Ink { Red, Orange, Yellow, Green, Blue, Purple, Brown, Black, Sponge }

public readonly record struct PaintTool(Ink Ink, int Size)
{
    public PaintTool() : this(Ink.Red, 1) { }
}

public readonly record struct StrokePoint(float U, float V, bool Start);
public sealed record StrokeData(PaintTool Tool, StrokePoint[] Points);

// A press owns one action, even if it contains several disconnected runs.
public sealed class Stroke(PaintTool tool)
{
    private readonly List<StrokePoint> _points = [];
    private (float U, float V)? _last;
    public int Count => _points.Count;
    public StrokePoint this[int index] => _points[index];
    public StrokeData End() => new(tool, _points.ToArray());

    public void Add(float u, float v)
    {
        if (!float.IsFinite(u) || !float.IsFinite(v))
        {
            _last = null;
            return;
        }

        var previous = _last;
        _last = (u, v);
        bool inside = Inside(u, v);
        if (previous is not { } p)
        {
            if (inside) Append(u, v, true);
            return;
        }

        bool wasInside = Inside(p.U, p.V);
        if (wasInside && !inside) Clip(p.U, p.V, u, v, false);
        if (!wasInside && inside) Clip(u, v, p.U, p.V, true);
        if (inside) Append(u, v, false);
    }

    private static bool Inside(float u, float v) => u is >= 0 and <= 1 && v is >= 0 and <= 1;

    private void Clip(float u, float v, float x, float y, bool start)
    {
        // Start on the inside and stop at the first side hit by the ray.
        static float Limit(float a, float b) => b < 0 ? a / (a - b) : b > 1 ? (1 - a) / (b - a) : 1;
        float t = Math.Min(Limit(u, x), Limit(v, y));
        Append(Math.Clamp(u + t * (x - u), 0, 1), Math.Clamp(v + t * (y - v), 0, 1), start);
    }

    private void Append(float u, float v, bool start)
    {
        if (!start && _points.Count > 0 && _points[^1].U == u && _points[^1].V == v) return;
        _points.Add(new(u, v, start));
    }
}
