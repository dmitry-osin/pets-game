using System.Text.Json;
using System.Text.Json.Nodes;
using Pets.Rules;
using static Pets.Rules.Location;
using static Pets.Rules.TravelSource;

namespace Pets.Checks;

internal static class RouteTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void Ring()
    {
        RoutePoint[] pages = [new(Meadow), new(Bedroom), new(Kitchen), new(Studio), new(Pots),
            new(Pots, true), new(Location.Orchard)];
        foreach (int side in new[] { -1, 1 })
        {
            var point = new RoutePoint(Meadow);
            for (int step = 1; step <= pages.Length; step++)
            {
                point = WorldRoute.Page(point, side, grove: false);
                var expected = pages[(pages.Length + side * step) % pages.Length];
                if (expected.Spring && side < 0) expected = new(Location.Orchard, true);
                Check(point == expected, "Missing page or wrong bank.");
            }
        }
        Location[] stops = [Bedroom, Kitchen, Studio, Pots, Location.Orchard, Meadow];
        Check(WorldRoute.AddressCount(false) == stops.Length, "Extra stop.");
        foreach (var origin in stops)
        foreach (int direction in new[] { -1, 1 })
        {
            var current = origin;
            for (int i = 0; i < stops.Length; i++)
            {
                var next = WorldRoute.Step(current, direction, grove: false);
                Check(next == stops[(Array.IndexOf(stops, current) + direction + 6) % 6], "Wrong neighbour.");
                Check(WorldRoute.Step(next, -direction, grove: false) == current, "Reverse lost the origin.");
                current = next;
            }
            Check(current == origin, "Ring did not close.");
        }
    }

    public static void SkippedKitchen()
    {
        var route = new WorldRoute();
        Check(route.Confirm(new(Kitchen), Manual) && route.Confirm(new(Studio), Manual), "Cannot redirect.");
        Check(route.State.Origin.Place == Meadow && !route.State.Visited(new(Kitchen)), "Early visit.");
        Check(route.Arrive(out bool first) && first && !route.State.Visited(new(Kitchen)), "Visited in passing.");
        Check(route.Confirm(new(Kitchen), Map) && route.Arrive(out first) && first, "Missing kitchen visit.");
        Check(!route.Arrive(out _) && route.State.Visited(new(Kitchen)), "Duplicate or lost visit.");
        Check(route.Confirm(new(Pots), Manual) && route.Confirm(new(Kitchen), Manual) &&
            route.Arrive(out first) && !first && !route.State.Visited(new(Pots)), "Reversal repeated visit.");
    }

    public static void ReturnStack()
    {
        var route = new WorldRoute();
        void Go(RoutePoint target, TravelSource source)
        {
            Check(route.Confirm(target, source) && route.Arrive(out _), $"Failed {source} to {target}.");
        }
        Go(new(Pots), Hint);
        Go(new(Pots, true), Hint);
        Check(!route.Confirm(new(Meadow), Return), "Skipped return step.");
        Check(!route.Confirm(new(Pots, true), Map) && route.State.ReturnPath.Length == 2, "Map erased path.");
        Go(new(Pots), Return);
        Go(new(Meadow), Return);
        Check(route.State.ReturnPath.IsEmpty && !route.Confirm(new(Pots), Return), "Return past origin.");
        foreach (var source in new[] { Manual, Map })
        {
            Go(new(Location.Orchard, true), Hint);
            Check(route.State.ReturnPath.Length == 1, "Missing return.");
            Go(new(Meadow), source);
            Check(route.State.ReturnPath.IsEmpty, "Manual trip kept path.");
        }
    }

    public static void Resume()
    {
        var route = new WorldRoute();
        Check(route.Confirm(new(Pots), Hint) && route.Arrive(out _) &&
            route.Confirm(new(Pots, true), Hint), "Cannot confirm spring.");
        var state = WorldSnapshot.New(Guid.NewGuid()) with
            { Mode = MeadowMode.Explore, Route = route.State, ActiveSeconds = 245 };
        var loaded = WorldCodec.Decode(WorldCodec.Encode(state)).State;
        Check(loaded == state, "Lost pending trip or history.");
        var resumed = new WorldRoute(loaded!.Route);
        Check(resumed.Arrive(out bool first) && first && resumed.State.ReturnPath.Length == 2, "Missing stop.");
        Check(!new WorldRoute(resumed.State).Arrive(out _), "Repeated stop on second reload.");
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        ReadResult Decode() => WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc));
        doc.AsObject().Remove("HouseSeen");
        KitchenTests.Legacy(doc);
        doc["Version"] = 3;
        Check(Decode().Status == ReadStatus.Invalid, "Mixed version accepted.");
        doc.Remove("Route");
        Check(Decode().State == state with { Route = RouteSnapshot.Initial }, "Lost version 3 progress.");
        doc["Version"] = WorldSnapshot.CurrentVersion;
        doc["HouseSeen"] = false;
        Check(Decode().Status == ReadStatus.Invalid, "Missing route accepted.");
    }

    public static void InvalidRoute()
    {
        var route = new WorldRoute();
        Check(!route.Confirm(new(Bedroom, true), Map) && !route.Confirm(new((Location)22), Manual)
            && !route.Confirm(new(Studio), (TravelSource)55), "Invalid target or source.");
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore };
        foreach (var broken in new[] { state.Route with { Visits = 0 }, state.Route with { Visits = -1 },
            state.Route with { Target = new(Pots) }, state.Route with { Target = new((Location)32), InTransit = true },
            state.Route with { ReturnPath = [new(Meadow, true)] }, state.Route with { ReturnPath = [new(Studio)] } })
            Check(!(state with { Route = broken }).IsValid(), "Malformed route accepted.");
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        doc["Route"]!["ReturnPath"] = null;
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc)).Status == ReadStatus.Invalid, "Null path.");
    }

    public static void BrokenHistory()
    {
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore };
        var doc = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        var route = doc["Route"]!;
        ReadResult Decode() => WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(doc));
        route["ReturnPath"] = new JsonArray(route["Target"]!.DeepClone());
        Check(Decode().Status == ReadStatus.Invalid, "Return to the current stop would block the stack.");
        route["InTransit"] = true;
        route["Target"]!["Place"] = (int)Pots;
        Check(Decode().Status == ReadStatus.Success, "Valid pending hint rejected.");
        route["ReturnPath"]!.AsArray().Add(route["Origin"]!.DeepClone());
        Check(Decode().Status == ReadStatus.Invalid, "Duplicate consecutive return steps accepted.");
        route["ReturnPath"] = new JsonArray();
        doc["Mode"] = (int)MeadowMode.Greeting;
        Check(Decode().Status == ReadStatus.Invalid, "Pending trip during greeting accepted.");
        doc["Mode"] = (int)MeadowMode.Close;
        Check(Decode().Status == ReadStatus.Invalid, "Travel in close-up accepted.");
        doc["Mode"] = (int)MeadowMode.Explore;
        doc["Choice"] = (int)MeadowChoice.Cup;
        Check(Decode().Status == ReadStatus.Invalid, "Local selection during travel accepted.");
    }
}
