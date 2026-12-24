using System;
using System.Linq;

namespace Pets.Rules;

public readonly record struct SpeechContext(StoryId Story, long Scene, string Target);
public readonly record struct Lesson(string Key, InputMethod Method, Mastery Skill);

// The attempt counter belongs to a visit. Only confirmed successes survive a restart.
public sealed record Guidance
{
    public Lesson[] Lessons { get; init; }=[];
    public int SleepDay { get; init; }
    public bool Equals(Guidance? other) => ReferenceEquals(this,other) ||
        other!=null && SleepDay==other.SleepDay && Lessons.AsSpan().SequenceEqual(other.Lessons);
    public override int GetHashCode()=>HashCode.Combine(SleepDay,Lessons.Length);
    internal bool Valid() => SleepDay>=0 && Lessons is {Length:<=42} &&
        Lessons.All(l=>NarrationPolicy.Help(l.Key) && Enum.IsDefined(l.Method) && l.Skill.Valid) &&
        Lessons.Select(l=>(l.Key,l.Method)).Distinct().Count()==Lessons.Length;
    public Mastery Get(string key,InputMethod method)
    {
        foreach(var lesson in Lessons)
            if(lesson.Key==key && lesson.Method==method) return lesson.Skill;
        return default;
    }

    public InputMethod Recent(string key,InputMethod fallback=InputMethod.Click)
    {
        for(int i=Lessons.Length-1;i>=0;i--)
            if(Lessons[i].Key==key) return Lessons[i].Method;
        return fallback;
    }

    public Guidance Learn(string key,InputMethod method,bool shown)
    {
        var old=Get(key,method);
        if(!NarrationPolicy.Help(key) || old.Mastered() && Recent(key)==method) return this;
        return this with { Lessons=[..Lessons.Where(l=>l.Key!=key || l.Method!=method),new(key,method,old.Success(shown))] };
    }
}

public sealed class NarrationPolicy
{
    private sealed record Request(string Key,SpeechContext Context,bool Difficulty,Mastery Progress);
    private Request? _pending;
    public static bool Name(string key)=>key is "N06" or "N07" or "N08";
    public static bool TimedHint(string key)=>key is "H02" or "H03" or "H04" or "H08" or "H09";

    // Five-second bubbles need room for the complete recording, even after practice.
    public static float IdleDelay(string key,Mastery skill,bool difficulty)=>
        difficulty ? .65f : TimedHint(key) ? 1f : 1.15f+skill.Count*1.6f;
    public static float CueDelay(string key,Mastery skill)=>
        Name(key) ? .08f : TimedHint(key) ? .25f : Help(key) ? .35f+.55f*skill.Count : .04f;
    public static bool Help(string key)=>key is "N03" or "N05" or "N13" or "N15" or "N17" or "N18" or "N19" or "N22"
        or "H01" or "H02" or "H03" or "H04" or "H05" or "H06" or "H07" or "H08" or "H09" or "H10" or "H11" or "H12" or "H13";

    public static bool Allows(string key,NarrationMode mode,bool difficulty,Mastery skill)
    {
        if(Name(key)) return true;
        if(mode==NarrationMode.Off) return false;
        if(Help(key)) return difficulty || mode==NarrationMode.Moderate && !skill.Mastered();
        return key is "N01" or "N02" or "N04" or "N09" or "N10" or "N11" or "N12" or "N14" or "N16" or "N20" or "N21" or "N23";
    }

    public void Cancel()=>_pending=null;
    public bool Offer(string key,SpeechContext context,NarrationMode mode,bool difficulty=false,Mastery skill=default)
    {
        if(!Allows(key,mode,difficulty,skill)) return false;
        if(_pending is {} prior && !Name(key) && (Name(prior.Key) || Help(key) && !Help(prior.Key))) return false;
        _pending=new(key,context,difficulty,skill);
        return true;
    }

    public string? Take(SpeechContext context,NarrationMode mode)
    {
        var pending=_pending;
        Cancel();
        if(pending==null || pending.Context!=context || !Allows(pending.Key,mode,pending.Difficulty,pending.Progress)) return null;
        return pending.Key;
    }
}

public static class MusicWindow
{
    public static string At(LifePhase phase,bool magic)=>phase switch
    {
        LifePhase.Intro=>"M01", LifePhase.Hatching=>"M02", LifePhase.Waking when magic=>"M03",
        LifePhase.Cocoon=>"M04", LifePhase.MagicNight=>"M05", LifePhase.Reveal=>"M06",
        LifePhase.Orbit=>"M07", LifePhase.Gift=>"M08", LifePhase.EggGift=>"M09", _=>""
    };
}
