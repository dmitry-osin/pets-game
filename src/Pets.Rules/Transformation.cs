using System;

namespace Pets.Rules;

public enum BranchChoice { None, Blossom, Dew, Star }
public enum ChangeTrigger { Elapsed, Shell, Butterfly }

// The story already carries the pet's identity, age and pattern. These are its first event IDs.
public sealed record ChangeState(BranchChoice Branch, bool NameOffered,
    Guid Decision, Guid Emergence, Guid FirstFlight)
{
    internal static readonly ChangeState Empty = new(BranchChoice.None,false,Guid.Empty,Guid.Empty,Guid.Empty);

    internal bool Valid(WorldSnapshot state, LifeState life)
    {
        if (!life.Readiness.Ready || !Enum.IsDefined(Branch)) return false;
        var phase = life.Phase;
        if (phase is LifePhase.Living or LifePhase.Naming or LifePhase.Waking)
            return Decision==Guid.Empty && Emergence==Guid.Empty && FirstFlight==Guid.Empty;
        if (phase is < LifePhase.Cocoon or > LifePhase.StoryEnd || !Transformation.InGrove(state) ||
            Branch==BranchChoice.None || Decision==Guid.Empty || life.Name==PetName.None && !NameOffered)
            return false;
        return (Emergence!=Guid.Empty)==(phase>=LifePhase.WaitFlight) &&
            (FirstFlight!=Guid.Empty)==(phase>=LifePhase.FreeFlight) && Decision!=Emergence &&
            (FirstFlight==Guid.Empty || FirstFlight!=Decision && FirstFlight!=Emergence);
    }

    internal static bool Follows(ChangeState? before, ChangeState? after)
    {
        if (before==null) return true;
        if (after==null || before.NameOffered && !after.NameOffered) return false;
        if (before.Decision==Guid.Empty) return true;
        return before.Decision==after.Decision && before.Branch==after.Branch &&
            (before.Emergence==Guid.Empty || before.Emergence==after.Emergence) &&
            (before.FirstFlight==Guid.Empty || before.FirstFlight==after.FirstFlight);
    }
}

public static class Transformation
{
    internal static bool InGrove(WorldSnapshot state) =>
        state.Route is { InTransit:false, Origin.Place:Location.Grove } &&
        state.Mode==MeadowMode.Explore && !state.Bed.InBed && !state.Album.Open &&
        state.Draft?.AtEasel!=true && state.Choice==MeadowChoice.None && !state.Can.Selected;

    public static WorldSnapshot Preview(WorldSnapshot state, StoryId story, BranchChoice branch)
    {
        if (state.Life is not { Phase:LifePhase.Living, Readiness.Ready:true } life ||
            story!=life.Story || !Enum.IsDefined(branch) || !InGrove(state)) return state;
        var selection = life.Change ?? ChangeState.Empty;
        bool ask = branch!=BranchChoice.None && PetNames.OfferBeforeCocoon(life.Name,selection.NameOffered);
        var next = state with { Life=life with { Change=selection with
            { Branch=branch, NameOffered=ask || selection.NameOffered } } };
        return ask ? Birth.OpenNames(next) : next;
    }

    public static WorldSnapshot Confirm(WorldSnapshot state, StoryId story, BranchChoice branch, Guid? retainedDraft)
    {
        if (state.Life is not { Phase:LifePhase.Living, Readiness.Ready:true, Change:{ } change } life ||
            story!=life.Story || !InGrove(state) || branch==BranchChoice.None || change.Branch!=branch ||
            state.Draft?.Id!=retainedDraft || life.Name==PetName.None && !change.NameOffered) return state;
        return state with { Life=life with { Phase=LifePhase.Cocoon, Visitors=life.Visitors?.CloseView(), Change=change with { Decision=Guid.NewGuid() } } };
    }

    public static double Duration(LifePhase phase) => phase switch
    {
        LifePhase.Cocoon or LifePhase.MagicNight or LifePhase.Reveal => 10,
        LifePhase.Orbit => 7,
        _ => double.PositiveInfinity
    };

    public static WorldSnapshot Advance(WorldSnapshot state, StoryId story, LifePhase expected,
        ChangeTrigger trigger, double elapsed)
    {
        if (state.Life is not { Change:{ } change } life || life.Story!=story || life.Phase!=expected ||
            !double.IsFinite(elapsed) || elapsed<0) return state;
        bool due = trigger==ChangeTrigger.Elapsed && elapsed>=Duration(expected);
        var next = expected switch
        {
            LifePhase.Cocoon when due => LifePhase.MagicNight,
            LifePhase.MagicNight when due => LifePhase.WaitShell,
            LifePhase.WaitShell when trigger==ChangeTrigger.Shell => LifePhase.Reveal,
            LifePhase.Reveal when due => LifePhase.WaitFlight,
            LifePhase.WaitFlight when trigger==ChangeTrigger.Butterfly => LifePhase.Orbit,
            LifePhase.Orbit when due => LifePhase.FreeFlight,
            _ => expected
        };
        if (next==expected) return state;
        if (next==LifePhase.WaitFlight) change=change with { Emergence=Guid.NewGuid() };
        if (next==LifePhase.FreeFlight) change=change with { FirstFlight=Guid.NewGuid() };
        return state with { Life=life with { Phase=next, Change=change } };
    }
}
