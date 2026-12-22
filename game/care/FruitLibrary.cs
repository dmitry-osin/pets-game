using Godot;
using Pets.Rules;

namespace Pets;

internal static class FruitLibrary
{
    private static readonly string[] Names =
    [
        "strawberry","blueberry","raspberry","blackberry","currant","gooseberry",
        "mandarin","lemon","kiwi","peach","pineapple","banana","apple","pear"
    ];

    internal static readonly FruitKind[] Kinds = System.Enum.GetValues<FruitKind>();

    internal static PackedScene Plant(FruitKind kind) =>
        GD.Load<PackedScene>($"res://garden/plants/{Names[(int)kind]}.glb");

    internal static PackedScene Model(FruitKind kind) =>
        GD.Load<PackedScene>($"res://care/{Names[(int)kind]}.glb");

    internal static FruitView Create(FruitKind kind, int? left = null, bool peeled = false)
    {
        var fruit = GD.Load<PackedScene>("res://care/Fruit.tscn").Instantiate<FruitView>();
        fruit.Show(kind, left ?? FruitCatalog.Get(kind).Bites, peeled);
        return fruit;
    }

    // Prefer variety. A second copy appears only when there are spare seats.
    internal static FruitKind?[] Seats(Pantry stock, FruitKind? reserved = null)
    {
        var result = new FruitKind?[3];
        int i = 0;
        for (int copy = 0; copy < 3; copy++)
        {
            foreach (var kind in Kinds)
            {
                if (stock.Count(kind) <= copy + (kind == reserved ? 1 : 0)) continue;
                result[i++] = kind;
                if (i == result.Length) return result;
            }
        }
        return result;
    }
}
