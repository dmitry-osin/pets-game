namespace Pets.Rules;

// Daily care is reset at dawn. The first qualifying day and invitation belong to the story.
public readonly record struct ChangeReadiness(int Day, bool Invited)
{
    public bool Ready => Day >= 10;
    public bool Pending => Ready && !Invited;

    public ChangeReadiness AfterCare(int age, CareDay care) =>
        !Ready && age >= 10 && care.ReadyForBed ? new(age,false) : this;

    public ChangeReadiness Show() => Pending ? this with { Invited = true } : this;

    internal bool Valid(WorldSnapshot state)
    {
        bool both = state.Ate && state.Drank;
        int age = state.Pet.Day;
        if (!Ready) return Day == 0 && !Invited && (age < 10 || age == 10 && !both);
        return Day <= age && (Day < age || both);
    }

    internal bool Follows(ChangeReadiness previous) =>
        (!previous.Ready || previous.Day == Day) && (!previous.Invited || Invited);
}
