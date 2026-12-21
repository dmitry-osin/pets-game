using Pets.Rules;
using Pets.Storage;

namespace Pets.Checks;

internal static class WorldHistoryTests
{
    private static readonly DateOnly Start = new(2026, 12, 30);

    private sealed class World : IDisposable
    {
        public readonly string Root = Directory.CreateTempSubdirectory("PetsHistory-").FullName;
        public readonly WorldSnapshot Initial = WorldSnapshot.New(Guid.NewGuid());
        public string Main => Path.Combine(Root, WorldStore.FileName);
        public string[] Files(string pattern) => Directory.GetFiles(Root, pattern, SearchOption.AllDirectories);
        public string[] Backups => [.. Files("previous-*.json"), .. Files("daily-*.json")];
        public WorldSnapshot At(int revision) => Initial with { Revision = revision, DaysLived = revision * 2 };

        public void Populate()
        {
            var opened = WorldStore.Open(Root);
            using var store = opened.Store!;
            for (int i = 1; i <= 8; i++)
                Check(store.Commit(At(i), Start.AddDays((i - 1) / 2)) == WriteResult.Success, $"Save {i} failed.");
        }

        public Dictionary<string, byte[]> Bytes() => Files("*").ToDictionary(p => p, File.ReadAllBytes);

        public void Unchanged(Dictionary<string, byte[]> before)
        {
            var after = Bytes();
            Check(before.Count == after.Count && before.All(p => after.TryGetValue(p.Key, out var bytes) &&
                p.Value.SequenceEqual(bytes)), "Unexpected file change.");
        }

        public void Refused(LoadStatus expected)
        {
            var before = Bytes();
            var result = WorldStore.Open(Root);
            using (result.Store)
                Check(result.Status == expected && result.State == null && result.Store == null && !result.Recovered,
                    $"Expected {expected}, got {result.Status}.");
            Unchanged(before);
        }

        public void Recover(int revision)
        {
            var restored = WorldStore.Open(Root);
            using (restored.Store)
                Check(restored is { Status: LoadStatus.Success, Recovered: true, Store: not null } &&
                    restored.State == At(revision) && Read(Main) == At(revision), "Wrong recovery result.");
            var reopened = WorldStore.Open(Root);
            using (reopened.Store)
                Check(!reopened.Recovered && reopened.State == At(revision), "Recovery replayed or lost.");
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }

    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    private static WorldSnapshot Read(string path) => WorldCodec.Decode(File.ReadAllBytes(path)).State!;

    private static void Revisions(World world, string pattern, params long[] expected)
    {
        var actual = world.Files(pattern).Select(path => Read(path).Revision).Order();
        Check(actual.SequenceEqual(expected), $"Wrong {pattern} revisions: [{string.Join(",", actual)}].");
    }

    public static void FourDates()
    {
        using var world = new World();
        world.Populate();
        Revisions(world, WorldStore.FileName, 8);
        Revisions(world, "previous-*.json", 5, 6, 7);
        Revisions(world, "daily-*.json", 4, 6, 8);
        var opened = WorldStore.Open(world.Root);
        using var store = opened.Store!;
        Check(store.Commit(world.At(9), Start.AddDays(1)) == WriteResult.Success, "Clock rollback failed.");
        Revisions(world, "daily-*.json", 6, 8, 9);
        Check(store.Commit(world.At(10), Start.AddDays(4)) == WriteResult.Success, "Next day failed.");
        Revisions(world, "daily-*.json", 8, 9, 10);
        Revisions(world, "previous-*.json", 7, 8, 9);
    }

    public static void NewestValid()
    {
        using var world = new World();
        world.Populate();
        File.Delete(world.Main);
        Check(world.Backups.Length == 6, "Missing backup set.");
        foreach (var path in world.Backups)
        {
            var state = Read(path);
            if (state.Revision == 8) File.WriteAllText(path, "{");
            if (state.Revision == 7) File.WriteAllBytes(path, WorldCodec.Encode(state with { ProfileId = Guid.NewGuid() }));
        }
        world.Recover(6);

        using var other = new World();
        other.Populate();
        byte[] broken = [1, 2, 3];
        File.WriteAllBytes(other.Main, broken);
        other.Recover(8);
        Check(other.Files("damaged-*").Count(path => File.ReadAllBytes(path).SequenceEqual(broken)) == 1,
            "Damaged primary was not preserved.");
    }

    public static void AllBad()
    {
        using var world = new World();
        world.Populate();
        Check(world.Backups.Length == 6, "Expected six independent files.");
        foreach (var path in world.Backups.Append(world.Main)) File.WriteAllText(path, "{");
        world.Refused(LoadStatus.Invalid);
        File.Delete(world.Main);
        world.Refused(LoadStatus.Invalid);
    }

    public static void RefuseUnsafeRecovery()
    {
        using var world = new World();
        world.Populate();
        File.WriteAllText(world.Main, "{\"Version\":999}");
        world.Refused(LoadStatus.Unsupported);
        File.Delete(world.Main);
        Check(world.Backups.Length > 0, "No backups.");
        var latest = world.Backups.MaxBy(path => Read(path).Revision)!;
        File.WriteAllText(latest, "{\"Version\":999}");
        world.Refused(LoadStatus.Unsupported);
        File.Delete(latest);
        Directory.CreateDirectory(latest);
        world.Refused(LoadStatus.Denied);
    }

