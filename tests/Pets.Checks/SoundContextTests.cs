using Pets.Rules;

namespace Pets.Checks;

internal static class SoundContextTests
{
    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    public static void MuteSurvives()
    {
        foreach (var mode in Enum.GetValues<WorldMode>())
        foreach (var place in Enum.GetValues<Location>())
        foreach (var phase in Enum.GetValues<DayPhase>())
        {
            var mix = SoundContext.Mix(place,phase,mode);
            foreach (var channel in Enum.GetValues<Channel>())
            {
                var off = AudioLevels.Defaults.With(channel,new(0,false));
                var muted = AudioLevels.Defaults.With(channel,new(78,true));
                Check(mix.Effective(off,channel)==0 && mix.Effective(muted,channel)==0,"mute "+mode);
                Check(mix.Effective(off.With(Channel.Master,new(0,false)),Channel.Leaf)==0,"master");
                if (mode is WorldMode.Pause or WorldMode.Settings or WorldMode.Interrupted)
                    Check(mix.Effective(AudioLevels.Defaults,channel)==0,"world silent");
            }
        }
    }

    public static void Places()
    {
        MixLevels At(Location place,WorldMode mode=WorldMode.Location,DayPhase phase=DayPhase.Morning) =>
            SoundContext.Mix(place,phase,mode);
        Check(Enum.GetValues<Location>().Select(x=>At(x)).Distinct().Count()==7,"seven soundscapes");
        var lawn = At(Location.Meadow);
        var day = At(Location.Meadow,phase:DayPhase.Day);
        var late = At(Location.Meadow,phase:DayPhase.Evening);
        Check(lawn.Birds>day.Birds && day.Birds>late.Birds && day.Insects>lawn.Insects && late.Crickets>day.Crickets,"day");
        foreach (var mode in new[]{WorldMode.Close,WorldMode.Book,WorldMode.Preview,WorldMode.Basket,WorldMode.Easel})
            Check(At(Location.Meadow,mode).Background<lawn.Background,"quiet "+mode);
        Check(At(Location.Pots,WorldMode.Spring)==At(Location.Orchard,WorldMode.Spring),"one spring");
        Check(At(Location.Pots).Waterfall<At(Location.Pots,WorldMode.Spring).Waterfall,"distance");
        Check(At(Location.Bedroom,WorldMode.Night).Breath>0 && At(Location.Meadow,WorldMode.Close).Breath>0,"breath");
    }
}
