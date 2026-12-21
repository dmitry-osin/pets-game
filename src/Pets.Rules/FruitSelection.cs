using System;

namespace Pets.Rules;

// Keep the three original apple seat numbers and all existing loose fruit IDs stable.
public static class FruitSelection
{
    private static readonly MeadowChoice[] Choices =
    [
        MeadowChoice.Strawberry, MeadowChoice.Blueberry, MeadowChoice.Raspberry, MeadowChoice.Blackberry,
        MeadowChoice.RedCurrant, MeadowChoice.Gooseberry, MeadowChoice.Mandarin, MeadowChoice.Lemon,
        MeadowChoice.Kiwi, MeadowChoice.Peach, MeadowChoice.Pineapple, MeadowChoice.Banana,
        MeadowChoice.Seat1, MeadowChoice.Pear
    ];

    public static bool Loose(MeadowChoice choice) => choice is >= MeadowChoice.Loose1 and <= MeadowChoice.Loose14;
    public static MeadowChoice For(FruitKind kind) => Choices[(int)kind];
    public static FruitKind Kind(MeadowChoice choice)
    {
        if (choice is >= MeadowChoice.Seat1 and <= MeadowChoice.Seat3) return FruitKind.Apple;
        int i = Array.IndexOf(Choices, choice);
        return i >= 0 ? (FruitKind)i : throw new ArgumentOutOfRangeException(nameof(choice));
    }
}
