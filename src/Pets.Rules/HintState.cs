using System;
using System.Collections.Generic;

namespace Pets.Rules;

public enum HintStage { None, Invitation, Highlight, Sparkles, Demo }

// Presentation is transient. Only confirmed player actions teach a gesture.
public sealed class HintState
{
    private const double GlowAt = 1.1;
    private const double ShowAt = 2.3;
    private double EndAt => Wish is Activity.Apple or Activity.Water ? 5.1 : 4.4;
    private readonly Dictionary<(HelpAction,InputMethod),int> _offers = [];
    public SkillMemory Memory { get; } = new();
    public InputMethod Method { get; private set; }
    private bool _dismissed, _showGesture;
    private double _elapsed;

    public Activity Wish { get; private set; }
    public HintStage Stage { get; private set; }
    public float Progress => (float)System.Math.Clamp((_elapsed - ShowAt) / (EndAt - ShowAt), 0, 1);
    public int LearnedCount => (Learned(Activity.Apple)?1:0)+(Learned(Activity.Water)?1:0)+
        (Learned(Activity.Invite)?1:0)+(Learned(Activity.Belly)?1:0);
    public bool Learned(Activity wish) => ActionFor(wish) is { } action &&
        Memory.State.Get(action,Preferred(action)).Count>0;

    public static HelpAction? ActionFor(Activity activity) => activity switch
    {
        Activity.Apple => HelpAction.Feed,
        Activity.Water => HelpAction.Drink,
        Activity.Invite => HelpAction.Roll,
        Activity.Belly => HelpAction.Stroke,
        _ => null
    };

    private InputMethod Preferred(HelpAction action)
    {
        if (action==HelpAction.Roll) return InputMethod.Click;
        if (action==HelpAction.Stroke) return InputMethod.Drag;
        var click = Memory.State.Get(action,InputMethod.Click);
        var drag = Memory.State.Get(action,InputMethod.Drag);
        return click.Mastered() || !drag.Mastered() && click.Count>drag.Count ? InputMethod.Click : InputMethod.Drag;
    }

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
        _showGesture = false;
        if (ActionFor(activity) is not { } action) return;
        Method = Preferred(action);
        var skill = Memory.State.Get(action,Method);
        if (skill.Mastered()) return;
        var key = (action,Method);
        int seen = _offers.GetValueOrDefault(key);
        _showGesture = skill.Count==0 || seen==2;
        if (skill.Count>0) _offers[key] = (seen+1)%3;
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

    public void Acknowledge(Intent action, bool completed, Activity subject = Activity.Idle, Guid? interaction = null, bool shown = false)
    {
        _dismissed = true;
        Stage = HintStage.None;
        if (!completed) return;
        if (subject == Activity.Idle) subject = Wish;
        if (ActionFor(subject) is not { } skill || action is not (Intent.Click or Intent.Drag)) return;
        var method = action==Intent.Click ? InputMethod.Click : InputMethod.Drag;
        Memory.Complete(skill,method,interaction ?? Guid.NewGuid(),shown);
    }
}
