namespace Pets.Rules;

// Scene gain precedes the four user faders. The engine applies each fader once, on its bus.
public readonly record struct MixLevels(Location? Place, WorldMode Mode, float Background,
    float Birds, float Insects, float Crickets, float Leaves, float Waterfall, float Breath)
{
    public float Effective(AudioLevels levels, Channel channel) =>
        Mode is WorldMode.Pause or WorldMode.Settings or WorldMode.Interrupted ? 0 :
        levels.Effective(channel)*(channel==Channel.Ambience ? Background : 1);
}

public static class SoundContext
{
    public static MixLevels Mix(Location place, DayPhase phase, WorldMode mode)
    {
        if (mode is WorldMode.Pause or WorldMode.Interrupted or WorldMode.Settings)
            return new(null,mode,0,0,0,0,0,0,0);
        if (mode==WorldMode.Night)
            return new(Location.Bedroom,mode,.75f,0,0,.7f,.25f,0,1);

        bool forest = mode is WorldMode.Start or WorldMode.Map or WorldMode.Cutaway;
        bool spring = mode==WorldMode.Spring;
        bool inside = !forest && place is Location.Bedroom or Location.Kitchen or Location.Studio;
        float gain = mode switch
        {
            WorldMode.Book or WorldMode.Preview => .3f,
            WorldMode.Close => .38f,
            WorldMode.Easel or WorldMode.Basket => .52f,
            WorldMode.Map or WorldMode.Cutaway or WorldMode.Start => .63f,
            WorldMode.Care or WorldMode.Observation => .78f,
            _ => 1
        };
        var (birds,bugs,crickets,leaves) = phase switch
        {
            DayPhase.Morning => (1f,.32f,0f,.7f),
            DayPhase.Day => (.77f,1f,.08f,1f),
            _ => (.21f,.19f,1f,.47f)
        };
        float outside = inside ? .27f : 1;
        float water = spring ? 1 : !forest && place is Location.Pots or Location.Orchard ? .22f : 0;
        return new(forest || spring ? null : place,mode,gain,birds*outside,bugs*outside,
            crickets*outside,leaves*outside,water,mode==WorldMode.Close ? .76f : 0);
    }
}
