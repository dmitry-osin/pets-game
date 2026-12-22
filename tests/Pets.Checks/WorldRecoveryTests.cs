using Pets.Rules;
using Pets.Storage;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class WorldRecoveryTests
{
    private static byte[] Fixture() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "world-02.json"));

    private static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    private sealed class Copy : IDisposable
    {
        internal readonly string Root = Directory.CreateTempSubdirectory("PetsRecovery-").FullName;
        internal string Main => Path.Combine(Root, WorldStore.FileName);
        internal string[] Files(string pattern) => Directory.GetFiles(Root, pattern, SearchOption.AllDirectories);
        public void Dispose() => Directory.Delete(Root, true);
    }

    public static void RecoveryMatrix()
    {
        byte[] source = Fixture();
        var migrated = WorldCodec.Decode(source);
        Check(migrated.Status == ReadStatus.Success, "Old world is unreadable.");
        var state = migrated.State!;
        Check(state.Version == WorldSnapshot.CurrentVersion && state.Skills == default &&
            state.Revision == 71 && state.Cup.Portions == 2 && state.Basket.Outside.Single().Remaining == 3 &&
            state.Catalog.Originals.Length == 2 && state.Draft != null, "Incomplete migration.");
        Check(WorldCodec.Decode(WorldCodec.Encode(state)).State == state, "Second decode changed the world.");
        using var copy = new Copy();
        Seed(copy);
        Twice(copy, state, false);
        Check(File.ReadAllBytes(copy.Main).SequenceEqual(source), "Opening rewrote an older version.");
    }

    private static WorldSnapshot Seed(Copy copy)
    {
        var bytes = Fixture();
        var state = WorldCodec.Decode(bytes).State!;
        var art = new ArtStore(copy.Root);
        var history = new DraftHistory();
        history.Push(DraftHistoryTests.Dot(0));
        history.Push(DraftHistoryTests.Dot(1));
        history.Undo();
        var draft = history.Capture() with { Id = state.Draft!.Id };
        Check(art.PutDraft(draft) == WriteResult.Success, "Draft pair.");
        foreach (var id in state.Catalog.Originals)
        {
            var pixels = new byte[DraftHistory.Width * DraftHistory.Height];
            pixels[0] = id.ToByteArray()[15];
            Check(art.Put(id, pixels) == WriteResult.Success, "Original pair.");
        }
        File.WriteAllBytes(copy.Main, bytes);
        return state;
    }

    private static void Twice(Copy copy, WorldSnapshot expected, bool recovered)
    {
        for (int i = 0; i < 2; i++)
        {
            var opened = WorldStore.Open(copy.Root);
            using var store = opened.Store;
            Check(opened.Status == LoadStatus.Success && opened.State == expected &&
                opened.Recovered == (i == 0 && recovered), $"Wrong world on open {i}.");
            Check(opened.Draft?.Id == expected.Draft!.Id && !opened.ArtUnavailable, "Missing draft.");
            var canvas = new DraftHistory(opened.Draft!);
            Check(canvas.InkAt(15,400) == Ink.Blue && canvas.InkAt(37,400) == Ink.Sponge &&
                canvas.Redo() && canvas.InkAt(37,400) == Ink.Blue, "Undo cursor changed.");
            foreach (var id in expected.Catalog.Originals)
                Check(store!.Art.Read(id).Image?[0] == id.ToByteArray()[15], "Artwork changed.");
        }
    }

    private static readonly DateOnly First = new(2026, 12, 29);

    public static void FullHistory()
    {
        foreach (bool missing in new[] { true, false })
        {
            using var copy = new Copy();
            var state = Seed(copy);
            using (var store = WorldStore.Open(copy.Root).Store!)
            {
                for (int i = 0; i < 8; i++)
                {
                    var next = state with { Revision = 72+i, DaysLived = 5+i, Cup = new(i%4+1,null) };
                    Check(store.Commit(next, First.AddDays(i/2)) == WriteResult.Success, "History write.");
                }
            }
            Check(copy.Files("daily-*.json").Length == 3 && copy.Files("previous-*.json").Length == 3,
                "Rotation across New Year.");
            if (missing) File.Delete(copy.Main);
            else
            {
                File.WriteAllText(copy.Main, "broken");
                File.WriteAllText(copy.Files("daily-79-*.json").Single(), "broken");
            }
            var expected = state with { Revision = missing ? 79 : 78, DaysLived = missing ? 12 : 11,
                Cup = new(missing ? 4 : 3,null) };
            Twice(copy, expected, true);
            Check(copy.Files("damaged-*.json").Length == (missing ? 0 : 2), "Preserve damaged files.");
        }
    }

    public static void FailedPublication()
    {
        using var copy = new Copy();
        var state = Seed(copy);
        var next = state with { Revision = 72, Cup = new(3,null), Fatigue = 550 };
        foreach (var boundary in Enum.GetValues<WriteStage>())
        {
            using (var owner = WorldStore.Open(copy.Root).Store!)
            {
                Check(WorldStore.Open(copy.Root).Status == LoadStatus.Locked, "Second writer.");
                Check(owner.Commit(next, First, (step, _) =>
                {
                    if (step == boundary) throw new IOException("Synthetic interruption.");
                }) == WriteResult.Failed, $"Ignored {boundary}.");
            }
            Twice(copy,state,false);
        }
        using (var store = WorldStore.Open(copy.Root).Store!)
        {
            Check(store.Commit(next,First) == WriteResult.Success, "Retry failed.");
            Check(store.Commit(state,First) == WriteResult.Conflict, "Late write won.");
        }
        Twice(copy,next,false);
    }

    private static void Refused(Copy copy, LoadStatus status)
    {
        var before = copy.Files("*").ToDictionary(p => p, File.ReadAllBytes);
        for (int i = 0; i < 2; i++)
        {
            var result = WorldStore.Open(copy.Root);
            using var writer = result.Store;
            Check(result.Status == status && writer == null && result.State == null,
                $"Expected refusal {status}, got {result.Status}.");
            Check(copy.Files("*").Length == before.Count &&
                before.All(pair => File.ReadAllBytes(pair.Key).SequenceEqual(pair.Value)), "Refusal changed data.");
        }
    }

    public static void RefuseReplacement()
    {
        using var copy = new Copy();
        var state = Seed(copy);
        using (var store = WorldStore.Open(copy.Root).Store!)
            Check(store.Commit(state with { Revision = 72 }, First) == WriteResult.Success, "Setup.");
        var future = JsonNode.Parse(Fixture())!;
        future["Version"] = WorldSnapshot.CurrentVersion + 1;
        File.WriteAllText(copy.Main, future.ToJsonString());
        Refused(copy, LoadStatus.Unsupported);
        foreach (var file in copy.Files("*.json")) File.WriteAllText(file, "{");
        Refused(copy, LoadStatus.Invalid);
        File.Delete(copy.Main);
        Directory.CreateDirectory(copy.Main);
        Refused(copy, LoadStatus.Denied);
    }

    public static void MissingIndex()
    {
        using var copy = new Copy();
        Seed(copy);
        using (WorldStore.Open(copy.Root).Store) { }
        File.Delete(copy.Main);
        Refused(copy, LoadStatus.Invalid);

        using var archived = new Copy();
        using (WorldStore.Open(archived.Root).Store) { }
        File.WriteAllText(Path.Combine(archived.Root, "damaged-00000000000000000000000000000001.json"), "{");
        Refused(archived, LoadStatus.Invalid);
    }

    public static void IndependentArtwork()
    {
        using var copy = new Copy();
        var state = Seed(copy);
        var art = new ArtStore(copy.Root);
        var first = state.Catalog.Originals[0];
        var second = state.Catalog.Originals[1];
        var original = File.ReadAllBytes(art.PathFor(first,"original"));
        File.Delete(art.PathFor(first,"reserve"));
        Twice(copy, state, false);
        Check(File.ReadAllBytes(art.PathFor(first,"original")).SequenceEqual(original), "Original rewritten.");
        var preview = art.Read(second).Preview!;
        File.WriteAllText(art.PathFor(second,"preview"), "broken");
        Check(art.Read(second).Preview!.SequenceEqual(preview), "Preview not rebuilt.");
        File.WriteAllText(art.PathFor(second,"original"), "broken");
        var next = state with { Revision = state.Revision + 1 };
        using (var owner = WorldStore.Open(copy.Root).Store!)
            Check(owner.Commit(next, First) == WriteResult.Success, "Unrelated changes blocked.");
        Twice(copy, next, false);
        File.WriteAllText(art.PathFor(second,"reserve"), "broken");
        var opened = WorldStore.Open(copy.Root);
        var work = next.Catalog.Publish(next.Draft!.Id,FinishChoice.Book).Catalog;
        var added = next with { Revision = next.Revision + 1, Catalog = work, Draft = null };
        using (var store = opened.Store!)
        {
            Check(opened.State == next && store.Art.Read(second).Unavailable &&
                !store.Art.Read(first).Unavailable && store.Art.Unavailable, "One lost drawing affected the book.");
            Check(store.CommitDraft(added,opened.Draft,First) == WriteResult.Success, "New publication blocked.");
        }
        var saved = WorldStore.Open(copy.Root);
        using var reader = saved.Store;
        Check(saved.State == added && saved.State.Pictures == state.Pictures &&
            reader!.Art.Read(second).Unavailable && !reader.Art.Read(next.Draft.Id).Unavailable,
            "Lost frame, missing artwork slot or new publication.");
    }
}
