using Pets.Rules;

namespace Pets.Checks;

internal static class BallResponseTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void HeldBeatsChase() =>
        Check(BallResponse.Choose(true, true, false, 4) == BallReaction.Watch, "Never grab from a child.");

    public static void Airborne() =>
        Check(BallResponse.Choose(false, true, true, 3) == BallReaction.LookUp, "Follow flight before striking.");

    public static void RollingAway() =>
        Check(BallResponse.Choose(false, false, false, 1) == BallReaction.Chase, "Follow a rolling ball.");

    public static void Approach()
    {
        Check(BallResponse.Choose(false, false, true, 0.6f) == BallReaction.Nudge, "Gentle nose.");
        Check(BallResponse.Choose(false, false, true, 3) == BallReaction.Return, "Fast return.");
        Check(BallResponse.Choose(false, false, false, 0) == BallReaction.Watch, "No automatic kick at rest.");
    }

    public static void ContactAfterCatch()
    {
        var hit = new BallResponse();
        hit.Arm();
        Check(!hit.Contact(true, true), "Caught during wind-up.");
        Check(!hit.Contact(false, true), "No delayed hit on release.");
        hit.Arm();
        Check(!hit.Contact(false, false), "Out of reach.");
        hit.Arm();
        Check(hit.Contact(false, true), "Contact.");
        Check(!hit.Contact(false, true), "No double hit.");
    }
}
