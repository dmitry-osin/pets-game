using System.Collections.Generic;
using System.Numerics;

namespace Pets.Rules;

public enum Intent { None, Pending, Click, Held, Drag }

public sealed class PointerSpeed
{
    private const int WindowMs = 60;
    private readonly record struct Reading(long Time, Vector2 Point);
    private readonly List<Reading> _recent = new(WindowMs + 2);
    private Reading _last;

    public Vector2 Velocity { get; private set; }
    public float Value => Velocity.Length();

    public PointerSpeed(long startMs) => Reset(startMs);

    public void Reset(long startMs)
    {
        _recent.Clear();
        Velocity = default;
        _last = new(startMs, Vector2.Zero);
        _recent.Add(_last);
    }

    public void Sample(long ms, float step, float vertical = 0)
    {
        if (ms - _last.Time >= WindowMs && step == 0 && vertical == 0)
        {
            Reset(ms);
            return;
        }

        if (ms > _last.Time && _last.Time > _recent[^1].Time)
            _recent.Add(_last);
        _last = new(ms, _last.Point + new Vector2(step, vertical));
        Trim(ms - WindowMs);
        var start = LastStroke();
        // Multiple input events can arrive together on the same frame.
        Velocity = (_last.Point - start.Point) * (1000f / System.Math.Max(16, ms - start.Time));
    }

    private void Trim(long cutoff)
    {
        int first = 0;
        while (first + 1 < _recent.Count && _recent[first + 1].Time <= cutoff)
            first++;
        _recent.RemoveRange(0, first);

        var oldest = _recent[0];
        if (oldest.Time >= cutoff)
            return;
        // Interpolate across the window boundary even at low input rates.
        var next = _recent.Count == 1 ? _last : _recent[1];
        float t = (float)(cutoff - oldest.Time) / (next.Time - oldest.Time);
        _recent[0] = new(cutoff, Vector2.Lerp(oldest.Point, next.Point, t));
    }

    private Reading LastStroke()
    {
        // Walk back to the last turn, ignoring sub-tolerance hand tremor.
        var turn = _last;
        for (int i = _recent.Count - 1; i >= 0; i--)
        {
            var step = turn.Point - _recent[i].Point;
            if (step.LengthSquared() <= Gesture.MoveTolerance * Gesture.MoveTolerance)
                continue;
            if (turn != _last && Vector2.Dot(step, _last.Point - turn.Point) <= 0)
                return turn;
            turn = _recent[i];
        }
        return _recent[0];
    }
}

public sealed class Gesture
{
    // Distance is measured from the press, in fractions of the shorter viewport side.
    public const float MoveTolerance = 0.01f;
    private const long HoldMs = 500;
    private const long LiftMs = 250;
    private long _start;
    private Intent _intent;
    private ViewMode _view;

    public Target Owner { get; private set; }
    public bool Moved { get; private set; }
    public bool Carrying => Owner.Kind == TargetKind.Leaf && _intent == Intent.Held;
    public bool Active => Owner.Kind != TargetKind.None;

    public void Begin(Target target, long ms, ViewMode view = default)
    {
        if (Active || target.Kind == TargetKind.None)
            return;

        _view = view;
        Owner = target;
        _start = ms;
        _intent = Intent.Pending;
        Moved = false;
    }

    public void ResumeCarry(ulong petId, long ms)
    {
        if (Active) return;
        Begin(new(TargetKind.Leaf, petId), ms);
        Moved = true;
        _intent = Intent.Held;
    }

    public void ResumeDrag(Target target, long ms)
    {
        Begin(target, ms);
        Moved = true;
        _intent = Intent.Drag;
    }

    // A stationary near-hold is distinct from a moving caress or a short tap.
    public bool ShortLift(long ms) => !Moved && _intent==Intent.Pending &&
        _view.Allows(Intent.Held) && ms-_start is >=180 and <LiftMs;

    public Intent Advance(long ms, float distance, bool released)
    {
        if (!Active)
            return Intent.None;

        Moved |= distance > MoveTolerance;
        if (_intent == Intent.Pending)
            _intent = Recognize(ms - _start, released);

        if (released)
            Owner = default;
        return _intent;
    }

    public void Cancel()
    {
        Owner = default;
        Moved = false;
        _intent = Intent.None;
    }

    private Intent Recognize(long elapsed, bool released)
    {
        long threshold = Owner.Kind == TargetKind.Leaf ? LiftMs : HoldMs;
        if (elapsed >= threshold && _view.Allows(Intent.Held))
            return Intent.Held;
        if (Moved)
            return Intent.Drag;
        return released ? Intent.Click : Intent.Pending;
    }
}
