using Pets.Rules;

namespace Pets.Checks;

internal static class TouchTests
{
    public static void StrokePause()
    {
        var touch = new TouchState();
        var gesture = new Gesture();
        gesture.Begin(new(TargetKind.Leaf, 1), 0);
        var first = touch.Apply(Zone.Back, gesture.Advance(100, 0.04f, false), 0);
        var later = touch.Apply(Zone.Back, gesture.Advance(1000, 0.04f, false), 900);
        Expect(first.Kind == Response.Stretch && later.Kind == first.Kind, "Still stroking");
        Expect(first.Strength < later.Strength && later.Strength <= 1, "Gentle build-up");
        Expect(first.Variant == later.Variant && !later.Roll, "Stable variation");
    }

    public static void RollKeepsTouch()
    {
        var touch = new TouchState();
        var side = touch.Apply(Zone.Side, Intent.Drag, 550);
        Expect(side.Kind == Response.Tickle && side.Roll, "Roll from a tickle");
        var belly = touch.Apply(Zone.Belly, Intent.Drag, 1200);
        Expect(belly.Kind == Response.Tickle && belly.Roll, "Same hold on the belly");
        Expect(belly.Variant == side.Variant, "No restart");
    }

    public static void NoseTap()
    {
        var touch = new TouchState();
        Expect(touch.Apply(Zone.Nose, Intent.Click, 0).Kind == Response.Wrinkle, "Nose tap");
        touch.End();
        Expect(touch.Apply(Zone.Antenna, Intent.Click, 0).Kind == Response.Flick, "Antenna tap");
        touch.End();
        Expect(touch.Apply(Zone.Back, Intent.Click, 0) == default, "No tickle on click");
    }

    public static void FreshStroke()
    {
        var touch = new TouchState();
        foreach (var zone in new[] { Zone.Back, Zone.Head })
        {
            var start = touch.Apply(zone, Intent.Drag, 0);
            Expect(start.Kind == (zone == Zone.Head ? Response.Nuzzle : Response.Stretch), "Area");
            var longStroke = touch.Apply(zone, Intent.Drag, 3500);
            Expect(longStroke.Roll && longStroke.Strength == 1, "Long stroke");
            Expect(touch.Apply(Zone.Belly, Intent.Drag, 4000).Kind == Response.Tickle, "Continue");
            touch.End();
            var again = touch.Apply(zone, Intent.Drag, 0);
            Expect(!again.Roll && again.Strength == start.Strength, "Fresh gesture");
            Expect(again.Variant != start.Variant, "Next variation");
            touch.End();
        }
    }

    public static void HoldIsReserved()
    {
        var touch = new TouchState();
        foreach (var intent in new[] { Intent.None, Intent.Pending, Intent.Held })
            Expect(touch.Apply(Zone.Head, intent, 5000) == default, "Unconfirmed or reserved gesture");
    }

    private static void Expect(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
