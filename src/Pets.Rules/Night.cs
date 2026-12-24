using System;

namespace Pets.Rules;

public enum NightStage { Awake, Settling, Moon, Dawn, Waking }

// Only the unfinished stage is durable. A live pause retains the fractional clock.
public sealed class Night
{
    public const int Span = 2;
    public const int Duration = Span * 4;
    public NightStage Stage { get; private set; }
    public double Seconds { get; private set; }
    private double _error;

    public void Resume(NightStage stage)
    {
        if (!Enum.IsDefined(stage)) throw new ArgumentOutOfRangeException(nameof(stage));
        Stage = stage;
        Seconds = stage == NightStage.Awake ? 0 : ((int)stage-1)*Span;
        _error = 0;
    }

    public NightStage Advance(double seconds)
    {
        if (Stage == NightStage.Awake || seconds <= 0 || !double.IsFinite(seconds)) return Stage;
        double step = seconds - _error;
        double total = Seconds + step;
        _error = (total - Seconds) - step;
        Seconds = Math.Min(total, Duration);
        return Stage = Seconds >= Duration ? NightStage.Awake : NightStage.Settling + (int)(Seconds / Span);
    }

    // The effect and the next checkpoint must be written in the same revision.
    public static WorldSnapshot Complete(WorldSnapshot world)
    {
        var bed = world.Bed;
        switch (bed.Stage)
        {
            case NightStage.Settling:
                var stock = Pantry.Restore(world.Basket);
                foreach (var fruit in world.Basket.Outside) stock.Return(fruit.Id);
                return world with { Basket = stock.Capture(), Bed = bed with { Stage = NightStage.Moon } };
            case NightStage.Moon:
                return world with { Bed = bed with { Stage = NightStage.Dawn } };
            case NightStage.Dawn:
                return world with
                {
                    Bed = bed with { Stage = NightStage.Waking, LampOn = false },
                    Life = world.Life is { } life ? life with { Phase = LifePhase.Waking } : null,
                    Pet = world.Life == null ? world.Pet : SessionStart.AtAge(checked(world.Pet.Day + 1)),
                    DaysLived = checked(world.DaysLived + 1), ActiveSeconds = 0, Fatigue = 0,
                    Orchard = OrchardState.Initial, Invitations = default, Prompts = default, Ate = false, Drank = false
                };
            case NightStage.Waking:
                return world with
                {
                    Bed = default,
                    Life = world.Life is { } waking ? waking with { Phase = LifePhase.Living } : null
                };
            default:
                return world;
        }
    }
}