    public static void InterruptedRotation()
    {
        using var world = new World();
        world.Populate();
        var before = world.Bytes();
        var opened = WorldStore.Open(world.Root);
        using (var store = opened.Store!)
        {
            var result = store.Commit(world.At(9), Start.AddDays(4), (stage, _) =>
            {
                if (stage == WriteStage.BeforePublish) throw new IOException("Stopped before publication.");
            });
            Check(result == WriteResult.Failed, "Expected a failed commit.");
        }
        world.Unchanged(before);
        File.Delete(world.Main);
        world.Recover(8);
    }

    public static void RetryAfterRecovery()
    {
        using var world = new World();
        world.Populate();
        foreach (var path in world.Backups.Where(path => Read(path).Revision > 6))
            File.WriteAllText(path, "broken");
        File.Delete(world.Main);
        world.Recover(6);
        Check(world.Files("damaged-*").Length == 2, "Broken backup copies were left in the active set.");
        var result = WorldStore.Open(world.Root);
        using (var store = result.Store!)
        {
            Check(store.Commit(world.At(7), Start.AddDays(3)) == WriteResult.Success, "Could not reuse revision 7.");
            Check(store.Commit(world.At(8), Start.AddDays(4)) == WriteResult.Success, "Could not reuse revision 8.");
        }
        Revisions(world, "previous-*.json", 5, 6, 7);
        Revisions(world, "daily-*.json", 6, 7, 8);
        File.Delete(world.Main);
        world.Recover(8);

        using var oldest = new World();
        oldest.Populate();
        foreach (var path in oldest.Backups.Where(path => Read(path).Revision != 4))
            File.WriteAllText(path, "broken");
        File.Delete(oldest.Main);
        oldest.Recover(4);
        using (var store = WorldStore.Open(oldest.Root).Store!)
            Check(store.Commit(oldest.At(5), Start.AddDays(3)) == WriteResult.Success, "Retry from oldest failed.");
        File.Delete(oldest.Main);
        oldest.Recover(5);
    }

    public static void PublicationBoundary()
    {
        using var first = new World();
        using (WorldStore.Open(first.Root).Store)
            new WorldHistory(first.Root).Prepare(null, first.At(1), Start);
        first.Refused(LoadStatus.Invalid);

        using var before = new World();
        before.Populate();
        new WorldHistory(before.Root).Prepare(before.At(8), before.At(9), Start.AddDays(4));
        File.Delete(before.Main);
        before.Recover(8);

        using var after = new World();
        after.Populate();
        new WorldHistory(after.Root).Prepare(after.At(8), after.At(9), Start.AddDays(4));
        WorldStore.Publish(after.Main, after.At(9), true);
        var opened = WorldStore.Open(after.Root);
        using (opened.Store)
            Check(opened.State == after.At(9) && !opened.Recovered, "Lost a committed primary during rotation.");
        Revisions(after, "previous-*.json", 6, 7, 8);
        Revisions(after, "daily-*.json", 6, 8, 9);
        File.Delete(after.Main);
        after.Recover(9);

        using var broken = new World();
        broken.Populate();
        new WorldHistory(broken.Root).Prepare(broken.At(8), broken.At(9), Start.AddDays(4));
        WorldStore.Publish(broken.Main, broken.At(9), true);
        File.WriteAllText(broken.Files("previous-8.json").Single(), "broken");
        var current = WorldStore.Open(broken.Root);
        using (current.Store)
            Check(current.State == broken.At(9) && broken.Files("previous-5.json").Length == 1,
                "A damaged pending copy evicted a valid older one.");

        if (OperatingSystem.IsWindows()) BlockedRotation();
    }

    private static void BlockedRotation()
    {
        using var world = new World();
        world.Populate();
        FileStream? reader = null;
        try
        {
            using var store = WorldStore.Open(world.Root).Store!;
            var result = store.Commit(world.At(9), Start.AddDays(4), (stage, _) =>
            {
                if (stage != WriteStage.BeforePublish) return;
                var daily = world.Files("daily-9-*.json").Single();
                reader = File.Open(daily, FileMode.Open, FileAccess.Read, FileShare.Read);
            });
            Check(result == WriteResult.Success && Read(world.Main) == world.At(9), "Lost the primary on rename failure.");
            Check(Directory.GetDirectories(world.Root, "pending-*").Length == 1, "Rotation did not pause.");
        }
        finally { reader?.Dispose(); }
        using var reopened = WorldStore.Open(world.Root).Store!;
        Check(Directory.GetDirectories(world.Root, "pending-*").Length == 0, "Rotation did not finish on open.");
        Revisions(world, "daily-*.json", 6, 8, 9);
        Revisions(world, "previous-*.json", 6, 7, 8);
    }

    public static void RetryNextDate()
    {
        using var world = new World();
        world.Populate();
        new WorldHistory(world.Root).Prepare(world.At(8), world.At(9), Start.AddDays(4));
        using (var store = WorldStore.Open(world.Root).Store!)
            Check(store.Commit(world.At(9), Start.AddDays(5)) == WriteResult.Success, "Retry failed.");
        using var reopened = WorldStore.Open(world.Root).Store!;
        Revisions(world, "daily-*.json", 6, 8, 9);
        Revisions(world, "previous-*.json", 6, 7, 8);
    }
}
