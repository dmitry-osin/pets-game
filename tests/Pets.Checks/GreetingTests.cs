using Pets.Rules;

namespace Pets.Checks;

internal static class GreetingTests
{
    private static readonly GreetingPhase[] Phases =
        [GreetingPhase.Reveal, GreetingPhase.Bush, GreetingPhase.Emerge, GreetingPhase.Wave, GreetingPhase.Return];

    internal static void Beats()
    {
        var greeting = new Greeting();
        for (int frame = 0; frame < 540; frame++)
        {
            if (greeting.IsComplete || greeting.Advance(0) != Phases[frame / 120])
                throw new InvalidOperationException($"Unexpected phase at frame {frame}");
            greeting.Advance(1.0 / 60);
        }
        CheckComplete(greeting);
        var slow = new Greeting();
        if (slow.Advance(6.5) != GreetingPhase.Wave)
            throw new InvalidOperationException("Long frame lost time");
        slow.Advance(5);
        CheckComplete(slow);
    }

    internal static void SkipAtEachBeat()
    {
        foreach (double time in new[] { 0, 2, 4, 6, 8, 8.999, 9 })
        {
            var greeting = new Greeting();
            greeting.Advance(time);
            greeting.Skip();
            CheckComplete(greeting);
            greeting.Skip();
            CheckComplete(greeting);
        }
    }

    private static void CheckComplete(Greeting greeting)
    {
        if (!greeting.IsComplete || greeting.Elapsed != 9 || greeting.Advance(1) != GreetingPhase.Complete)
            throw new InvalidOperationException("Greeting did not settle at the playable boundary");
    }
}
