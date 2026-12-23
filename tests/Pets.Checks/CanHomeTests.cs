using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class CanHomeTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void FirstCan()
    {
        foreach (var first in new[] { GardenSite.Pots, GardenSite.Orchard, GardenSite.Spring })
        {
            var can = new CanHome();
            Check(can.Visit(GardenSite.Pots, false) == default, "Passing through cannot issue a can.");
            Check(can.Visit(first, true) == new CanPlacement(first, 4), "First actual stop.");
            Check(can.Visit(GardenSite.Outside, true) == new CanPlacement(GardenSite.Spring, 4), "Park full can.");
            Check(can.Visit(GardenSite.Pots, true).Site == GardenSite.Spring, "No second can.");
            can.Visit(GardenSite.Spring, true);
            Check(can.Visit(GardenSite.Orchard, true).Site == GardenSite.Orchard, "Choose either exit.");
            for (int i = 0; i < 4; i++) Check(can.Spend(), "Available portion.");
            Check(!can.Spend() && can.State is { Site: GardenSite.Spring, Portions: 0, Invite: true }, "Empty goes home.");
            can.Invited();
            can.Visit(GardenSite.Spring, true);
            can.Dock(true);
            can.Fill(1);
            can.Visit(GardenSite.Pots, true);
            Check(can.Spend() && !can.State.Invite, "One invitation.");
        }
    }

    public static void SaveCan()
    {
        var route = new WorldRoute();
        route.Confirm(new(Location.Pots,true), TravelSource.Map);
        route.Arrive(out _);
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Route = route.State, Mode = MeadowMode.Explore,
            Can = new(GardenSite.Spring, 2, Docked:true, Introduced:true) };
        Check(WorldCodec.Decode(WorldCodec.Encode(state)).State == state, "Keep dock and exact fill.");
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        doc.Remove("Can");
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).Status == ReadStatus.Invalid, "Missing can.");
        doc.AsObject().Remove("Garden");
        doc.AsObject().Remove("Orchard");
        doc.AsObject().Remove("Fatigue");
        doc.AsObject().Remove("Bed");
        doc.AsObject().Remove("Prompts");
        doc["Version"] = 7;
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).State == state with { Can = default }, "Legacy world.");
        var legacy = JsonNode.Parse(WorldCodec.Encode(WorldSnapshot.New(Guid.NewGuid())))!.AsObject();
        legacy["Version"] = 6;
        legacy.Remove("Garden");
        legacy.Remove("Orchard");
        legacy.Remove("Fatigue");
        legacy.Remove("Bed");
        legacy.Remove("Prompts");
        legacy.Remove("Transfer");
        legacy["Cup"]!["ToKitchen"] = false;
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(legacy)).Status == ReadStatus.Invalid, "Unexpected field in v6.");
        Check(!(state with { Can = new(GardenSite.Pots, 0) }).IsValid(), "Empty cannot remain in pots.");
        Check(!(state with { Can = new(GardenSite.Spring, 5) }).IsValid(), "Never a fifth portion.");
        Check(!(state with { Can = new(GardenSite.Orchard, 2, Docked:true) }).IsValid(), "No dock in orchard.");
    }

    public static void PlantWithParkedCan()
    {
        var can = new CanHome();
        var point = new MeadowPoint(1, 1);
        can.Restore(new(GardenSite.Spring, 1, Introduced: true), new(Location.Orchard));
        Check(can.AtBankFromSide && !can.BringToPots(point), "Only planting at the pots can recall the can.");
        can.Visit(GardenSite.Pots, true);
        Check(can.BringToPots(point) && !can.AtBankFromSide, "Bring the parked can to the plant.");
        Check(can.State == new CanPlacement(GardenSite.Pots, 1, Introduced: true, Position: point), "Keep the last portion.");
        Check(can.Spend() && can.AtBankFromSide && !can.BringToPots(point), "Empty can stays on the bank.");
        Check(can.State == new CanPlacement(GardenSite.Spring, 0, Introduced: true), "Do not repeat the invitation.");
    }
}
