using Pets.Rules;
using Pets.Storage;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class PublishTests
{
    private static void Check(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    private static WorldSnapshot Studio(DraftSnapshot draft)
    {
        var route = new WorldRoute();
        route.Confirm(new(Location.Studio), TravelSource.Map);
        route.Arrive(out _);
        return WorldSnapshot.New(Guid.NewGuid()) with
        {
            Revision = 1, Route = route.State, Mode = MeadowMode.Explore, HouseSeen = true,
            Draft = new(draft.Id,true)
        };
    }

    public static void PublishOnce()
    {
        var dir = Directory.CreateTempSubdirectory("PetsPublish-");
        try { Publish(dir.FullName); }
        finally { dir.Delete(true); }
    }

    private static void Publish(string root)
    {
        var h = new DraftHistory();
        h.Push(DraftHistoryTests.Dot(0));
        h.Push(DraftHistoryTests.Dot(1));
        h.Undo();
        var draft = h.Capture();
        var state = Studio(draft);
        var day = new DateOnly(2026,12,22);
        var old = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        old["Version"] = 16;
        old.Remove("Catalog");
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(old)).State==state,"retain v16 draft");

        Check(!(state with { Catalog = new ArtworkCatalog([Guid.Empty]) }).IsValid(),"invalid id");
        Check(!(state with { Catalog = new ArtworkCatalog([draft.Id]) }).IsValid(),"working id is not an original");
        var other = Guid.NewGuid();
        Check(!(state with { Catalog = new ArtworkCatalog([other,other]) }).IsValid(),"no duplicate ids");
        var publish = state.Catalog.Publish(draft.Id,FinishChoice.Book);
        var after = state with { Revision=2, Catalog=publish.Catalog, Draft=null };
        Check(publish.Original==draft.Id && !publish.Place && after.Catalog.Originals.Length==1,"one work");
        var retry = after.Catalog.Publish(draft.Id,FinishChoice.Book);
        Check(retry==publish,"repeat idempotent");
        using (var store = WorldStore.Open(root).Store!)
        {
            Check(store.CommitDraft(state,draft,day)==WriteResult.Success,"save draft");
            Check(store.Commit(after,day)==WriteResult.Invalid,"reject missing pixels");
            Check(store.CommitDraft(after,draft with {Cursor=0},day)==WriteResult.Invalid,
                "same id cannot replace the saved undo position");
            var status = store.Commit(after,day,(stage,_) =>
            {
                if (stage == WriteStage.BeforePublish) throw new IOException("Disk full before index", unchecked((int)0x80070070));
            },draft);
            Check(status==WriteResult.Failed && store.Art.Read(draft.Id).Image is { } pixels &&
                pixels.AsSpan().SequenceEqual(h.Pixels),"verified bytes reflect undo cursor before index");
        }
        var interrupted = WorldStore.Open(root);
        using (var store = interrupted.Store!)
        {
            var restored = new DraftHistory(interrupted.Draft);
            Check(interrupted.State==state && restored.Redo(), "draft survives missing index");
            Check(store.CommitDraft(after,interrupted.Draft,day)==WriteResult.Success,"retry publishes");
        }
        var reopened = WorldStore.Open(root);
        using var next = reopened.Store!;
        Check(reopened.State==after && reopened.Draft==null && reopened.State!.Catalog.Originals.Length==1,
            "restart after publication");
        Check(Directory.GetFiles(root,"*.original",SearchOption.AllDirectories).Length==1 &&
            Directory.GetFiles(root,"*.reserve",SearchOption.AllDirectories).Length==1,"no duplicate images");
        var blank = new DraftHistory();
        blank.Push(DraftHistoryTests.Dot(0));
        var fresh = blank.Capture();
        var home = after.Catalog.Publish(fresh.Id,FinishChoice.House);
        Check(home.Place && home.Original==fresh.Id && fresh.Id!=draft.Id,"placement uses new id");
        var working = after with { Revision=3, Draft=new(fresh.Id,true) };
        Check(next.CommitDraft(working,fresh,day)==WriteResult.Success,"next canvas");
        Check(next.CommitDraft(working with { Revision=4, Catalog=home.Catalog, Draft=null },fresh,day)==
            WriteResult.Success && home.Catalog.Originals.Length==2,"same picture on another canvas");
        Check(next.Commit(after with { Revision=5 })!=WriteResult.Success,"cannot drop a work");
    }

    public static void CancelClear()
    {
        var h = new DraftHistory();
        h.Push(DraftHistoryTests.Dot(0));
        h.Undo();
        var saved = h.Capture();
        var state = Studio(saved);
        foreach (var choice in new[] {FinishChoice.Continue,FinishChoice.Leave})
        {
            var result = state.Catalog.Publish(saved.Id,choice);
            Check(result.Original==null && result.Catalog==state.Catalog && !result.Place,"no publication");
        }
        var left = state with { Draft=new(saved.Id,false) };
        Check(WorldCodec.Decode(WorldCodec.Encode(left)).State==left && h.Capture()==saved && h.Redo(),
            "leave with history");
    }
}
