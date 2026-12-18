using Pets.Rules;

namespace Pets.Checks;

internal static class ActivityTests
{
    private static void Expect(ActivityContext context, Activity expected)
    {
        var actual = ActivityChoice.Next(context);
        if (actual != expected)
            throw new InvalidOperationException($"Expected {expected}, got {actual}");
    }

    private static readonly ActivityContext All = new(true, Direct: true, Finishing: true,
        Selected: true, Wish: Activity.Belly, Invite: true, Event: true, BallFree: true,
        Suggestion: Activity.Explore);

    public static void TouchBeatsChase()
    {
        var c = All;
        Expect(c, Activity.Direct);
        c = c with { Direct = false };
        Expect(c, Activity.FinishPortion);
        c = c with { Finishing = false };
        Expect(c, Activity.WatchItem);
        c = c with { Selected = false };
        Expect(c, Activity.Belly);
        c = c with { Wish = Activity.Idle };
        Expect(c, Activity.Invite);
        c = c with { Invite = false };
        Expect(c, Activity.Observe);
        Expect(c with { Event = false }, Activity.Explore);
        Expect(All with { Last = Activity.Invite }, Activity.Direct);
    }

    public static void HeldAppleBeatsInvite()
    {
        Expect(new(true, Selected: true, Invite: true, BallFree: true), Activity.WatchItem);
        Expect(new(false, Invite: true, BallFree: true, Event: true), Activity.Idle);
        Expect(new(true, Invite: true), Activity.Survey);
    }

    public static void FinishSipBeforeLift()
    {
        Expect(new(true, Direct: true, Finishing: true), Activity.Direct);
        Expect(new(true, Finishing: true, Selected: true), Activity.FinishPortion);
    }

    public static void IgnoredInvite()
    {
        var c = new ActivityContext(true, Last: Activity.Invite, BallFree: true);
        Expect(c, Activity.Solo);
        Expect(c with { Last = Activity.Solo }, Activity.Explore);
        Expect(c with { Selected = true }, Activity.WatchItem);
        Expect(c with { BallFree = false }, Activity.Survey);
    }

    public static void VisitorWhileDrinking()
    {
        var visitor = new ActivityContext(true, Event: true);
        Expect(visitor with { Direct = true }, Activity.Direct);
        Expect(visitor with { Finishing = true }, Activity.FinishPortion);
        Expect(visitor with { Selected = true }, Activity.WatchItem);
    }

    public static void VisitorWhileFree()
    {
        var visitor = new ActivityContext(true, Event: true, Suggestion: Activity.Explore);
        Expect(visitor, Activity.Observe);
        Expect(visitor with { Wish = Activity.Rest }, Activity.Rest);
        Expect(visitor with { Invite = true, BallFree = true }, Activity.Invite);
    }

    public static void ExpiredVisitor()
    {
        var busy = new ActivityContext(false, Event: true);
        Expect(busy, Activity.Idle);
        Expect(busy with { Available = true, Event = false }, Activity.Survey);
        Expect(new(true, Last: Activity.Observe, Suggestion: Activity.Explore), Activity.Explore);
    }

    public static void NoAutonomousFeeding()
    {
        foreach (Activity suggestion in Enum.GetValues<Activity>())
        {
            var next = ActivityChoice.Next(new(true, Suggestion: suggestion));
            if (next is not (Activity.Survey or Activity.Sniff or Activity.Explore or Activity.Rest or Activity.Belly))
                throw new InvalidOperationException($"Unsafe suggestion {suggestion}");
        }
        Expect(new(true, Wish: Activity.Apple), Activity.Apple);
        Expect(new(true, Wish: Activity.Water), Activity.Water);
        Expect(new(true, Last: Activity.Rest, Suggestion: Activity.Rest), Activity.Survey);
    }
}
