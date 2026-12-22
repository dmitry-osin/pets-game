using Pets.Rules;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class AlbumTests
{
    private static void Check(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    public static void FiveWorks()
    {
        var ids = Enumerable.Range(1,1001).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var n in new[] {1,4,5,1001})
        {
            var pages = new AlbumPages(new ArtworkCatalog([..ids.Take(n)]));
            Check(pages.Count==n && pages.SpreadCount==(n+3)/4 && !pages.Invitation,"number of pages");
            var found = Enumerable.Range(0,pages.SpreadCount).SelectMany(i => pages.Spread(i,false));
            Check(found.SequenceEqual(ids.Take(n).Reverse()),"newest first; no empty frames");
            Check(pages.Spread(-1,false).Length==0 && pages.Spread(pages.SpreadCount,false).Length==0,
                "no out of bounds pages");
        }
        var five = new AlbumPages(new ArtworkCatalog([..ids.Take(5)]));
        Check(five.Spread(0,false).SequenceEqual([ids[4],ids[3],ids[2],ids[1]]) &&
            five.Spread(1,false).SequenceEqual([ids[0]]),"two pages with two works each");
    }

    public static void EmptyWithDraft()
    {
        var draft = new DraftHistory();
        draft.Push(DraftHistoryTests.Dot(0));
        var saved = draft.Capture();
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Draft = new(saved.Id,false), Mode=MeadowMode.Explore };
        var book = new AlbumPages(state.Catalog);
        Check(book.Count==0 && book.Invitation && book.Spread(0,false).Length==0,"draft is private");
        var loaded = WorldCodec.Decode(WorldCodec.Encode(state with { Album = new(true,true,null) })).State!;
        Check(loaded.Draft==state.Draft && loaded.Album.Open && loaded.Album.Pages && saved==draft.Capture(),
            "invitation preserves draft");
    }

    public static void RestoreSpread()
    {
        var ids = Enumerable.Range(1,9).Select(_ => Guid.NewGuid()).ToImmutableArray();
        var pages = new AlbumPages(new ArtworkCatalog(ids));
        var at = pages.Spread(1,false);
        var state = WorldSnapshot.New(Guid.NewGuid()) with
        {
            Mode=MeadowMode.Explore, Catalog=new ArtworkCatalog(ids), Album=new(true,true,at[0])
        };
        var saved = WorldCodec.Decode(WorldCodec.Encode(state)).State!;
        var book = new AlbumPages(saved.Catalog);
        Check(saved==state && book.Spread(book.Find(saved.Album.Anchor),false).SequenceEqual(at),"same spread");
        Check(!book.Invitation && !book.Spread(0,true).Any(),"empty filter is not empty book");
        Check(!(state with {Album=new(true,true,Guid.NewGuid())}).IsValid(),"orphan bookmark");
        var v17 = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        v17.Remove("Album");
        v17["Version"] = 17;
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(v17)).State==state with { Album=default },
            "upgrade retains all originals");
    }
}
