using Pets.Storage;
using Pets.Rules;

namespace Pets.Checks;

internal static class ArtStoreTests
{
    static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    public static void ArtRecovery()
    {
        var root = Directory.CreateTempSubdirectory("PetsArt-");
        try
        {
            var art = new ArtStore(root.FullName);
            Guid id = Guid.NewGuid();
            var pixels = new byte[DraftHistory.Width * DraftHistory.Height];
            pixels[0] = 3;
            Check(art.Put(id, pixels)==WriteResult.Success, "publish both");
            var first = art.Read(id);
            Check(first.Image!.SequenceEqual(pixels) && first.Preview!.Length < pixels.Length, "full and preview");
            pixels[1] = 6;
            Check(art.Put(id,pixels)==WriteResult.Conflict, "original immutable");
            File.Delete(art.PathFor(id,"original"));
            Check(art.Put(id,pixels)==WriteResult.Conflict && art.Read(id).Image!.SequenceEqual(first.Image!),
                "a conflicting retry cannot shadow the surviving reserve");
            File.WriteAllBytes(art.PathFor(id,"preview"), [8,2]);
            Check(art.Read(id).Preview!.SequenceEqual(first.Preview!), "rebuild broken preview");
            File.WriteAllBytes(art.PathFor(id,"original"), [1]);
            Check(art.Read(id).Image!.SequenceEqual(first.Image!), "recover from independent bytes");
            File.WriteAllBytes(art.PathFor(id,"original"), [2]);
            File.WriteAllBytes(art.PathFor(id,"reserve"), [4]);
            var missing = art.Read(id);
            Check(missing.Id==id && missing.Unavailable && missing.Image==null && missing.Preview==null, "keep slot");
            Check(art.Put(id,pixels)!=WriteResult.Success && art.Put(Guid.NewGuid(),pixels)==WriteResult.Success,
                "no replacement after loss, other artwork writable");
            Check(art.Unavailable, "report missing original to an adult");
            var orphaned = WorldStore.Open(root.FullName);
            using (orphaned.Store)
                Check(orphaned.Status == LoadStatus.Invalid && orphaned.Store == null,
                    "artwork without a world cannot start a new profile");
            DraftCopies(Directory.CreateDirectory(Path.Combine(root.FullName,"drafts")).FullName);
            EarlierWorld(Directory.CreateDirectory(Path.Combine(root.FullName,"earlier")).FullName);
        }
        finally { root.Delete(true); }
    }

    private static void EarlierWorld(string root)
    {
        var history = new DraftHistory();
        history.Push(DraftHistoryTests.Dot(0));
        history.Push(DraftHistoryTests.Dot(1));
        history.Undo();
        var saved = history.Capture();
        var world = WorldSnapshot.New(Guid.NewGuid()) with { Revision=1, Draft=new(saved.Id,false) };
        var day = new DateOnly(2026,12,22);
        using (var store = WorldStore.Open(root).Store!)
        {
            Check(store.CommitDraft(world,saved,day)==WriteResult.Success,"before clearing");
            history.ClearConfirmed();
            var clear = history.Capture();
            var empty = world with { Revision=2, Draft=new(clear.Id,false) };
            Check(store.Commit(empty,day,(stage,_) =>
            {
                if (stage==WriteStage.BeforePublish) throw new IOException("Test interruption");
            },clear)==WriteResult.Failed, "interrupted after staging both files");
            Check(WorldStore.Read(Path.Combine(root,WorldStore.FileName)).State==world, "prior reference intact");
            Check(store.CommitDraft(empty,clear,day)==WriteResult.Success,"retry publishes clear");
        }
        // Lose only the latest world revision. Its predecessor still owns its exact canvas.
        File.WriteAllText(Path.Combine(root,WorldStore.FileName),"broken");
        var daily = Directory.GetFiles(root,"daily-2-*.json",SearchOption.AllDirectories).Single();
        File.WriteAllText(daily,"broken");
        var restored = WorldStore.Open(root);
        using var owner = restored.Store;
        Check(restored.Recovered && restored.State==world && restored.Draft?.Id==saved.Id,"restore previous version");
        var earlier = new DraftHistory(restored.Draft);
        Check(earlier.InkAt(15,400)==Ink.Blue && earlier.InkAt(37,400)==Ink.Sponge &&
            earlier.Redo() && earlier.InkAt(37,400)==Ink.Blue, "old world restores both sides of clear");
    }

    private static void DraftCopies(string root)
    {
        var opened = WorldStore.Open(root);
        Check(opened.Status == LoadStatus.Empty && opened.Store != null, "fresh draft world");
        var world = WorldSnapshot.New(Guid.NewGuid());
        var draft = new DraftHistory();
        draft.Push(DraftHistoryTests.Dot(0));
        draft.Push(DraftHistoryTests.Dot(1));
        draft.Undo();
        var original = draft.Capture();
        world = world with { Revision=1, Draft=new(original.Id, false) };
        var day = new DateOnly(2026, 12, 21);
        var art = new ArtStore(root);
        var file = art.PathFor(original.Id, "draft");
        using (var store = opened.Store!)
        {
            Directory.CreateDirectory(file);
            Check(store.CommitDraft(world,original,day)==WriteResult.Failed &&
                !Directory.EnumerateFiles(Path.GetDirectoryName(file)!,"*.tmp").Any(),"clean temp on failure");
            Directory.Delete(file);
            Check(store.CommitDraft(world,original,day)==WriteResult.Success, "draft before world");
            using (File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read))
                Check(store.CommitDraft(world with {Revision=2},original,day)==WriteResult.Success,"no rewrite");
            draft.ClearConfirmed();
            var clear = draft.Capture();
            for (int i=3;i<9;i++)
                Check(store.CommitDraft(world with {Revision=i,Draft=new(clear.Id,false)},clear,day.AddDays(1))==
                    WriteResult.Success, "rotate without losing old daily");
            var recovered = new DraftHistory(art.ReadDraft(original.Id)!);
            Check(recovered.InkAt(15,400)==Ink.Blue && recovered.Redo() && recovered.InkAt(37,400)==Ink.Blue,
                "old daily keeps undo position and redo");
            Check(!new DraftHistory(art.ReadDraft(clear.Id)!).Undo(), "current empty");
            for (int i=9; i<=11; i++)
                Check(store.CommitDraft(world with {Revision=i,Draft=new(clear.Id,false)}, clear, day.AddDays(i))==
                    WriteResult.Success, "expire original daily");
            Check(!File.Exists(file) && !File.Exists(art.PathFor(original.Id,"backup")),"retire expired draft only");
            File.WriteAllBytes(art.PathFor(clear.Id,"draft"), [1]);
            File.WriteAllBytes(art.PathFor(clear.Id,"backup"), [1]);
        }
        var result = WorldStore.Open(root);
        using var again = result.Store!;
        Check(result.Status==LoadStatus.Success && result.State!.Revision==11 && result.ArtUnavailable, "world usable");
        Check(again.Commit(result.State! with { Revision=12 })==WriteResult.Success, "continue after damage");
        draft.Push(DraftHistoryTests.Dot(4));
        var next = draft.Capture();
        for (int i=13; i<=20; i++)
            Check(again.CommitDraft(world with {Revision=i,Draft=new(next.Id,false)},next,day.AddDays(i+30))==
                WriteResult.Success, "new draft after damage");
        Check(File.Exists(art.PathFor(result.State!.Draft!.Id,"draft")), "preserve damaged files for recovery");
    }
}
