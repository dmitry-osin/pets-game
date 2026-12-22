using System.Text.Json;
using System.Text.Json.Nodes;
using Pets.Rules;
using static Pets.Rules.WishKind;

namespace Pets.Checks;

internal static class NeedsTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void NeedTimers()
    {
        var day = new CareDay(3);
        var needs = new Needs(day);
        needs.Advance(Occupation.Normal, 59.99);
        Check(!needs.Thirsty && !needs.Hungry, "Early request");
        needs.Advance(Occupation.Normal, .01);
        Check(needs.Thirsty && !needs.Hungry, "First drink");
        needs.Advance(Occupation.Normal, 60);
        Check(needs.Thirsty && needs.Hungry, "First food");
        Check(needs.Record(new(3, 1, ServingKind.Bite)) && needs.Thirsty && !needs.Hungry, "Food first");
        Check(needs.Record(new(3, 2, ServingKind.Sip)) && day.ReadyForBed, "Water second");
        needs.Advance(Occupation.Normal, 299);
        Check(!needs.Thirsty && !needs.Hungry, "Early repeat");
        needs.Advance(Occupation.Normal, 1);
        Check(needs.Thirsty && !needs.Hungry, "Repeat water");
        needs.Advance(Occupation.Normal, 120);
        Check(needs.Thirsty && needs.Hungry && day.ReadyForBed, "Repeat food keeps marks");

        needs = new(new(1));
        needs.Advance(Occupation.Tickle, 40);
        Check(needs.Thirsty && needs.Hunger == 50, "Tickle");
        needs.Record(new(1, 1, ServingKind.Bite));
        needs.Advance(Occupation.Ball, 20);
        Check(!needs.Record(new(1, 1, ServingKind.Bite)) && !needs.Record(new(2, 2, ServingKind.Bite))
            && needs.Hunger == 30, "Duplicate or stale bite");
        needs.Record(new(1, 2, ServingKind.Bite));
        Check(needs.Hunger == 0 && needs.Thirsty, "Every bite restarts only food");
    }

    public static void Rates()
    {
        foreach (var (activity, gain) in new[] { (Occupation.Normal, 20), (Occupation.Move, 25),
            (Occupation.Ball, 30), (Occupation.Pet, 15), (Occupation.Draw, 15),
            (Occupation.Rest, 10), (Occupation.Watch, 10) })
        {
            var n = new Needs(new(1));
            n.Advance(activity, 20);
            Check(n.Thirst == gain && n.Hunger == gain, activity.ToString());
        }
        foreach (int fps in new[] { 30, 60, 144 })
        {
            var n = new Needs(new(1));
            n.Advance(Occupation.Normal, double.NaN);
            n.Advance(Occupation.Normal, -1);
            for (int i = 1; i <= 120*fps; i++)
            {
                n.Advance(Occupation.Normal, 1d/fps);
                Check(n.Thirsty == (i >= 60*fps) && n.Hungry == (i >= 120*fps), "Frame boundary");
            }
        }
    }

    public static void Remind()
    {
        var q = new PromptQueue(new(1), new(600));
        q.Needs.Advance(Occupation.Normal, 120);
        Check(q.Next(120, true) == null && q.Next(121, false, Ball) == Water, "Busy and priority");
        Check(q.Next(125.99, false) == Water && q.Next(126, false) == null, "Five seconds");
        Check(q.Next(155.99, false, Home) == null && q.Next(156, false) == Food, "Global quiet");
        q.Next(161, false);
        Check(q.Next(191, false, Belly) == Sleep, "Sleep before invitations");
        q.Next(196, false);
        Check(q.Next(226, false, Ball) == Ball, "Optional");
        q.Next(227, true);
        Check(q.Next(246, false) == null && q.Next(257, false) == Water, "Quiet from interruption");
        q.Next(262, false);
        Check(q.Next(292, false) == Food, "Independent reminder");

        q = new(new(1), new());
        q.Needs.Advance(Occupation.Normal, 60);
        double at = 60;
        foreach (int gap in new[] { 120, 240, 300, 300 })
        {
            Check(q.Next(at, false) == Water, "Water reminder");
            q.Next(at+5, false);
            at += 5 + gap;
            Check(q.Next(at-.001, false) == null, "Too soon");
        }
        Check(q.Next(9900, true) == null && q.Next(9901, false) == Water &&
            q.Next(9906, false) == null && q.Next(9936, false) == null, "No backlog");
    }

    public static void DeferredCare()
    {
        var q = new PromptQueue(new(1), new());
        Check(q.Next(0, false, Tap, canServe: false) == null, "No tap hint without a cup station");
        q.Needs.Advance(Occupation.Normal, 120);
        var due = q.State;
        Check(q.Next(120, false, canServe: false) == null && q.State == due,
            "Waiting for a care station must not spend reminders");
        Check(q.Next(121, false) == Water, "Water first on return");
        q.Record(new(1, 1, ServingKind.Sip), 122);
        Check(q.Next(152, false, canServe: false) == null && q.Next(153, false) == Food,
            "Food waits independently after drinking");

        q = new(new(1), new(600));
        q.Needs.Advance(Occupation.Normal, 120);
        Check(q.Next(120, false, canServe: false) == Sleep, "Deferred meals do not hide sleep");
    }

    public static void Satisfied()
    {
        var energy = new Energy(600);
        var q = new PromptQueue(new(1), energy);
        Check(q.Next(0, false) == Sleep, "Sleepy");
        energy.Advance(Occupation.Rest, 1);
        Check(q.Next(1, false) == null, "Withdraw sleep");
        q.Needs.Advance(Occupation.Normal, 120);
        Check(q.Next(121, false) == Water, "Drink first");
        q.Record(new(1, 1, ServingKind.Sip), 122);
        Check(q.Next(122, false) == null && q.Next(152, false) == Food, "Remove water");
        q.Record(new(1, 2, ServingKind.Bite), 153);
        q.Needs.Advance(Occupation.Normal, 299);
        q.Record(new(1, 3, ServingKind.Sip), 452);
        q.Needs.Advance(Occupation.Normal, 1);
        Check(q.Next(453, false) == null, "Early second drink");

        q = new(new(1, ate: true, drank: true), new());
        q.Needs.Advance(Occupation.Normal, 300);
        Check(q.Next(300, false, Tap) == Water, "Thirst takes over from the tap tutorial");
        q.Next(305, false, Tap);
        Check(q.Next(335, false, Tap) == null && q.Next(425, false, Tap) == Water, "No duplicate tap");
    }

    public static void FoodPicture()
    {
        var noApples = OrchardState.Initial with { Apples = [1,2,3,4,5,6,7,8] };
        var noFruit = noApples with { Pears = [1,2,3,4,5,6] };
        var garden = GardenState.Initial;
        var empty = garden with { First = garden.Second };
        Check(Needs.RipeTreat(noApples, empty) == FruitKind.Pear, "Only pears ready");
        Check(Needs.RipeTreat(noFruit, garden) == FruitKind.Strawberry, "Only berries ready");
        Check(Needs.RipeTreat(noFruit, empty) == null, "No imaginary fruit");
    }

    public static void Resume()
    {
        var q = new PromptQueue(new(1), new());
        q.Needs.Advance(Occupation.Normal, 120);
        q.Next(120.16666666666667, false);
        q.Next(125.16666666666667, false);
        const double boundary = 155.16666666666666;
        Check(q.Next(boundary, false) == Food &&
            (WorldSnapshot.New(Guid.NewGuid()) with { ActiveSeconds = boundary, Prompts = q.State }).IsValid(),
            "Snapshot on the first frame after shared quiet");
        q = new(new(1), new());
        q.Needs.Advance(Occupation.Normal, 120);
        q.Next(120, false);
        q.Next(125, false);
        q.Next(155, false);
        var saved = WorldSnapshot.New(Guid.NewGuid()) with
            { ActiveSeconds = 157, Mode = MeadowMode.Explore, Prompts = q.State };
        var doc = JsonNode.Parse(WorldCodec.Encode(saved))!.AsObject();
        ReadResult Decode() => WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc));
        var loaded = Decode().State!;
        Check(loaded == saved, "State round trip");
        q = new(new(2), new(), loaded.Prompts);
        Check(q.Next(157, false) == Food && q.Next(160, false) == null, "Remaining display");
        q = new(new(3), new(), q.State);
        Check(q.Next(189.99, false, Ball) == null && q.Next(190, false) == null &&
            q.Next(245, false) == Water, "Remaining silence and reminders");
        doc["Prompts"]!["Thirst"] = 61;
        Check(Decode().Status == ReadStatus.Invalid, "Excess progress");
        doc.Remove("Bed");
        doc.Remove("Prompts");
        Check(Decode().Status == ReadStatus.Invalid, "Missing timers");
        doc["Version"] = 11;
        Check(Decode().State == saved with { Prompts = default }, "Legacy world");
    }
}
