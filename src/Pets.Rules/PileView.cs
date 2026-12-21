using System.Numerics;

namespace Pets.Rules;

public enum PileSize { Hidden, Single, Pair, Pyramid, Heap, Full }

public static class PileView
{
    public static PileSize For(BigInteger count)
    {
        if (count.Sign <= 0) return PileSize.Hidden;
        if (count.IsOne) return PileSize.Single;
        if (count == 2) return PileSize.Pair;
        if (count <= 5) return PileSize.Pyramid;
        return count <= 9 ? PileSize.Heap : PileSize.Full;
    }

    public static string Label(BigInteger count) => count.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static bool AvailableAt(Location place, bool kitchenSeen) =>
        place is Location.Pots or Location.Orchard || place == (kitchenSeen ? Location.Kitchen : Location.Meadow);
}
