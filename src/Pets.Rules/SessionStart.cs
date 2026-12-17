namespace Pets.Rules;

public enum Mood { Curious }

public readonly record struct SessionStart(int Day, int Stage, Mood Mood)
{
    public static SessionStart New() => new(7, 3, Mood.Curious);
}
