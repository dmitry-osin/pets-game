using Pets.Rules;
using Pets.Storage;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class PublicationTests
{
    private static WorldSnapshot Open(Sandbox box)
    {
        var result = WorldStore.Open(box.Root);
        using var owner = result.Store;
        Check(result.Status == LoadStatus.Success && result.State?.Life != null, "Missing generation");
        return result.State!;
    }

    public static void InvalidIdentity()
    {
        using var box = new Sandbox();
        var original = box.Seed();
        var first = Open(box);
        var life = first.Life!;
        var page = StoryStore.ForTest(box.Root)!.Read(life.Story, life.FirstPage);
        Check(page is { Opening: StoryEvent.FirstMeeting } && page.Drawings.SequenceEqual(original.Catalog.Originals),
            "Opening or originals lost");
        Check(life.Narration == NarrationMode.Moderate && life.Speech == original.Audio.Leaf &&
              life.Music == original.Audio.Ambience && first.Audio.Master.Muted, "Sound settings");
        Check(life.Preferences is { Food: FruitKind.Apple, Toy: BallId.Original, FoodDiscovered: false,
              ToyDiscovered: false, ActivityDiscovered: false }, "Imported preferences");
        foreach (var invalid in new[]
        {
            life with { Story = new(Guid.NewGuid(), 1) },
            life with { Story = new(first.ProfileId, 2) },
            life with { NextGeneration = 1 },
            life with { Phase = LifePhase.Waking },
            life with { Phase = LifePhase.EggGift },
            life with { NightsAtImport = 0 },
            life with { Color = LeafColor.Autumn },
            life with { Preferences = life.Preferences with { Activity = (FavoriteActivity)16 } },
            life with { FirstPage = "../world.json" },
            life with { Narration = (NarrationMode)3 }
        })
            Check(!(first with { Life = invalid }).IsValid(), "Accepted crossed/split identity");
        var bad = JsonNode.Parse(WorldCodec.Encode(first))!.AsObject();
        bad["Life"]!["Preferences"]!.AsObject().Remove("Activity");
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(bad), true).Status == ReadStatus.Invalid,
            "Missing field became a default");
        bad.Remove("Life");
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(bad), true).Status == ReadStatus.Invalid,
            "Accepted 23 without a story");
    }

    public static void Failpoints()
    {
        // Three immutable files, then create, write, flush and rename boundary for the primary.
        for (int stop = 1; stop <= 7; stop++)
        {
            using var box = new Sandbox();
            box.Seed();
            var bytes = File.ReadAllBytes(box.Main);
            int point = 0;
            var failure = WorldStore.OpenWithCheckpoint(box.Root, (_, _) =>
            {
                if (++point == stop) throw new IOException("Synthetic disk full", unchecked((int)0x80070070));
            });
            using var unexpected = failure.Store;
            Check(failure.Status == LoadStatus.Denied && unexpected == null && point == stop, $"Ignored cut {stop}");
            Check(File.ReadAllBytes(box.Main).SequenceEqual(bytes), $"Overwrote source at cut {stop}");
            var first = Open(box);
            Check(first.Revision == 72 && Open(box) == first, "Retry was not idempotent");
            var source = Directory.GetFiles(Path.Combine(box.Root, "stories"), "source-*.json").Single();
            Check(File.ReadAllBytes(source).SequenceEqual(bytes), "Wrong retained source");
        }
    }

    public static void Recovery()
    {
        using var box = new Sandbox();
        var old = box.Seed();
        var first = Open(box);
        var art = new ArtStore(box.Root);
        var folder = Path.Combine(box.Root, "stories");
        File.WriteAllText(Directory.GetFiles(folder, "*.page").Single(), "bad");
        File.WriteAllText(art.PathFor(old.Catalog.Originals[0], "original"), "bad");
        File.WriteAllText(art.PathFor(old.Draft!.Id, "draft"), "bad");
        Check(Open(box) == first, "Cannot read independent page, art or draft reserve");
        var current = first;
        using (var store = WorldStore.Open(box.Root).Store!)
        {
            for (int i = 0; i < 8; i++)
            {
                current = current with { Revision = current.Revision + 1, Draft = null };
                Check(store.Commit(current, new DateOnly(2026, 12, 1).AddDays(i)) == WriteResult.Success, "Rotation");
            }
        }
        Check(art.ReadDraft(old.Draft.Id)?.Cursor == 1, "Retired a draft pinned by the source");
        File.WriteAllText(box.Main, "{broken");
        var restored = WorldStore.Open(box.Root);
        using var owner = restored.Store;
        Check(restored.Recovered && restored.State == current, "Recovered a different revision");
    }

    public static void RefuseRollback()
    {
        using var box = new Sandbox();
        box.Seed();
        Open(box);
        var before = File.ReadAllBytes(box.Main);
        var folder = Path.Combine(box.Root, "stories");
        foreach (var file in Directory.GetFiles(folder).Where(p => p.EndsWith(".page") || p.EndsWith(".reserve")))
            File.WriteAllText(file, "bad");
        var result = WorldStore.Open(box.Root);
        using var owner = result.Store;
        Check(result.Status == LoadStatus.Invalid && before.SequenceEqual(File.ReadAllBytes(box.Main)),
            "A broken page must not roll the imported profile back to 0.2");
    }

    public static void StaleSession()
    {
        using var box = new Sandbox();
        var source = box.Seed();
        var first = Open(box);
        var opened = WorldStore.Open(box.Root);
        using var store = opened.Store!;
        Check(WorldStore.Open(box.Root).Status == LoadStatus.Locked, "Lease lost");
        var next = first with { Revision = 73 };
        Check(store.Commit(next) == WriteResult.Success, "First commit");
        Check(store.Commit(first) == WriteResult.Conflict &&
              store.Commit(source with { Revision = 74 }) == WriteResult.Conflict, "Stale writer");
        var life = next.Life!;
        Check(store.Commit(next with { Revision = 74, Life = life with { FirstPage = new string('A',64) } }) ==
              WriteResult.Conflict, "Rebound first page");
        store.Dispose();
        Check(store.Commit(next with { Revision = 74 }) == WriteResult.Closed && Open(box) == next, "Late session");
    }

    public static void ProtectedInput()
    {
        using var box = new Sandbox();
        var old = box.Seed();
        var untouched = File.ReadAllBytes(box.Main);
        using (var busy = File.Open(box.Main, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(WorldStore.Open(box.Root).Status == LoadStatus.Denied, "Denied read became new profile");
        Check(File.ReadAllBytes(box.Main).SequenceEqual(untouched), "Modified inaccessible input");
        var wrong = Path.Combine(box.Root, $"history-{Guid.NewGuid():N}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(wrong);
        File.WriteAllBytes(Path.Combine(wrong, "previous-71.json"), untouched);
        Check(WorldStore.Open(box.Root).Status == LoadStatus.Invalid, "Accepted foreign history directory");
        Check(WorldStore.Read(box.Main).State == old, "Replaced original");
        File.WriteAllText(box.Main, "{\"Version\":24}");
        Check(WorldStore.Open(box.Root).Status == LoadStatus.Unsupported &&
              File.ReadAllText(box.Main) == "{\"Version\":24}", "Replaced future world");
    }

    public static void ExportContract()
    {
        using var box = new Sandbox();
        File.Delete(box.Flag);
        var open = typeof(WorldStore).GetMethod("Open",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var result = (OpenResult)open.Invoke(null, [box.Root])!;
        using var store = result.Store;
        Check(result.Status == LoadStatus.Empty && store != null, "Export storage test is incompatible");
    }

    public static void ForeignRecovery()
    {
        using var box = new Sandbox();
        box.Seed();
        Open(box);
        File.WriteAllText(box.Main, "{broken");
        foreach (string dir in Directory.GetDirectories(box.Root, "history-*"))
            Directory.Move(dir, dir.Replace("history-", "archived-"));
        var other = WorldSnapshot.New(Guid.NewGuid()) with { Revision = 100 };
        var foreign = LifeState.Import(other, new string('A', 64));
        var page = new StoryPage(foreign.Life!.Story, StoryEvent.FirstMeeting, []);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(page);
        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
        File.WriteAllBytes(Path.Combine(box.Root, "stories", key + ".page"), bytes);
        foreign = foreign with { Life = foreign.Life with { FirstPage = key } };
        var directory = Directory.CreateDirectory(Path.Combine(box.Root, $"history-{other.ProfileId:N}-{Guid.NewGuid():N}"));
        File.WriteAllBytes(Path.Combine(directory.FullName, "previous-101.json"), WorldCodec.Encode(foreign));
        var result = WorldStore.Open(box.Root);
        using var store = result.Store;
        Check(result.Status == LoadStatus.Invalid && File.ReadAllText(box.Main) == "{broken", "Foreign story restored");
    }

    public static void MissingPages()
    {
        using var box = new Sandbox();
        box.Seed();
        var state = Open(box);
        using (var store = WorldStore.Open(box.Root).Store!)
            Check(store.Commit(state with { Revision = state.Revision + 1 }) == WriteResult.Success, "Setup revision");
        var before = File.ReadAllBytes(box.Main);
        Directory.Move(Path.Combine(box.Root, "stories"), Path.Combine(box.Parent, "detached"));
        var result = WorldStore.Open(box.Root);
        using var unexpected = result.Store;
        Check(result.Status == LoadStatus.Invalid && File.ReadAllBytes(box.Main).SequenceEqual(before),
            "Lost stories folder rolled back the profile");
    }

    public static void PrepareReserves()
    {
        using var box = new Sandbox();
        var old = box.Seed();
        var art = new ArtStore(box.Root);
        var id = old.Catalog.Originals[0];
        File.Delete(art.PathFor(id, "reserve"));
        File.Delete(art.PathFor(old.Draft!.Id, "backup"));
        var imported = Open(box);
        File.Delete(art.PathFor(id, "original"));
        File.Delete(art.PathFor(old.Draft.Id, "draft"));
        Check(Open(box) == imported && art.ReadDraft(old.Draft.Id)?.Cursor == 1, "Missing independent reserve");
    }

    public static void PartialIdentity()
    {
        using var box = new Sandbox();
        var input = WorldSnapshot.New(Guid.NewGuid());
        var doc = JsonNode.Parse(WorldCodec.Encode(input))!;
        doc["Pet"]!["Day"] = 0;
        var before = JsonSerializer.SerializeToUtf8Bytes(doc);
        File.WriteAllBytes(box.Main, before);
        var other = WorldSnapshot.New(Guid.NewGuid()) with { Revision = 100 };
        var cache = Directory.CreateDirectory(Path.Combine(box.Root, $"history-{other.ProfileId:N}-{Guid.NewGuid():N}"));
        File.WriteAllBytes(Path.Combine(cache.FullName, "previous-100.json"), WorldCodec.Encode(other));
        var result = WorldStore.Open(box.Root);
        using var owner = result.Store;
        Check(result.Status == LoadStatus.Invalid && before.SequenceEqual(File.ReadAllBytes(box.Main)),
            "A damaged primary with readable profile ID acquired another profile");
    }

    public static void QueuedCuts()
    {
        using var box = new Sandbox();
        box.Seed();
        var first = Open(box);
        using var store = WorldStore.Open(box.Root).Store!;
        using var waiting = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        int attempts = 0;
        var queue = new WriteQueue(snapshot => store.Commit(snapshot, (stage, _) =>
        {
            if (stage != WriteStage.BeforePublish || ++attempts != 1) return;
            waiting.Set();
            if (!resume.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
            throw new IOException("Full disk");
        }));
        var second = first with { Revision = first.Revision + 1 };
        var third = first with { Revision = first.Revision + 2 };
        var active = queue.Enqueue(second);
        Check(waiting.Wait(TimeSpan.FromSeconds(5)), "Writer did not reach publication");
        var pending = queue.Enqueue(third);
        Check(queue.Enqueue(second).Result == WriteResult.Conflict, "Replayed stale job");
        resume.Set();
        Check(active.Result == WriteResult.Failed && pending.Result == WriteResult.Failed, "Failed write acknowledged");
        Check(WorldStore.Read(box.Main, true).State == first, "A failed job changed the published revision");
        Check(queue.Retry().Result == WriteResult.Success, "Retry failed");
        store.Dispose();
        Check(Open(box) == third, "Pending revision lost");
    }

    public static void TransitionTable()
    {
        var order = Enum.GetValues<LifePhase>();
        foreach (var from in order)
        foreach (var to in order)
        {
            bool allowed = from switch
            {
                LifePhase.Living => to is LifePhase.Waking or LifePhase.Naming or LifePhase.Cocoon,
                LifePhase.Waking => to == LifePhase.Living,
                LifePhase.Boxes => to is LifePhase.FreeFlight or LifePhase.Gift,
                LifePhase.EggGift => to == LifePhase.Nest,
                _ => (int)to == (int)from + 1
            };
            Check(LifeFlow.Allows(from, to) == allowed, $"Unexpected edge {from} -> {to}");
        }
    }
}
