using System;

namespace Pets.Rules;

// The order also indexes the saved stock counts.
public enum FruitKind
{
    Strawberry, Blueberry, Raspberry, Blackberry, RedCurrant, Gooseberry,
    Mandarin, Lemon, Kiwi, Peach, Pineapple, Banana, Apple, Pear
}

public enum FruitPlant { BerryBush, Pot, Tree }
public enum Flavor { Sweet, Sour, Juicy }

public readonly record struct FruitSpec(FruitPlant Plant, int Harvest, int Bites, Flavor Flavor,
    bool NeedsPeeling = false, bool Favorite = false);

public static class FruitCatalog
{
    public static FruitSpec Get(FruitKind kind) => kind switch
    {
        FruitKind.Strawberry => new(FruitPlant.BerryBush, 3, 3, Flavor.Sweet),
        FruitKind.Blueberry  => new(FruitPlant.BerryBush, 5, 1, Flavor.Sweet),
        FruitKind.Raspberry  => new(FruitPlant.BerryBush, 4, 2, Flavor.Sweet),
        FruitKind.Blackberry => new(FruitPlant.BerryBush, 4, 2, Flavor.Juicy),
        FruitKind.RedCurrant => new(FruitPlant.BerryBush, 5, 1, Flavor.Sour),
        FruitKind.Gooseberry => new(FruitPlant.BerryBush, 4, 2, Flavor.Sour),
        FruitKind.Mandarin   => new(FruitPlant.Pot, 3, 3, Flavor.Juicy, NeedsPeeling: true),
        FruitKind.Lemon      => new(FruitPlant.Pot, 3, 3, Flavor.Sour, NeedsPeeling: true),
        FruitKind.Kiwi       => new(FruitPlant.Pot, 3, 3, Flavor.Sour, NeedsPeeling: true),
        FruitKind.Peach      => new(FruitPlant.Pot, 2, 4, Flavor.Sweet),
        FruitKind.Pineapple  => new(FruitPlant.Pot, 1, 5, Flavor.Juicy, NeedsPeeling: true),
        FruitKind.Banana     => new(FruitPlant.Pot, 4, 4, Flavor.Sweet, NeedsPeeling: true),
        FruitKind.Apple      => new(FruitPlant.Tree, 8, 4, Flavor.Juicy, Favorite: true),
        FruitKind.Pear       => new(FruitPlant.Tree, 6, 4, Flavor.Juicy),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
