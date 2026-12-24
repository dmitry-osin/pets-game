using Pets.Rules;

namespace Pets.Checks;

internal static class PageGestureTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void FirstOwner()
    {
        var page = new PageGesture();
        foreach (var owner in new[] { TargetKind.Leaf, TargetKind.Object, TargetKind.Panel, TargetKind.Decoration })
        {
            page.Begin(owner, true);
            Check(!page.Active && page.Update(-0.4f, -2, true) == default, $"Stole {owner} gesture.");
        }
        page.Begin(TargetKind.Ground, false);
        Check(!page.Active, "Selected item or close-up lost ownership.");
        page.Begin(TargetKind.Ground, true);
        page.CheckAxis(0.01f, 0.05f);
        Check(page.Update(0.4f, 1, true) == default, "Vertical drag became a page.");
        page.Begin(TargetKind.Ground, true);
        page.CheckAxis(0.37f, -0.265f);
        Check(page.Update(0.37f, 2, true) == default, "Diagonal drag toward the clock became a page.");
    }

    public static void ShortReverse()
    {
        var page = new PageGesture();
        page.Begin(TargetKind.Ground, true);
        page.CheckAxis(-0.08f, 0.01f);
        var pull = page.Update(-0.08f, -2, false);
        Check(pull.Preview > 0 && pull.Direction == 0, "Pull should preview only.");
        Check(page.Update(-0.01f, 2, true) == default && !page.Active, "Reverse confirmed.");
        page.Begin(TargetKind.Background, true);
        page.CheckAxis(0.3f, 0);
        page.Cancel();
        Check(page.Update(0.3f, 3, true) == default, "Late release after cancellation.");
    }

    public static void Thresholds()
    {
        // Fractions of viewport width. At 1280 px, 154 px slowly or 77 px at 1024 px/s.
        foreach (var (dx, speed, expected) in new[] { (0.005f, 3f, 0), (0.119f, 0f, 0),
            (0.12f, 0f, -1), (-0.12f, 0f, 1), (-0.059f, -2f, 0), (-0.06f, -0.8f, 1),
            (0.08f, -1f, 0), (0.08f, 0.79f, 0) })
        {
            var page = new PageGesture();
            page.Begin(TargetKind.Background, true);
            page.CheckAxis(dx, 0);
            Check(page.Update(dx, speed, true).Direction == expected, $"Unexpected step for {dx}, {speed}.");
        }
    }

    public static void RapidTurn()
    {
        var route = new WorldRoute();
        var page = new PageGesture();
        foreach (float dx in new[] { -0.21f, -0.22f, 0.24f })
        {
            page.Begin(TargetKind.Ground, true);
            page.CheckAxis(dx, 0);
            int direction = page.Update(dx, 0, true).Direction;
            Check(direction != 0, "No step.");
            var next = WorldRoute.Step(route.State.Target.Place, direction, grove: false);
            Check(route.Confirm(new(next), TravelSource.Manual), "Redirect refused.");
        }
        Check(route.Arrive(out bool first) && first && route.State.Origin.Place == Location.Bedroom &&
            !route.State.Visited(new(Location.Kitchen)) && !route.Arrive(out _), "Intermediate stop.");
    }

    public static void WheelWhileHeld()
    {
        var wheel = new PageWheel();
        Check(wheel.Step(1, 0, true) == 0, "Wheel during capture.");
        Check(wheel.Step(1, 1, false) == 1, "First free tick blocked.");
        Check(wheel.Step(1, 50, false) == 0, "Accidental burst.");
        Check(wheel.Step(-1, 70, false) == -1, "Reversal blocked.");
        Check(wheel.Step(-1, 300, false) == -1, "Next tick blocked.");
    }
}
