using Pets.Rules;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class GalleryTests
{
    private static void Check(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    public static void Wrap()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
        var catalog = new ArtworkCatalog([a,b,c]);
        var pages = new AlbumPages(catalog);
        Check(pages.Move(c,-1,false)==a && pages.Move(a,1,false)==c,"both ends wrap");
        Check(pages.Move(c,1,false)==b && pages.Move(b,-1,false)==c,"newest first");
        Check(pages.Move(a,1,true)==null && pages.Move(Guid.Empty,1,false)==null,"no phantom ids");
        Check(catalog.ToggleFavorite(c,out var first),"add favorite");
        Check(first.ToggleFavorite(a,out var both),"second favorite");
        var selected = new AlbumPages(both);
        Check(selected.Spread(0,true).SequenceEqual([c,a]) && selected.Move(c,1,true)==a &&
            selected.Move(a,1,true)==c && selected.Move(c,-1,true)==a,"order by drawing, skip others");
        Check(!selected.Spread(1,true).Any() && !pages.Spread(0,true).Any(),"previous snapshot untouched");
        var single = new AlbumPages(new ArtworkCatalog([a]));
        Check(single.Move(a,1,false)==a && single.Move(a,-1,false)==a &&
            new AlbumPages(first).Move(c,1,true)==c,"single stays in place");
    }

    public static void LastHeart()
    {
        var ids = Enumerable.Range(0,5).Select(_ => Guid.NewGuid()).ToArray();
        var catalog = new ArtworkCatalog([..ids]);
        catalog.ToggleFavorite(ids[0],out var first);
        var selection = new AlbumState(true,true,ids[0],true,true);
        var returned = selection.ToggleHeart(first,out var none);
        Check(returned==new AlbumState(true,true,ids[0]) && none==catalog &&
            new AlbumPages(none).Find(returned.Anchor)==1,"last heart lands on general spread");
        first.ToggleFavorite(ids[4],out var both);
        var next = selection.ToggleHeart(both,out var remaining);
        Check(next==selection with { Anchor=ids[4] } && remaining.Favorites.SequenceEqual([ids[4]]),
            "stay in remaining selection");
        var general = selection with { FavoritesOnly=false };
        Check(general.ToggleHeart(first,out var removed)==general && removed==catalog,"stay enlarged in general gallery");
    }

    public static void Bookmark()
    {
        var ids = Enumerable.Range(0,8).Select(_ => Guid.NewGuid()).ToArray();
        var catalog = new ArtworkCatalog([..ids]);
        catalog.ToggleFavorite(ids[4],out var first);
        var added = first.Publish(Guid.NewGuid(),FinishChoice.Book).Catalog;
        Check(new AlbumPages(added).Find(ids[4])==1 && added.Favorites.SequenceEqual([ids[4]]),
            "insertion preserves bookmark and favorites");
        var state = WorldSnapshot.New(Guid.NewGuid()) with
        {
            Mode=MeadowMode.Explore, Catalog=added, Album=new(true,true,ids[4],true,true)
        };
        Check(WorldCodec.Decode(WorldCodec.Encode(state)).State==state,"resume enlarged favorite");
        Check(!(state with {Album=state.Album with { Anchor=ids[2] }}).IsValid(),"wrong selection");
        Check(!(state with {Catalog=new ArtworkCatalog([..ids],[ids[4],ids[4]])}).IsValid(),"duplicate heart");
        Check(!(state with {Catalog=new ArtworkCatalog([..ids],[Guid.NewGuid()])}).IsValid(),"missing original");
        var old = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        old["Version"]=18;
        old["Catalog"]!.AsObject().Remove("Favorites");
        old["Album"]!.AsObject().Remove("FavoritesOnly");
        old["Album"]!.AsObject().Remove("Enlarged");
        old["Album"]!.AsObject().Remove("OtherAnchor");
        var upgraded = WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(old)).State;
        Check(upgraded==state with { Catalog=new(added.Originals),Album=new(true,true,ids[4]) },
            "v18 keeps the original position");
    }
}
