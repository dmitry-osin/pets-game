using System.Reflection;
using System.Security.Cryptography;
using Pets.Rules;

namespace ReleaseChecks;

internal static class Program
{
    static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    static void Main(string[] args)
    {
        var data = Path.GetFullPath(args.Single());
        var rules = typeof(Pantry).Assembly.Location;
        Check(SHA256.HashData(File.ReadAllBytes(rules)).SequenceEqual(
            SHA256.HashData(File.ReadAllBytes(Path.Combine(data, "Pets.Rules.dll")))), "Rules mismatch");
        CheckLimits();
        var game = Assembly.LoadFrom(Path.Combine(data, "Pets.dll"));
        var store = game.GetType("Pets.Storage.WorldStore", true)!;
        CheckHistory(store, Path.Combine(AppContext.BaseDirectory, "world"));
    }

    static void CheckLimits()
    {
        int[] limits = [3, 6, 3, 8, 14, 6];
        FruitUse[] protections = [FruitUse.Selected, FruitUse.Carried, FruitUse.AtMouth, FruitUse.InAction];
        foreach (var place in Enum.GetValues<Location>())
        {
            int limit = limits[(int)place];
            Check(Pantry.Limit(place) == limit, $"Limit in {place}");
            foreach (var use in protections)
            {
                var pantry = new Pantry();
                var held = pantry.Harvest(FruitKind.Apple, place);
                pantry.Protect(held, use);
                var bitten = pantry.Harvest(FruitKind.Pear, place);
                Check(pantry.Bite(bitten) > 0, "Pear must have another bite");
                for (int i = 2; i < limit; i++) pantry.Harvest(FruitKind.Apple, place);
                Check(pantry.Outside.Count == limit && pantry.Count(FruitKind.Pear) == 0, "Premature return");
                var extra = pantry.Harvest(FruitKind.Apple, place);
                Check(pantry.Outside.Count == limit && pantry.Outside[0].Id == held &&
                    pantry.Outside[0].Use == use && pantry.Outside[^1].Id == extra &&
                    pantry.Outside.All(f => f.Id != bitten) && pantry.Count(FruitKind.Pear) == 1,
                    $"{place} did not return the oldest free fruit with {use}");
                Check(pantry.Return(extra) && pantry.Reserve(FruitKind.Pear), "Cannot retrieve pear");
                var whole = pantry.Take(FruitKind.Pear, place);
                Check(pantry.Outside.Single(f => f.Id == whole).Remaining == FruitCatalog.Get(FruitKind.Pear).Bites
                    && pantry.Count(FruitKind.Pear) == 0, "Returned pear was not whole");
                foreach (var fruit in pantry.Outside.ToArray()) pantry.Protect(fruit.Id, use);
                var protectedFruit = pantry.Outside.ToArray();
                Check(pantry.Harvest(FruitKind.Pear, place) == Guid.Empty &&
                    pantry.Outside.SequenceEqual(protectedFruit) && pantry.Count(FruitKind.Pear) == 1,
                    $"Busy {place} displaced {use}");
            }
            Console.WriteLine($"PASS T17 {place} limit={limit} protected={protections.Length} all-busy");
        }
    }

    // The exported store already takes a local date and a write checkpoint.
    // Bind only these internal test seams, without replacing the game assembly.
    const BindingFlags Internal = BindingFlags.NonPublic | BindingFlags.Instance;

    static void CheckHistory(Type store, string directory)
    {
        Check(!Directory.Exists(directory), "Use a fresh output directory");
        var open = store.GetMethod("Open", BindingFlags.Static | BindingFlags.NonPublic)!;
        var commit = store.GetMethods(Internal).Single(m => m.Name == "Commit" &&
            m.GetParameters().Length == 4 && m.GetParameters()[1].ParameterType == typeof(DateOnly));
        var result = open.Invoke(null, [directory])!;
        using var owner = (IDisposable)result.GetType().GetProperty("Store")!.GetValue(result)!;
        var day = new DateOnly(2026, 12, 29);
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore };
        string Write(WorldSnapshot next, DateOnly date, Delegate? fault = null) =>
            commit.Invoke(owner, [next, date, fault, null])!.ToString()!;

        for (int i = 0; i < 8; i++)
        {
            state = state with { Revision = i+1, DaysLived = i, Cup = new(i%4+1, null) };
            Check(Write(state, day.AddDays(i/2)) == "Success", $"Commit {i+1}");
            Check(Directory.GetFiles(directory, "daily-*.json", SearchOption.AllDirectories).Length ==
                Math.Min(3, 1+i/2), "Daily copies must follow calendar dates");
        }
        CheckFiles(directory);
        var callback = commit.GetParameters()[2].ParameterType;
        var stage = callback.GenericTypeArguments[0];
        var onStage = typeof(Program).GetMethod(nameof(Interrupt), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(stage).CreateDelegate(callback);
        foreach (var name in new[] { "Created", "Written", "Flushed", "BeforePublish" })
        {
            boundary = name;
            reached = false;
            Check(Write(state with { Revision = 9 }, day.AddDays(4), onStage) == "Failed" && reached,
                $"Missed interruption at {name}");
            CheckFiles(directory);
        }
        Console.WriteLine("PASS T29 four dates, eight writes, four interruptions, history 1+3+3");
    }

    static string boundary = "";
    static bool reached;

    static void Interrupt<T>(T stage, string file) where T : struct, Enum
    {
        if (stage.ToString() != boundary) return;
        reached = true;
        throw new IOException("Test interruption at " + boundary);
    }

    static void CheckFiles(string directory)
    {
        string[] names = ["world.json", "previous-5.json", "previous-6.json", "previous-7.json",
            "daily-4-20261230.json", "daily-6-20261231.json", "daily-8-20270101.json"];
        var files = Directory.GetFiles(directory, "*.json", SearchOption.AllDirectories);
        Check(files.Length == names.Length && names.ToHashSet().SetEquals(files.Select(Path.GetFileName)!),
            "Wrong retained copies");
        foreach (var file in files)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            var expected = name == "world" ? 8 : int.Parse(name.Split('-')[1]);
            var saved = WorldCodec.Decode(File.ReadAllBytes(file)).State;
            Check(saved?.Revision == expected && saved.DaysLived == expected-1, $"Invalid {name}");
        }
    }
}
