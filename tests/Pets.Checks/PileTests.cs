using Pets.Rules;
using System.Numerics;

namespace Pets.Checks;

internal static class PileTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void PileBoundaries()
    {
        var sizes = new[] { PileSize.Hidden, PileSize.Single, PileSize.Pair, PileSize.Pyramid,
            PileSize.Pyramid, PileSize.Pyramid, PileSize.Heap, PileSize.Heap, PileSize.Heap,
            PileSize.Heap, PileSize.Full };
        for (int i = 0; i < sizes.Length; i++)
            Check(PileView.For(i) == sizes[i], $"Wrong pile size at {i}.");
        foreach (var n in new[] { new BigInteger(100000), BigInteger.Pow(10, 48) + 37 })
        {
            Check(PileView.For(n) == PileView.For(10), "More stock must not spawn extra models.");
            Check(PileView.Label(n) == n.ToString() && PileView.Label(n) != PileView.Label(10), "Keep exact count.");
        }
    }

    public static void BasketOpen()
    {
        var clock = new WorldClock(179);
        clock.Advance(2, WorldMode.Basket);
        Check(clock.ActiveSeconds == 181, "Opening the basket does not pause the day.");
    }

    public static void SharedReserve()
    {
        foreach (var place in new[] { Location.Pots, Location.Orchard, Location.Kitchen, Location.Studio })
        {
            var route = new WorldRoute();
            route.Confirm(new(place), TravelSource.Map);
            route.Arrive(out _);
            var state = WorldSnapshot.New(Guid.NewGuid()) with
            {
                Route = route.State, Mode = MeadowMode.Explore, Choice = MeadowChoice.Seat3
            };
            Check(state.IsValid() == (place != Location.Studio), $"Unexpected reserve in {place}");
            if (place != Location.Studio)
                Check(WorldCodec.Decode(WorldCodec.Encode(state)).State == state, "Keep selection on reload.");
        }
    }
}
