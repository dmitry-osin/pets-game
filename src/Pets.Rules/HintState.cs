using System.Collections.Generic;

namespace Pets.Rules;

public enum HintStage { None, Invitation, Sparkles, Demo }

// One instance per meeting. Only confirmed player actions teach a gesture.
public sealed class HintState
{
    private const double GlowAt = 1.1;
    private const double ShowAt = 2.3;
    private double EndAt => Wish is Activity.Apple or Activity.Water ? 5.1 : 4.4;
    private readonly Dictionary<Activity, int> _learned = [];
    private bool _dismissed, _showGesture;
    private double _elapsed;

    public Activity Wish { get; private set; }
    public HintStage Stage { get; private set; }
    public float Progress => (float)System.Math.Clamp((_elapsed - ShowAt) / (EndAt - ShowAt), 0, 1);
    public int LearnedCount => _learned.Count;
    public bool Learned(Activity wish) => _learned.ContainsKey(wish);

    public HintStage Advance(Activity activity, double idleSeconds, bool queued = false)
    {
        if (activity is not (Activity.Apple or Activity.Water or Activity.Invite or Activity.Belly or Activity.Rest))
            activity = Activity.Idle;
        if (Wish != activity)
            Begin(activity);
        if (_dismissed || Wish == Activity.Idle)
            return Stage = HintStage.None;

        _elapsed += idleSeconds;
        if (_elapsed >= EndAt) return Stage = queued ? HintStage.Sparkles : HintStage.None;
        return Stage = _elapsed switch
        {
            < GlowAt => HintStage.Invitation,
            < ShowAt => HintStage.Sparkles,
            _ => _showGesture ? HintStage.Demo : HintStage.Sparkles
        };
    }

    private void Begin(Activity activity)
    {
        Wish = activity;
        _elapsed = 0;
        _dismissed = false;
        _showGesture = activity != Activity.Rest;
        if (!_learned.TryGetValue(activity, out int seen)) return;
        _learned[activity] = (seen + 1) % 3;
        _showGesture = seen == 2;
    }

    public void Highlight()
    {
        if (Stage == HintStage.None) return;
        // A late click may highlight the target, but there's no time to restart a full gesture.
        if (_elapsed < ShowAt) _showGesture = Wish != Activity.Rest;
        else _showGesture = false;
        _elapsed = System.Math.Max(_elapsed, GlowAt);
        Stage = HintStage.Sparkles;
    }

    public void Acknowledge(Intent action, bool completed, Activity subject = Activity.Idle)
    {
        _dismissed = true;
        Stage = HintStage.None;
        if (!completed) return;
        if (subject == Activity.Idle) subject = Wish;
        bool matched = subject switch
        {
            Activity.Apple or Activity.Water => action is Intent.Click or Intent.Drag,
            Activity.Invite => action == Intent.Click,
            Activity.Belly => action == Intent.Drag,
            _ => false
        };
        if (matched) _learned.TryAdd(subject, 0);
    }
}
