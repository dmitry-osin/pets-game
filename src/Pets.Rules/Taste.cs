namespace Pets.Rules;

public readonly record struct TasteReaction(Flavor? Taste, bool Hearts);

public static class Taste
{
    public static TasteReaction AtBite(FruitKind kind, int before)
    {
        var spec = FruitCatalog.Get(kind);
        return before == spec.Bites ? new(spec.Flavor, spec.Favorite) : default;
    }
}
