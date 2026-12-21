using System;

namespace Pets.Rules;

public readonly record struct PageIntent(float Preview, int Direction);

public sealed class PageGesture
{
    public bool Active { get; private set; }

    private bool _horizontal;

    public void Begin(TargetKind owner, bool free)
    {
        Active = free && owner is TargetKind.Ground or TargetKind.Background;
        _horizontal = false;
    }

    public void Cancel() => Active = false;

    // Decide the axis from the first purposeful motion, in equal units on both axes.
    public void CheckAxis(float dx, float dy)
    {
        if (!Active || _horizontal || Math.Max(Math.Abs(dx), Math.Abs(dy)) < 0.012f) return;
        _horizontal = Math.Abs(dx) >= 1.6f * Math.Abs(dy);
        if (!_horizontal) Cancel();
    }

    // Signed displacement and release velocity are in viewport widths and widths/second.
    public PageIntent Update(float dx, float speed, bool released)
    {
        if (!Active) return default;
        if (released) Cancel();
        if (!_horizontal) return default;
        if (!released) return new(Math.Clamp(-dx / 0.18f, -1, 1), 0);
        float distance = Math.Abs(dx);
        bool flick = distance >= 0.06f && Math.Sign(dx) * speed >= 0.8f;
        return distance >= 0.12f || flick ? new(0, -Math.Sign(dx)) : default;
    }
}

public sealed class PageWheel
{
    private int _last;
    private ulong _at;

    public int Step(int direction, ulong ms, bool busy)
    {
        if (busy || direction == 0) return 0;
        if (direction == _last && ms - _at < 180) return 0;
        _at = ms;
        return _last = direction;
    }
}
