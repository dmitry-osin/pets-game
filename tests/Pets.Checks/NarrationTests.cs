using Pets.Rules;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class NarrationTests
{
    internal static void Modes()
    {
        foreach(var prefix in new[]{"N","H"})
        for(int i=1;i<=(prefix=="N" ? 23 : 13);i++)
        {
            string key=$"{prefix}{i:D2}";
            bool name=prefix=="N" && i is 6 or 7 or 8;
            bool special=prefix=="N" && i is 1 or 2 or 4 or 9 or 10 or 11 or 12 or 14 or 16 or 20 or 21 or 23;
            Check(NarrationPolicy.Allows(key,NarrationMode.Off,true,default)==name,key+" off");
            Check(NarrationPolicy.Allows(key,NarrationMode.Minimal,false,default)==(special||name),key+" minimal");
            Check(NarrationPolicy.Allows(key,NarrationMode.Moderate,false,default),key+" moderate");
            Check(NarrationPolicy.Allows(key,NarrationMode.Minimal,true,new(3,true)),key+" real difficulty");
            Check(NarrationPolicy.Allows(key,NarrationMode.Moderate,false,new(3,true))==(special||name),key+" mastered");
        }
        foreach(string invalid in new[]{"","N24","H14","N00","M01","H9"})
            Check(!NarrationPolicy.Allows(invalid,NarrationMode.Moderate,true,default),"reject "+invalid);
    }

    internal static void Queue()
    {
        var policy=new NarrationPolicy();
        var story=new StoryId(Guid.NewGuid(),1);
        var context=new SpeechContext(story,5,"H05");
        policy.Offer("H05",context,NarrationMode.Moderate);
        Check(policy.Take(context with { Target="H06" },NarrationMode.Moderate)==null,"changed target");
        policy.Offer("N23",context,NarrationMode.Moderate);
        Check(policy.Take(context with { Scene=6 },NarrationMode.Moderate)==null,"left book");
        policy.Offer("N09",context,NarrationMode.Moderate);
        Check(policy.Take(context,NarrationMode.Off)==null && policy.Take(context,NarrationMode.Moderate)==null,"no stale line");
        policy.Offer("N07",context,NarrationMode.Off);
        policy.Offer("N08",context,NarrationMode.Off);
        policy.Offer("N04",context,NarrationMode.Moderate);
        Check(policy.Take(context,NarrationMode.Off)=="N08" && policy.Take(context,NarrationMode.Off)==null,"latest name wins");
        policy.Offer("N16",context,NarrationMode.Moderate);
        Check(policy.Take(context with { Story=new(story.ProfileId,2) },NarrationMode.Moderate)==null,"different story");
    }

    internal static void Music()
    {
        LifePhase[] scored=[LifePhase.Intro,LifePhase.Hatching,LifePhase.Waking,LifePhase.Cocoon,
            LifePhase.MagicNight,LifePhase.Reveal,LifePhase.Orbit,LifePhase.Gift,LifePhase.EggGift];
        foreach(var phase in Enum.GetValues<LifePhase>())
        {
            int id=Array.IndexOf(scored,phase)+1;
            Check(MusicWindow.At(phase,true)==(id==0 ? "" : $"M{id:D2}"),phase.ToString());
        }
        Check(MusicWindow.At(LifePhase.Waking,false)=="","ordinary morning");
    }

    internal static void Progress()
    {
        foreach(var (key,clip) in new[]{("H02",2.08),("H03",1.92),("H04",2.32),("H08",1.76),("H09",3.12)})
        {
            double glow=key is "H04" or "H09" ? 0 : 1.1;
            for(int count=0;count<=3;count++)
            {
                var skill=new Mastery(count,false);
                var start=glow+NarrationPolicy.IdleDelay(key,skill,false)+NarrationPolicy.CueDelay(key,skill);
                Check(start+clip+.1<5,key+" fits five second reminder");
            }
        }
        var memory=new Guidance();
        for(int i=0;i<3;i++) memory=memory.Learn("H05",InputMethod.Click,true);
        Check(!memory.Get("H05",InputMethod.Click).Mastered(),"guided only");
        memory=memory.Learn("H05",InputMethod.Click,false);
        Check(memory.Get("H05",InputMethod.Click).Mastered() && memory.Get("H05",InputMethod.Drag)==default,"methods independent");
        Check(memory==memory.Learn("H05",InputMethod.Click,true),"bounded");
        memory=memory.Learn("H05",InputMethod.Drag,false);
        Check(memory.Recent("H05")==InputMethod.Drag,"preferred docking gesture");
        Check(memory.Learn("H05",InputMethod.Click,false).Recent("H05")==InputMethod.Click,"return to a mastered method");
    }
}
