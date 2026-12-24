using System;

namespace Pets.Rules;

public enum WishKind { Water, Food, Sleep, Home, Tap, Can, Ball, Belly, Flowers, Draw, Pond, Harvest, Fireflies, Splash, Garden, Change }

public readonly record struct Reminder(int Count, double At)
{
    internal Reminder Later(double now) =>
        new(Math.Min(3, Count + 1), now + (Count switch { 0 => 120, 1 => 240, _ => 300 }));

    internal bool Valid(double now) => Count switch
    {
        0 => At == 0,
        1 or 2 or 3 => At >= 0 && At <= now + (Count switch { 1 => 120, 2 => 240, _ => 300 }),
        _ => false
    };
}

// Deadlines are on the saved active clock, never wall time.
public readonly record struct PromptState(double Thirst, double Hunger, Reminder Water, Reminder Food,
    Reminder Sleep, double QuietUntil, WishKind? Showing, double Until, double TapAt)
{
    internal bool Valid(double now, bool drank, bool ate) =>
        Thirst >= 0 && Thirst <= (drank ? 300 : 60) && Hunger >= 0 && Hunger <= (ate ? 420 : 120) &&
        Water.Valid(now) && Food.Valid(now) && Sleep.Valid(now) &&
        QuietUntil >= 0 && QuietUntil <= now + 30 && TapAt >= 0 && TapAt <= now + 120 &&
        (Showing is null ? Until == 0 : Showing != WishKind.Change && Enum.IsDefined(Showing.Value) && Until > 0 && Until <= now + 5 &&
            QuietUntil <= now) &&
        (Water.Count == 0 && Showing != WishKind.Water || Thirst == (drank ? 300 : 60)) &&
        (Food.Count == 0 && Showing != WishKind.Food || Hunger == (ate ? 420 : 120));
}

public sealed class PromptQueue(CareDay day, Energy energy, PromptState saved = default)
{
    private PromptState _state = saved;
    public Needs Needs { get; } = new(day, saved.Thirst, saved.Hunger);
    // The permanent invitation receipt is saved on the story. Do not replay a transient bubble.
    public PromptState State => (_state.Showing == WishKind.Change ? _state with { Showing=null, Until=0 } : _state)
        with { Thirst = Needs.Thirst, Hunger = Needs.Hunger };
    public WishKind? Showing => _state.Showing;

    public bool Record(Serving portion, double now)
    {
        if (!Needs.Record(portion)) return false;
        bool sip = portion.Kind == ServingKind.Sip;
        if (Showing == (sip ? WishKind.Water : WishKind.Food)) Dismiss(now);
        _state = sip ? _state with { Water = default, TapAt = 0 } : _state with { Food = default };
        return true;
    }

    public void Dismiss(double now)
    {
        if (Showing is not { } wish) return;
        _state = _state with { Showing = null, Until = 0, QuietUntil = now + 30 };
        _state = wish switch
        {
            WishKind.Water => _state with { Water = _state.Water.Later(now) },
            WishKind.Food => _state with { Food = _state.Food.Later(now) },
            WishKind.Sleep => _state with { Sleep = _state.Sleep.Later(now) },
            WishKind.Tap => _state with { TapAt = now + 120 },
            _ => _state
        };
    }

    public WishKind? Pending(double activeSeconds, bool canServe = true)
    {
        double now = Math.BitIncrement(activeSeconds);
        if (now < _state.QuietUntil) return null;
        if (canServe && Needs.Thirsty && now >= _state.Water.At) return WishKind.Water;
        if (canServe && Needs.Hungry && now >= _state.Food.At) return WishKind.Food;
        if (energy.Band == EnergyBand.Sleepy && now >= _state.Sleep.At) return WishKind.Sleep;
        return null;
    }

    // Do not start a five-second game invitation just as a reminder becomes ready.
    public bool CanInvite(double now) => Showing==null && now>=_state.QuietUntil && !Needs.DueSoon &&
        (!Needs.Thirsty || _state.Water.At>now+5) && (!Needs.Hungry || _state.Food.At>now+5) &&
        (energy.Band!=EnergyBand.Sleepy || _state.Sleep.At>now+5);

    public bool CanSuggestTap(double activeSeconds) =>
        !Needs.Thirsty && Math.BitIncrement(activeSeconds) >= _state.TapAt;

    public WishKind? Next(double activeSeconds, bool busy, WishKind? invitation = null, bool canServe = true)
    {
        double now = Math.BitIncrement(activeSeconds);
        bool sleepy = energy.Band == EnergyBand.Sleepy;
        if (Showing != null)
        {
            if (busy || now >= _state.Until || Showing == WishKind.Sleep && !sleepy)
                Dismiss(activeSeconds);
            return Showing;
        }
        if (busy || now < _state.QuietUntil) return null;
        if (invitation == WishKind.Tap && (!canServe || !CanSuggestTap(activeSeconds))) invitation = null;
        var next = Pending(activeSeconds, canServe) ?? invitation;
        if (next != null) _state = _state with { Showing = next, Until = activeSeconds + 5, QuietUntil = 0 };
        return next;
    }
}
