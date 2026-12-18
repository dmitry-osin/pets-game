using Pets.Rules;

namespace Pets.Checks;

internal static class BallStateTests
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    public static void HeldInterrupt()
    {
        var ball = new BallState();
        ball.Catch();
        Check(ball.IsHeld, "Caught.");
        Check(ball.Interrupt() == BallAction.Place && !ball.IsHeld, "Lower the ball once.");
        Check(ball.Interrupt() == BallAction.Cancel, "No repeated placement.");
    }

    public static void FlyingInterrupt()
    {
        var ball = new BallState();
        ball.Catch();
        Check(ball.Release(BallAction.Throw) == BallAction.Throw, "Start a throw.");
        Check(ball.Interrupt() == BallAction.Cancel && !ball.IsHeld, "No change to an existing flight.");
    }

    public static void ReleaseAfterCancel()
    {
        var ball = new BallState();
        ball.Catch();
        ball.Interrupt();
        Check(ball.Release(BallAction.Throw) == BallAction.Cancel, "Ignore a late release.");
        ball.Catch();
        Check(ball.Release(BallAction.Pop) == BallAction.Pop, "Fresh catch.");
        Check(ball.Release(BallAction.Pop) == BallAction.Cancel, "Impulse only once.");
    }
}
