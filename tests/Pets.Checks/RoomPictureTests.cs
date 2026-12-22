using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class RoomPictureTests
{
    private static void Check(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    public static void OneOriginalThreeFrames()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var rooms = new RoomPictures();
        var state = WorldSnapshot.New(Guid.NewGuid()) with
        {
            Mode=MeadowMode.Explore, Catalog=new([a]), Album=new(true,true,a,false,true)
        };
        foreach (var room in new[] { Location.Bedroom,Location.Kitchen,Location.Studio })
        {
            rooms.Preview(room,a);
            Check(rooms.State.In(room)==null && rooms.Confirm(),"explicit confirmation");
        }
        state = state with { Pictures=rooms.State };
        Check(state.IsValid() && rooms.State.Count(a)==3 && state.Catalog.Originals.Length==1,
            "three references to one image");
        Check(!rooms.Confirm(),"no repeated confirmation");
        var old = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        old["Version"]=19;
        old.Remove("Pictures");
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(old)).State==state with {Pictures=default},
            "retain original and album when upgrading");
        rooms.Preview(Location.Kitchen,b);
        Check(!(state with {Pictures=rooms.State}).IsValid(),"no unknown original");
        var preview = state with {Catalog=new([a,b]),Album=new(true,true,b),Pictures=rooms.State};
        var restored = WorldCodec.Decode(WorldCodec.Encode(preview)).State!;
        Check(restored==preview && restored.Pictures.Kitchen==a && restored.Pictures.Candidate==b,
            "restored room unchanged during preview");
        var clock = new WorldClock(50);
        Check(clock.Advance(300,WorldMode.Preview)==0 && clock.ActiveSeconds==50,"preview pauses day");
        var resumed = new RoomPictures(restored.Pictures);
        resumed.Cancel();
        Check(resumed.State==state.Pictures && !resumed.Confirm(),"cancel preserves all three rooms");
        resumed.Remove(Location.Kitchen);
        Check(resumed.State.Count(a)==2 && resumed.State.Kitchen==null,"remove one reference");
        resumed.Preview(Location.Studio,b);
        Check(resumed.Confirm() && resumed.State.Bedroom==a && resumed.State.Studio==b,"replace one");
        Check(!(restored with {Pictures=restored.Pictures with {Room=Location.Orchard}}).IsValid(),"only rooms");
    }
}
