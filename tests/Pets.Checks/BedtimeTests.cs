using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class BedtimeTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void Cover()
    {
        foreach (bool fed in new[] { false, true })
        foreach (bool drank in new[] { false, true })
        {
            var bed = new Bedtime();
            Check(bed.Cover(fed, drank) == BedResult.None, "No request on the floor");
            bed.Enter();
            var before = bed.State;
            Check(!before.Covered && bed.Release(false, fed, drank) == BedResult.None &&
                  bed.State == before, "Early release leaves the bed unchanged");
            bed.Select();
            Check(bed.State.Selected && !bed.State.Covered, "Selection never covers");
            bed.Cancel();
            Check(bed.State == before, "Cancel selection");
            var expected = fed && drank ? BedResult.SleepRequested : BedResult.NeedTable;
            Check(bed.Cover(fed, drank) == expected && bed.State.Covered == (fed && drank), "Daily care");
            if (fed && drank) Check(bed.Cover(true, true) == BedResult.None, "No duplicate night");
            else Check(bed.Release(true, true, true) == BedResult.SleepRequested, "Retry after care");
            bed.Leave();
            Check(!bed.State.InBed && bed.Cover(true, true) == BedResult.None, "Leave cancels");
        }
    }

    public static void Lamp()
    {
        var bed = new Bedtime();
        bed.ToggleLight();
        Check(bed.State.LampOn, "Daytime switch");
        bed.ToggleLight();
        bed.Evening();
        Check(bed.State.LampOn, "Dusk");
        bed.ToggleLight();
        bed.Enter();
        bed.Leave();
        bed = new(bed.State);
        Check(!bed.State.LampOn, "Manual off survives re-entry");
        bed.Enter();
        Check(bed.Cover(true, true)==BedResult.SleepRequested, "Light independent");
        bed.ToggleLight();
        bed.Morning();
        Check(!bed.State.LampOn && !bed.State.InBed, "Dawn");
    }

    public static void Saved()
    {
        var bed = new Bedtime();
        bed.Enter();
        bed.Select();
        var world = WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore, ActiveSeconds = 650 };
        Check(!(world with { Bed = bed.State }).IsValid(), "Bed belongs in bedroom");
        var doc = JsonNode.Parse(WorldCodec.Encode(world))!.AsObject();
        ReadResult Decode() => WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc));
        doc.Remove("Bed");
        Check(Decode().Status == ReadStatus.Invalid, "Missing bed");
        doc["Version"] = 12;
        Check(Decode().State == world with { Bed = new BedState(LampOn:true) }, "Upgrade at dusk");
        doc["ActiveSeconds"] = 599;
        Check(Decode().State?.Bed == default(BedState), "Upgrade before dusk");
    }
}
