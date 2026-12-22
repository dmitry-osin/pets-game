namespace Pets.Rules;

public enum Activity
{
    Idle, Direct, FinishPortion, WatchItem, Invite, Observe, Solo, Explore,
    Survey, Sniff, Rest, Belly, Apple, Water
}

public readonly record struct ActivityContext(
    bool Available, bool Direct = false, bool Finishing = false, bool Selected = false,
    Activity Wish = Activity.Idle, bool Invite = false, bool Event = false,
    bool BallFree = false, Activity Last = Activity.Idle, Activity Suggestion = Activity.Survey);

public static class ActivityChoice
{
    // Outings use a picture and a glance. Only local gestures need a demonstration.
    public static Activity ForPrompt(WishKind kind,bool localBall) => kind switch
    {
        WishKind.Food => Activity.Apple,
        WishKind.Water => Activity.Water,
        WishKind.Sleep => Activity.Rest,
        WishKind.Ball when localBall => Activity.Invite,
        WishKind.Belly => Activity.Belly,
        _ => Activity.Idle
    };

    // Each decision uses only live inputs. A declined invitation is never queued.
    public static Activity Next(ActivityContext context)
    {
        if (context.Direct) return Activity.Direct;
        if (context.Finishing) return Activity.FinishPortion;
        if (context.Selected) return Activity.WatchItem;
        if (!context.Available) return Activity.Idle;
        if (context.Wish is Activity.Apple or Activity.Water or Activity.Rest or Activity.Belly)
            return context.Wish;
        if (context.Invite && context.BallFree) return Activity.Invite;
        if (context.Event) return Activity.Observe;
        if (context.Last == Activity.Invite && context.BallFree) return Activity.Solo;
        if (context.Last == Activity.Solo) return Activity.Explore;
        if (context.Suggestion == context.Last)
            return context.Last == Activity.Survey ? Activity.Sniff : Activity.Survey;
        return context.Suggestion switch
        {
            Activity.Sniff or Activity.Explore or Activity.Rest or Activity.Belly => context.Suggestion,
            _ => Activity.Survey
        };
    }
}
