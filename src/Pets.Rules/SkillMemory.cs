using System;
using System.Collections.Generic;

namespace Pets.Rules;

public enum HelpAction { Feed, Drink, Roll, Stroke }
public enum InputMethod { Click, Drag }

public readonly record struct Mastery(int Count, bool Solo)
{
    public bool Mastered() => Count==3 && Solo;
    internal bool Valid => Count is >=0 and <=3 && (Count>0 || !Solo);
    internal Mastery Success(bool shown) => new(Math.Min(3,Count+1),Solo || !shown);
}

// Only bounded aggregates travel with the profile. Attempts belong to this visit.
public readonly record struct SkillProgress(Mastery FeedClick, Mastery FeedDrag, Mastery DrinkClick,
    Mastery DrinkDrag, Mastery Roll, Mastery Stroke)
{
    internal bool Valid => FeedClick.Valid && FeedDrag.Valid && DrinkClick.Valid &&
        DrinkDrag.Valid && Roll.Valid && Stroke.Valid;

    public Mastery Get(HelpAction action,InputMethod method) => (action,method) switch
    {
        (HelpAction.Feed,InputMethod.Click) => FeedClick,
        (HelpAction.Feed,InputMethod.Drag) => FeedDrag,
        (HelpAction.Drink,InputMethod.Click) => DrinkClick,
        (HelpAction.Drink,InputMethod.Drag) => DrinkDrag,
        (HelpAction.Roll,InputMethod.Click) => Roll,
        (HelpAction.Stroke,InputMethod.Drag) => Stroke,
        _ => default
    };

    internal SkillProgress With(HelpAction action,InputMethod method,Mastery value) => (action,method) switch
    {
        (HelpAction.Feed,InputMethod.Click) => this with {FeedClick=value},
        (HelpAction.Feed,InputMethod.Drag) => this with {FeedDrag=value},
        (HelpAction.Drink,InputMethod.Click) => this with {DrinkClick=value},
        (HelpAction.Drink,InputMethod.Drag) => this with {DrinkDrag=value},
        (HelpAction.Roll,InputMethod.Click) => this with {Roll=value},
        (HelpAction.Stroke,InputMethod.Drag) => this with {Stroke=value},
        _ => this
    };
}

public sealed class SkillMemory
{
    private readonly Dictionary<(HelpAction,InputMethod),Guid> _last = [];
    private int _misses;
    private double _when;
    public HelpAction Target { get; private set; }
    public InputMethod Method { get; private set; }
    public SkillProgress State { get; private set; }

    public void Restore(SkillProgress state)
    {
        State = state;
        _last.Clear();
        Cancel();
    }

    public Mastery Complete(HelpAction action,InputMethod method,Guid interaction,bool shown)
    {
        var key = (action,method);
        if (interaction==Guid.Empty || _last.GetValueOrDefault(key)==interaction) return State.Get(action,method);
        _last[key] = interaction;
        State = State.With(action,method,State.Get(action,method).Success(shown));
        Cancel();
        return State.Get(action,method);
    }

    public void Cancel() => _misses = 0;

    // The input layer reports only a released attempt close to the intended target.
    public void Miss(HelpAction action,InputMethod method,double now)
    {
        if (Target!=action || Method!=method || now<_when || now-_when>12) Cancel();
        Target = action;
        Method = method;
        _when = now;
        _misses = Math.Min(3,_misses+1);
    }

    public HintStage Help(double now) => _misses<3 ? HintStage.None : (now-_when) switch
    {
        < 0 or >= 5.2 => HintStage.None,
        < 1.1 => HintStage.Highlight,
        < 2.4 => HintStage.Sparkles,
        _ => HintStage.Demo
    };
}
