namespace Pets.Rules;

public enum Mood { Curious }

public readonly record struct SessionStart(int Day, int Stage, Mood Mood)
{
    public static SessionStart New() => AtAge(7);
    public static SessionStart AtAge(int day) =>
        new(day, day switch { <= 2 => 1, <= 5 => 2, <= 8 => 3, _ => 4 }, Mood.Curious);
}
