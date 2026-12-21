using Pets.Rules;
using Pets.Storage;

namespace Pets.Checks;

internal static class WorldStoreTests
{
    private sealed class Sandbox : IDisposable
    {
        public readonly string Root = Directory.CreateTempSubdirectory("PetsChecks-").FullName;
        public string Primary => Path.Combine(Root, WorldStore.FileName);
        public void Dispose() => Directory.Delete(Root, recursive: true);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static WorldStore Open(Sandbox dir, WorldSnapshot? expected = null)
    {
        var result = WorldStore.Open(dir.Root);
        var status = expected == null ? LoadStatus.Empty : LoadStatus.Success;
        if (result.Status == status && result.Store != null && result.State == expected)
            return result.Store;
        result.Store?.Dispose();
        throw new InvalidOperationException($"Expected {status} revision {expected?.Revision}, got {result.Status}.");
    }

    public static void AtomicReplace()
    {
        using var dir = new Sandbox();
        var snapshot = WorldSnapshot.New(Guid.NewGuid());
        WorldSnapshot? previous = null;
        var names = new HashSet<string>();
        for (int revision = 1; revision <= 3; revision++)
        {
            var next = snapshot with { Revision = revision, DaysLived = revision };
            foreach (var stop in Enum.GetValues<WriteStage>())
            {
                bool reached = false;
                using (var store = Open(dir, previous))
                {
                    var result = store.Commit(next, (stage, file) =>
                    {
                        if (stage != stop) return;
                        reached = true;
                        Check(Path.GetDirectoryName(file) == dir.Root && names.Add(file), "Temporary name reused or outside root.");
                        Check(File.Exists(file) && file != dir.Primary, "Missing temporary file.");
                        if (previous != null)
                            Check(WorldCodec.Decode(File.ReadAllBytes(dir.Primary)).State == previous, "Primary changed early.");
                        throw new IOException("Simulated interruption.");
                    });
                    Check(reached && result == WriteResult.Failed, $"Interruption at {stop} was missed.");
                }
                Check(!Directory.EnumerateFiles(dir.Root, "*.tmp").Any(), "Failed write left its temporary file.");
            }

            using (var retry = Open(dir, previous))
                Check(retry.Commit(next) == WriteResult.Success, "Retry failed.");
            previous = next;
        }
        using var final = Open(dir, previous);
        Check(final.Commit(snapshot) == WriteResult.Conflict, "Old revision replaced the newest one.");
        Check(final.Commit(snapshot with { ProfileId = Guid.NewGuid(), Revision = 4 }) == WriteResult.Conflict,
            "Another profile replaced this one.");
        Check(final.Commit(snapshot with { Revision = 4, DaysLived = -1 }) == WriteResult.Invalid, "Invalid state accepted.");
        Check(WorldCodec.Decode(File.ReadAllBytes(dir.Primary)).State == previous, "Last successful revision was lost.");
    }

    public static void TwoWriters()
    {
        using var dir = new Sandbox();
        using (var owner = WorldLease.TryAcquire(dir.Root))
        using (var other = WorldLease.TryAcquire(dir.Root))
            Check(owner != null && other == null, "Two writers acquired the same world.");

        var snapshot = WorldSnapshot.New(Guid.NewGuid());
        using var first = Open(dir);
        var blocked = WorldStore.Open(Path.Combine(dir.Root, "."));
        using (blocked.Store)
            Check(blocked.Status == LoadStatus.Locked && blocked.Store == null, "Locked world granted a store.");
        first.Dispose();
        using var next = Open(dir);
        Check(first.Commit(snapshot) == WriteResult.Closed && next.Commit(snapshot) == WriteResult.Success,
            "A closed store could write or the lock survived disposal.");
    }

    public static void EmptyOrDenied()
    {
        using var dir = new Sandbox();
        var oldTemp = Path.Combine(dir.Root, "world.json.abandoned.tmp");
        var data = WorldCodec.Encode(WorldSnapshot.New(Guid.NewGuid()));
        File.WriteAllBytes(oldTemp, data);
        using (Open(dir)) Check(!File.Exists(dir.Primary), "An abandoned write was published.");

        void Refused(LoadStatus status)
        {
            var result = WorldStore.Open(dir.Root);
            using (result.Store)
                Check(result.Status == status && result.Store == null && result.State == null,
                    $"Expected {status}, got {result.Status}.");
        }

        Directory.CreateDirectory(dir.Primary);
        Refused(LoadStatus.Denied);
        Directory.Delete(dir.Primary);
        File.WriteAllText(dir.Primary, "{");
        Refused(LoadStatus.Invalid);
        Check(File.ReadAllText(dir.Primary) == "{", "Corrupt data changed.");
        const string future = "{\"Version\":999}";
        File.WriteAllText(dir.Primary, future);
        Refused(LoadStatus.Unsupported);
        Check(File.ReadAllText(dir.Primary) == future && data.SequenceEqual(File.ReadAllBytes(oldTemp)),
            "Unsupported or abandoned data changed.");
    }

    public static void VerifyTemporary()
    {
        using var dir = new Sandbox();
        var state = WorldSnapshot.New(Guid.NewGuid());
        using var store = Open(dir);
        foreach (var bad in new[] { new byte[] { 0 }, WorldCodec.Encode(state with { DaysLived = 5 }) })
        {
            bool changed = false;
            var result = store.Commit(state, (stage, path) =>
            {
                if (stage != WriteStage.Flushed) return;
                File.WriteAllBytes(path, bad);
                changed = true;
            });
            Check(changed && result == WriteResult.Failed && !File.Exists(dir.Primary), "Temporary data wasn't verified.");
        }
        Check(store.Commit(state) == WriteResult.Success, "Retry after corruption failed.");
    }

    public static void ConcurrentCommits()
    {
        using var dir = new Sandbox();
        var first = WorldSnapshot.New(Guid.NewGuid()) with { Revision = 1 };
        var latest = first with { Revision = 2 };
        using (var store = Open(dir))
        {
            var a = Task.Run(() => store.Commit(first));
            var b = Task.Run(() => store.Commit(latest));
            Task.WaitAll(a, b);
            Check(a.Result is WriteResult.Success or WriteResult.Conflict && b.Result == WriteResult.Success,
                "Concurrent writes failed.");
        }
        using var reopened = Open(dir, latest);
    }

    public static void PublishFailure()
    {
        if (!OperatingSystem.IsWindows()) return; // Windows sharing modes protect an open file from replacement.
        using var dir = new Sandbox();
        var first = WorldSnapshot.New(Guid.NewGuid()) with { Revision = 1 };
        var next = first with { Revision = 2 };
        using (var store = Open(dir))
        {
            Check(store.Commit(first) == WriteResult.Success, "First commit failed.");
            var before = File.ReadAllBytes(dir.Primary);
            using (File.Open(dir.Primary, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check(store.Commit(next) == WriteResult.Failed, "A reader prevented replacement, but commit succeeded.");
            Check(before.SequenceEqual(File.ReadAllBytes(dir.Primary)), "Failed rename changed the primary.");

            bool attempted = false;
            var result = store.Commit(next, (stage, path) =>
            {
                if (stage != WriteStage.BeforePublish) return;
                attempted = true;
                File.WriteAllBytes(path, [0]);
            });
            Check(attempted && result == WriteResult.Failed && before.SequenceEqual(File.ReadAllBytes(dir.Primary)),
                "The verified file was writable before publication.");
            Check(store.Commit(next) == WriteResult.Success, "Could not retry the same revision.");
        }
        using var reopened = Open(dir, next);
    }
}
