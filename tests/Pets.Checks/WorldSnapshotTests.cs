using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class WorldSnapshotTests
{
    private static WorldSnapshot Sample()
    {
        var initial = WorldSnapshot.New(Guid.NewGuid());
        var p = new Pantry();
        p.Reserve(FruitKind.Apple);
        var apple = p.Take(FruitKind.Apple, Location.Meadow);
        p.Bite(apple);
        p.Bite(apple);
        p.Settle(apple, Location.Meadow, new(0, 2));
        return initial with
        {
            Revision = 42, DaysLived = 17, Mode = MeadowMode.Explore, Position = new(-1, 0.3f),
            Trail = new(new(new(0.1f, 0), 0.22f), default, default, default, new(new(-0.1f, 0), 0), 0.3f, 0.5f),
            Cup = new(3, new(1, -1)), Ball = new(3, 1),
            Basket = p.Capture(),
            Choice = MeadowChoice.Loose1, Ate = true, Drank = true
        };
    }

    public static void Foreground()
    {
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Position = new(0, 3.55f), Mode = MeadowMode.Explore };
        if (WorldCodec.Decode(WorldCodec.Encode(state)).State != state)
            throw new InvalidOperationException("Resume on foreground grass.");
        if ((state with { Position = new(0, -3.55f) }).IsValid() || (state with { Ball = new(0, 3.55f) }).IsValid())
            throw new InvalidOperationException("Keep the rear fence and the original ball bounds.");
        var route = new WorldRoute();
        route.Confirm(new(Location.Kitchen), TravelSource.Map);
        route.Arrive(out _);
        if ((state with { Route = route.State }).IsValid() || !(state with { Route = route.State, Position = default }).IsValid())
            throw new InvalidOperationException("Room bounds stay unchanged.");
    }

    public static void RoundTrip()
    {
        var sample = Sample();
        var initial = WorldSnapshot.New(sample.ProfileId);
        if (initial.Pet != new SessionStart(7, 3, Mood.Curious) || initial.DaysLived != 0 ||
            initial.Pet != sample.Pet || initial.Cup.Portions != 4 || Pantry.Restore(initial.Basket).Count(FruitKind.Apple) != 3)
            throw new InvalidOperationException("The age and the elapsed days must be independent.");

        foreach (var state in new[] { initial, sample,
            sample with { Mode = MeadowMode.Close, Choice = MeadowChoice.None, Cup = new(0, null) } })
        {
            var bytes = WorldCodec.Encode(state);
            var result = WorldCodec.Decode(bytes);
            if (result.Status != ReadStatus.Success || result.State != state)
                throw new InvalidOperationException("The snapshot changed on round trip.");
        }
    }

    public static void UnknownVersion()
    {
        var future = JsonSerializer.SerializeToUtf8Bytes(new { Version = WorldSnapshot.CurrentVersion + 1, Other = 1 });
        if (WorldCodec.Decode(future) != new ReadResult(ReadStatus.Unsupported))
            throw new InvalidOperationException("Decide compatibility before parsing the payload.");
    }

    public static void RejectInvalid()
    {
        var state = Sample();
        // Keep the wire format of a valid snapshot, even for values the writer refuses.
        var node = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        foreach (var bad in new[]
        {
            state with { ProfileId = Guid.Empty }, state with { DaysLived = -1 }, state with { Revision = -1 },
            state with { Pet = state.Pet with { Stage = 4 } }, state with { Position = new(45, 0) },
            state with { Ball = new(0, -2.6f) }, state with { Mode = (MeadowMode)99 },
            state with { Mode = MeadowMode.Close }, state with { Choice = MeadowChoice.Seat3 },
            state with { Choice = MeadowChoice.Loose2 }, state with { Cup = new(5, null) },
            state with { Cup = new(0, new(1, 1)) }, state with { Cup = new(2, null, true) },
            state with { Basket = state.Basket with { Counts = state.Basket.Counts.SetItem(0, "-1") } },
            state with { Basket = state.Basket with { Outside = [state.Basket.Outside[0], state.Basket.Outside[0]] } },
            state with { Trail = state.Trail!.Value with { Neck = 5 } }
        })
        {
            Reject(JsonSerializer.SerializeToUtf8Bytes(bad));
            try { WorldCodec.Encode(bad); }
            catch (ArgumentException) { continue; }
            throw new InvalidOperationException("Invalid snapshot accepted for writing.");
        }
        node.Remove("DaysLived");
        Reject(JsonSerializer.SerializeToUtf8Bytes(node));
    }

    public static void Malformed()
    {
        Reject([]);
        Reject("null"u8.ToArray());
        Reject("{\"Version\":1"u8.ToArray());
        Reject("{\"Version\":null}"u8.ToArray());
        var bytes = WorldCodec.Encode(Sample());
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Reject(System.Text.Encoding.UTF8.GetBytes(text.Replace("\"X\":3,", "\"X\":1e500,")));
        Reject(System.Text.Encoding.UTF8.GetBytes("{\"Version\":1," + text[1..]));
        try { WorldCodec.Encode(Sample() with { Ball = new(float.NaN, 1) }); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Non-finite ball position.");
    }

    public static void Care()
    {
        var state = Sample();
        var basket = Pantry.Restore(state.Basket);
        if (basket.Outside.Count != 1 || basket.Bite(basket.Outside[0].Id) != 1)
            throw new InvalidOperationException("Apple or bite count was reset.");
        if (basket.Count(FruitKind.Apple) != 2) throw new InvalidOperationException("Wrong apple count.");
        var cup = Cup.Restore(state.Cup);
        if (!cup.Available || cup.Level != 0.75) throw new InvalidOperationException("Water changed.");
        var empty = Cup.Restore(new(0, null));
        if (empty.Available || empty.Returning || empty.Level != 0)
            throw new InvalidOperationException("Restored an empty cup in the child's hand.");
        empty.Tick(1.5);
        if (empty.Available || empty.Level != 0) throw new InvalidOperationException("Empty cup refilled itself.");
    }

    private static void Reject(byte[] data)
    {
        if (WorldCodec.Decode(data) != new ReadResult(ReadStatus.Invalid))
            throw new InvalidOperationException("Corrupt snapshot accepted.");
    }
}
