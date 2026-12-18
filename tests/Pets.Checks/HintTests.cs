using Pets.Rules;

namespace Pets.Checks;

internal static class HintTests
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    public static void OneWishOnly()
    {
        var h = new HintState();
        h.Advance(Activity.Apple, 2.5);
        Check(h.Advance(Activity.Water, 0) == HintStage.Invitation && h.Wish == Activity.Water, "fresh target");
        h.Highlight();
        Check(h.Stage == HintStage.Sparkles, "cloud highlights immediately");
        h.Advance(Activity.Water, 1.8);
        h.Highlight();
        Check(h.Advance(Activity.Water, 1.3) == HintStage.Sparkles, "no truncated replay after a late click");
        Check(h.Advance(Activity.Idle, 0) == HintStage.None && h.Wish == Activity.Idle, "no stale hint");
    }

    public static void Idle()
    {
        foreach (var wish in new[] { Activity.Belly, Activity.Apple, Activity.Water, Activity.Invite })
        {
            var h = new HintState();
            Check(h.Advance(wish, 0.1) == HintStage.Invitation, "offer");
            Check(h.Advance(wish, 1.2) == HintStage.Sparkles, "highlight");
            Check(h.Advance(wish, 0) == HintStage.Sparkles, "no time passed");
            Check(h.Advance(wish, 1.2) == HintStage.Demo, "show");
            Check(h.Advance(wish, 3) == HintStage.None, "end");
            Check(h.Advance(wish, 0.1) == HintStage.None, "no repeat on same offer");
        }
    }

    public static void InputStopsDemo()
    {
        var h = new HintState();
        Check(h.Advance(Activity.Water, 2.6) == HintStage.Demo, "demo is running");
        h.Acknowledge(Intent.Pending, false);
        Check(h.Stage == HintStage.None && !h.Learned(Activity.Water), "press cancels only");
        Check(h.Advance(Activity.Water, 0.1) == HintStage.None, "cancel survives next update");
    }

    public static void DemoConsumesNothing()
    {
        var h = new HintState();
        for (int i = 0; i < 4; ++i)
        {
            h.Advance(Activity.Idle, 0);
            Check(h.Advance(Activity.Apple, 2.6) == HintStage.Demo, "unanswered offer");
            Check(!h.Learned(Activity.Apple), "watching is not feeding");
        }
    }

    public static void Rest()
    {
        var h = new HintState();
        h.Advance(Activity.Rest, 0);
        h.Highlight();
        Check(h.Advance(Activity.Rest, 2.8) == HintStage.Sparkles, "rest has no gesture");
        h.Acknowledge(Intent.Click, true);
        Check(!h.Learned(Activity.Rest), "cannot learn rest");
    }

    public static void CloseOrBusy()
    {
        foreach (var activity in new[] { Activity.Idle, Activity.WatchItem, Activity.Direct, Activity.Solo,
            Activity.FinishPortion, Activity.Survey, Activity.Sniff, Activity.Explore, Activity.Observe })
        {
            var h = new HintState();
            Check(h.Advance(Activity.Invite, 1.3) == HintStage.Sparkles, "active before interruption");
            Check(h.Advance(activity, 3) == HintStage.None, activity.ToString());
        }
    }

    public static void LearnOnlyCompleted()
    {
        var h = new HintState();
        h.Acknowledge(Intent.Click, true, Activity.Belly);
        Check(!h.Learned(Activity.Belly), "tapping is not stroking");
        h.Acknowledge(Intent.Drag, true, Activity.Apple);
        Check(h.Learned(Activity.Apple) && !h.Learned(Activity.Water), "one real bite");
        int demos = 0;
        for (int i = 0; i < 3; ++i)
        {
            h.Advance(Activity.Idle, 0);
            if (h.Advance(Activity.Apple, 2.6) == HintStage.Demo) ++demos;
        }
        Check(demos == 1, "less frequent help");
        Check(new HintState().Advance(Activity.Apple, 2.6) == HintStage.Demo, "fresh session");
    }
}
