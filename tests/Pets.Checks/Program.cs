using Pets.Checks;

var checks = new (string Group, Action Run)[]
{
    ("01", SessionStartTests.NewLeaf),
    ("03", PauseTests.FocusBoundary),
    ("03", PauseTests.Locked),
    ("03", PauseTests.ManualSurvivesFocus),
    ("03", PauseTests.DuplicateFocus),
    ("03", PauseTests.SleepWithoutFocusChange),
};

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: Pets.Checks <group|all>");
    return 2;
}

var selected = checks.Where(c => args[0] == "all" || c.Group == args[0]).ToArray();
if (selected.Length == 0)
{
    Console.Error.WriteLine($"No checks for '{args[0]}'.");
    return 2;
}

int failures = 0;
foreach (var (group, run) in selected)
{
    string name = $"{group}/{run.Method.Name}";
    try
    {
        run();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception error)
    {
        Console.Error.WriteLine($"FAIL {name}: {error}");
        failures++;
    }
}

Console.WriteLine($"{selected.Length - failures}/{selected.Length} checks passed");
return failures == 0 ? 0 : 1;
