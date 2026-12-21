using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Pets.Rules.Location;

namespace Pets.Checks;

internal static class HouseEntryTests
{
    private static void Check(bool ok)
    {
        if (!ok) throw new InvalidOperationException("Unexpected cutaway state.");
    }

    public static void Addressed()
    {
        var path = HouseEntry.Open(false, Kitchen);
        Check(path.Address == Kitchen && !path.ChooseRoom);
        Check(!HouseEntry.IsRoom(Pots) && !HouseEntry.IsRoom(Meadow));
    }

    public static void General()
    {
        var path = HouseEntry.Open(false, null);
        Check(path.ChooseRoom && Enum.GetValues<Location>().Count(HouseEntry.IsRoom) == 3);
    }

    public static void PassThrough()
    {
        var route = new WorldRoute();
        route.Confirm(new(Bedroom), TravelSource.Manual);
        route.Confirm(new(Pots), TravelSource.Manual);
        route.Arrive(out _);
        Check(!route.State.Visited(new(Bedroom)) && !HouseEntry.Open(false, null).Short);
    }

    public static void Repeat()
    {
        Check(HouseEntry.Open(true, Studio).Short && HouseEntry.Open(true, null).Short);
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore, HouseSeen = true };
        Check(WorldCodec.Decode(WorldCodec.Encode(state)).State == state);
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        doc.Remove("HouseSeen");
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).Status == ReadStatus.Invalid);
        KitchenTests.Legacy(doc);
        doc["Version"] = 4;
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State == state with { HouseSeen = false });
    }
}
