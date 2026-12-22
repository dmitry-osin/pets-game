using System.Text.Json;
using System.Text.Json.Nodes;
using Pets.Rules;

namespace Pets.Checks;

internal static class EnergyTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void RestCap()
    {
        var energy = new Energy();
        energy.Advance(Occupation.Rest, 3600);
        Check(energy.Fatigue == 0, "Rest must not tire a fresh pet.");
        energy.Advance(Occupation.Ball, 120);
        Check(energy.Fatigue == 180, "Two minutes of ball.");
        energy.Advance(Occupation.Ball, 3600);
        Check(energy.Fatigue == 600, "No hidden debt.");
        energy.Advance(Occupation.Pet, 60);
        Check(energy.Fatigue == 540, "First minute of petting.");
        energy.Advance(Occupation.Pet, 120);
        Check(energy.Fatigue == 420, "Three minutes of petting.");
        energy.Advance(Occupation.Rest, 3600);
        Check(energy.Fatigue == 180, "Calm floor.");
        energy.Wake();
        Check(energy.Fatigue == 0 && energy.Band == EnergyBand.Fresh, "Wake.");
    }

    public static void Rates()
    {
        foreach (var (activity, gain) in new[] {
            (Occupation.Normal, 60), (Occupation.Ball, 90), (Occupation.Tickle, 90),
            (Occupation.Move, 75), (Occupation.Pet, -60), (Occupation.Draw, -30),
            (Occupation.Watch, -30), (Occupation.Rest, -15) })
        {
            var energy = new Energy(360);
            energy.Advance(activity, 60);
            Check(energy.Fatigue == 360 + gain, activity.ToString());
            energy.Advance(activity, double.NaN);
            energy.Advance(activity, double.PositiveInfinity);
            energy.Advance(activity, -5);
            Check(energy.Fatigue == 360 + gain, "Invalid step.");
        }
    }

    public static void Boundaries()
    {
        foreach (int fps in new[] { 30, 60, 144 })
        {
            var energy = new Energy();
            for (int i = 1; i <= 600 * fps; i++)
            {
                var band = energy.Advance(Occupation.Normal, 1d / fps);
                var expected = (i / fps) switch
                {
                    < 180 => EnergyBand.Fresh, < 420 => EnergyBand.Calm,
                    < 600 => EnergyBand.Tired, _ => EnergyBand.Sleepy
                };
                Check(band == expected, "Frame boundary.");
            }
            Check(energy.Advance(Occupation.Watch, .1) == EnergyBand.Tired, "Rest starts immediately.");
        }
    }

    public static void Saved()
    {
        var state = WorldSnapshot.New(Guid.NewGuid()) with
            { ActiveSeconds = 1200, Fatigue = 273.25, Mode = MeadowMode.Explore };
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        ReadResult Decode() => WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc));
        Check(Decode().State == state, "Round trip.");
        foreach (var value in new[] { -0.01, 600.01 })
        {
            doc["Fatigue"] = value;
            Check(Decode().Status == ReadStatus.Invalid, "Out of range.");
        }
        doc.Remove("Fatigue");
        Check(Decode().Status == ReadStatus.Invalid, "Missing fatigue.");
        doc.Remove("Bed");
        doc.Remove("Prompts");
        doc["Version"] = 10;
        Check(Decode().State == state with { Fatigue = 0, Bed = new BedState(LampOn:true) }, "No fatigue inferred from daylight.");
        doc["Fatigue"] = 0;
        Check(Decode().Status == ReadStatus.Invalid, "Unexpected legacy field.");
    }
}
