using System;

namespace Pets.Rules;

public enum GreetingPhase { Reveal, Bush, Emerge, Wave, Return, Complete }

public sealed class Greeting
{
    private const double Duration = 9;
    // Keep exact beat boundaries stable across accumulated frame deltas.
    private const double Tolerance = 1e-9;

    public double Elapsed { get; private set; }
    public bool IsComplete => Elapsed == Duration;

    public GreetingPhase Advance(double seconds)
    {
        Elapsed += Math.Max(0, seconds);
        if (Elapsed + Tolerance >= Duration)
            Skip();

        return (Elapsed + Tolerance) switch
        {
            < 2 => GreetingPhase.Reveal,
            < 4 => GreetingPhase.Bush,
            < 6 => GreetingPhase.Emerge,
            < 8 => GreetingPhase.Wave,
            < Duration => GreetingPhase.Return,
            _ => GreetingPhase.Complete
        };
    }

    public void Skip() => Elapsed = Duration;
}
