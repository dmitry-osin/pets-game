using Pets.Rules;

namespace Pets.Checks;

internal static class SessionStartTests
{
    public static void NewLeaf()
    {
        var start = SessionStart.New();
        var actual = (start.Day, start.Stage, start.Mood);
        if (actual != (7, 3, Mood.Curious))
            throw new InvalidOperationException($"Expected (7, 3, Curious), got {actual}.");
    }
}
