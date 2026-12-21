using Pets.Rules;

namespace Pets.Checks;

internal static class SessionEpochTests
{
    public static void StaleSession()
    {
        var epoch = new SessionEpoch();
        if (epoch.Accepts(0))
            throw new InvalidOperationException("No meadow is attached yet.");

        long first = epoch.Attach();
        long second = epoch.Attach();
        if (epoch.Accepts(first) || !epoch.Accepts(second))
            throw new InvalidOperationException("Only the latest meadow may respond.");
    }

    public static void LateExit()
    {
        var epoch = new SessionEpoch();
        long first = epoch.Attach();
        if (!epoch.Detach(first) || epoch.Accepts(first))
            throw new InvalidOperationException("The detached meadow is still active.");

        long second = epoch.Attach();
        if (epoch.Detach(first) || !epoch.Accepts(second))
            throw new InvalidOperationException("A late exit disconnected the new meadow.");
    }
}
