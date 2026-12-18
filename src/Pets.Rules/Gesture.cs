namespace Pets.Rules;

public enum Intent { None, Pending, Click, Held, Drag }

public struct PointerSpeed(long startMs)
{
    private const long TimeoutMs = 100;
    private long _segmentStart = startMs;

    public float Value { get; private set; }

    public void Sample(long ms, float step)
    {
        long elapsed = ms - _segmentStart;
        // Keep the release speed briefly, then start the next flick at the last idle sample.
        if (step == 0 && Value > 0 && elapsed < TimeoutMs)
            return;

        Value = step * 1000 / System.Math.Max(1, elapsed);
        _segmentStart = ms;
    }
}

public sealed class Gesture
{
    // Distance is measured from the press, in fractions of the shorter viewport side.
    public const float MoveTolerance = 0.01f;
    private const long HoldMs = 500;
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
        if (elapsed >= HoldMs && _view.Allows(Intent.Held))
            return Intent.Held;
        if (Moved)
            return Intent.Drag;
        return released ? Intent.Click : Intent.Pending;
    }
}
