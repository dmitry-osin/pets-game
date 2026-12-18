using Pets.Rules;

namespace Pets.Checks;

internal static class BallGestureTests
{
    private static Gesture Press()
    {
        var gesture = new Gesture();
        gesture.Begin(new Target(TargetKind.Object, 15), 0);
        return gesture;
    }

    private static void Expect(BallAction expected, Gesture gesture, long ms, float distance, float speed)
    {
        var intent = gesture.Advance(ms, distance, true);
        var actual = BallGesture.Release(intent, gesture.Moved, speed);
        if (actual != expected)
            throw new InvalidOperationException($"Expected {expected}, got {actual}.");
    }

    public static void Click() => Expect(BallAction.RollToLeaf, Press(), 120, 0, 0);

    public static void Hold500()
    {
        var gesture = Press();
        gesture.Advance(300, Gesture.MoveTolerance, false);
        Expect(BallAction.Pop, gesture, 500, 0, 2);
    }

    public static void DragWait900()
    {
        var gesture = Press();
        gesture.Advance(35, 0.2f, false);
        var speed = new PointerSpeed(0);
        speed.Sample(35, 0.2f);
        speed.Sample(935, 0);
        Expect(BallAction.Place, gesture, 935, 0.2f, speed.Value);
    }

    public static void HoldThenMove()
    {
        var gesture = Press();
        gesture.Advance(500, 0, false);
        gesture.Advance(590, 0.15f, false);
        Expect(BallAction.Place, gesture, 1490, 0, 0);
    }

    public static void FastRelease()
    {
        Expect(BallAction.Throw, Press(), 40, 0.12f, 3);
        var gesture = Press();
        gesture.Advance(500, 0, false);
        Expect(BallAction.Throw, gesture, 535, 0.11f, 3);
    }

    public static void LostCapture()
    {
        var gesture = Press();
        gesture.Advance(530, 0, false);
        gesture.Cancel();
        Expect(BallAction.Cancel, gesture, 540, 0.12f, 12);
        if (BallGesture.Release(Intent.None, true, 10) != BallAction.Cancel)
            throw new InvalidOperationException("Stale movement after cancellation.");
    }

    public static void EqualFinish()
    {
        static float Finish(float distance)
        {
            var speed = new PointerSpeed(0);
            speed.Sample(20, distance);
            for (int t = 40; t <= 120; t += 20) speed.Sample(t, 0);
            for (int t = 140; t <= 200; t += 20) speed.Sample(t, 0.04f);
            speed.Sample(204, 0);
            return speed.Value;
        }

        float near = Finish(0.03f), far = Finish(0.75f);
        if (Math.Abs(near - far) > 0.001f || near < 1.5f)
            throw new InvalidOperationException($"Release speeds {near}, {far}.");
        Expect(BallAction.Throw, Press(), 204, 0.19f, near);
        Expect(BallAction.Throw, Press(), 204, 0.91f, far);
    }

    public static void SparseMotion()
    {
        var speed = new PointerSpeed(0);
        speed.Sample(40, 0.12f);
        speed.Sample(65, 0);
        Expect(BallAction.Throw, Press(), 65, 0.12f, speed.Value);
        speed.Sample(115, 0);
        Expect(BallAction.Place, Press(), 115, 0.12f, speed.Value);
    }

    public static void LastDirection()
    {
        var speed = new PointerSpeed(0);
        speed.Sample(30, 0.4f);
        speed.Sample(65, 0);
        speed.Sample(100, 0, -0.07f);
        speed.Sample(125, 0, -0.05f);
        if (speed.Velocity.X != 0 || speed.Velocity.Y > -1.9f)
            throw new InvalidOperationException($"Previous direction leaked: {speed.Velocity}.");
    }

    public static void ReverseAtRelease()
    {
        var speed = new PointerSpeed(0);
        speed.Sample(40, 0.25f);
        speed.Sample(60, -0.10f);
        speed.Sample(65, 0.002f);
        if (speed.Velocity.X > -3.8f)
            throw new InvalidOperationException($"Expected a final left flick, got {speed.Velocity.X}.");
    }

    public static void SmallReleaseNoise()
    {
        var speed = new PointerSpeed(0);
        speed.Sample(80, 0.24f);
        speed.Sample(980, 0);
        speed.Sample(981, 0.003f);
        if (speed.Value > 0.3f)
            throw new InvalidOperationException($"Jitter became a flick: {speed.Value}.");
        Expect(BallAction.Place, Press(), 981, 0.243f, speed.Value);
    }

    public static void FlickWithSlowLastPixel()
    {
        var speed = new PointerSpeed(0);
        speed.Sample(20, 0.06f);
        speed.Sample(40, 0.06f);
        speed.Sample(45, 0.001f);
        if (speed.Value < 1.5f)
            throw new InvalidOperationException($"Last pixel erased flick: {speed.Value}.");
        Expect(BallAction.Throw, Press(), 45, 0.121f, speed.Value);
    }
}
