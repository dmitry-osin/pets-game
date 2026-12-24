using System;

namespace Pets.Rules;

public enum PetName { None, Leaf, Spark, Dew }

public static class PetNames
{
    public static string Caption(PetName name) => name switch
    {
        PetName.None => "Гусеничка",
        PetName.Leaf => "Листочек",
        PetName.Spark => "Искорка",
        PetName.Dew => "Росинка",
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    public static bool CanNameButterfly(PetName current) => current == PetName.None;
    public static bool OfferBeforeCocoon(PetName current, bool offered) => !offered && current == PetName.None;

    public static PetName Confirm(StoryId owner, StoryId target, PetName current, PetName choice, bool butterfly) =>
        owner == target && choice != PetName.None && Enum.IsDefined(choice) &&
        (!butterfly || CanNameButterfly(current)) ? choice : current;
}
