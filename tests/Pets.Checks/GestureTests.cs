using Pets.Rules;

namespace Pets.Checks;

internal static class GestureTests
{
    private static readonly Target Ground = new(TargetKind.Ground, 1);
    private static readonly Target Bush = new(TargetKind.Decoration, 2);
    private static readonly Target Cup = new(TargetKind.Object, 3);
    private static readonly Target Ball = new(TargetKind.Object, 4);
    private static readonly Target Leaf = new(TargetKind.Leaf, 5);
    private static readonly Target Panel = new(TargetKind.Panel, 6);

    public static void Hold()
    {
        var gesture = new Gesture();
        gesture.Begin(Leaf, 100);
        Equal(Intent.Pending, gesture.Advance(349, 0, false));
        Equal(Intent.Held, gesture.Advance(350, 0, false));
        Equal(Intent.Held, gesture.Advance(360, 0, true));
        Equal(Intent.None, gesture.Advance(361, 0, true));
    }

    public static void MovedFirst()
    {
        var gesture = new Gesture();
        gesture.Begin(Leaf, 0);
        Equal(Intent.Drag, gesture.Advance(90, Gesture.MoveTolerance * 2, false));
        Equal(Intent.Drag, gesture.Advance(990, 0, false));
        Equal(Intent.Drag, gesture.Advance(1000, 0, true));
    }

    public static void Jitter()
    {
        var gesture = new Gesture();
        gesture.Begin(Ball, 0);
        for (int ms = 10; ms < 500; ms += 10)
            Equal(Intent.Pending, gesture.Advance(ms, Gesture.MoveTolerance * 0.9f, false));
        Equal(Intent.Held, gesture.Advance(500, Gesture.MoveTolerance, true));
        Equal(false, gesture.Moved);
    }

    public static void CancelledRelease()
    {
        var gesture = new Gesture();
        gesture.Begin(Leaf, 0);
        Equal(Intent.Held, gesture.Advance(500, 0, false));
        gesture.Cancel();
        Equal(default, gesture.Owner);
        Equal(Intent.None, gesture.Advance(800, 0, true));
        gesture.Begin(Ground, 801);
        Equal(Intent.Click, gesture.Advance(810, 0, true));
    }

    public static void FirstPress()
    {
        var gesture = new Gesture();
        gesture.Begin(Ball, 0);
        gesture.Begin(Leaf, 400);
        Equal(Ball, gesture.Owner);
        Equal(Intent.Held, gesture.Advance(500, 0, false));
        Equal(Intent.Held, gesture.Advance(600, 0.2f, true));
        Equal(true, gesture.Moved);
        Equal(default, gesture.Owner);
        gesture.Begin(Ground, 700);
        Equal(false, gesture.Moved);
        Equal(Intent.Drag, gesture.Advance(710, 0.1f, true));
    }

    public static void FlickAfterRest()
    {
        var speed = new PointerSpeed(0);
        speed.Sample(1000, 0);
        speed.Sample(1016, 0.1f);
        speed.Sample(1016, 0);
        Equal(6.25f, speed.Value);
        speed.Sample(1116, 0);
        Equal(0f, speed.Value);
        speed.Sample(2016, 0);
        speed.Sample(2032, 0.05f);
        Equal(3.125f, speed.Value);
    }

    public static void Overlap()
    {
        Target[] hits = [Ground, Bush, Ball, Leaf, Cup, Panel];
        Equal(Panel, TargetOrder.Pick(hits, Cup, Ball));
        Equal(Ball, TargetOrder.Pick(hits[..5], Cup, Ball));
        Equal(Ball, TargetOrder.Pick([], Cup, Ball));
        Equal(Cup, TargetOrder.Pick(hits[..5], Cup));
        Equal(Leaf, TargetOrder.Pick(hits[..4], Cup));
        Equal(Ball, TargetOrder.Pick(hits[..3], Cup));
        Equal(Bush, TargetOrder.Pick(hits[..2], Cup));
        Equal(Ground, TargetOrder.Pick([Ground], Cup));
        Equal(default, TargetOrder.Pick([], Cup));
        Equal(Cup, TargetOrder.Pick([Cup, Ball], default));
        Equal(Ball, TargetOrder.Pick([Ball, Cup], default));
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"Expected {expected}, got {actual}.");
    }
}
