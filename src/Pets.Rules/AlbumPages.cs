using System;
using System.Collections.Immutable;

namespace Pets.Rules;

public readonly record struct AlbumState(bool Open, bool Pages, Guid? Anchor,
    bool FavoritesOnly = false, bool Enlarged = false, Guid? OtherAnchor = null)
{
    internal bool Valid(WorldSnapshot state) =>
        (!Open || state.Mode == MeadowMode.Explore && !state.Route.InTransit &&
            state.Draft?.AtEasel != true && !state.Bed.Covered) &&
        (!Enlarged || Open && Pages && Anchor.HasValue) &&
        (!FavoritesOnly || Pages && state.Catalog.Favorites.Length > 0) &&
        (OtherAnchor == null || (FavoritesOnly ? state.Catalog.Originals : state.Catalog.Favorites).Contains(OtherAnchor.Value)) &&
        (Anchor == null || (FavoritesOnly ? state.Catalog.Favorites : state.Catalog.Originals).Contains(Anchor.Value));

    public AlbumState ToggleHeart(ArtworkCatalog catalog, out ArtworkCatalog updated)
    {
        if (!Enlarged || Anchor is not Guid id) throw new InvalidOperationException("No drawing is open.");
        catalog.ToggleFavorite(id,out updated);
        if (!FavoritesOnly) return OtherAnchor == id ? this with { OtherAnchor=null } : this;
        if (updated.Favorites.IsEmpty) return new(true,true,id);
        return this with { Anchor=new AlbumPages(catalog).Move(id,1,true) };
    }
}

// Only published ids participate. Keep a bookmark on a work rather than a mutable array offset.
public sealed class AlbumPages(ArtworkCatalog catalog)
{
    public int Count => catalog.Originals.Length;
    public int SpreadCount => Spreads(false);
    public bool Invitation => Count == 0;
    private ImmutableArray<Guid> Selection(bool favoritesOnly) =>
        favoritesOnly ? catalog.Favorites : catalog.Originals;

    public int Spreads(bool favoritesOnly) => (Selection(favoritesOnly).Length+3)/4;

    public int Find(Guid? anchor, bool favoritesOnly=false)
    {
        if (anchor == null) return 0;
        var ids = Selection(favoritesOnly);
        int offset = ids.IndexOf(anchor.Value);
        return offset < 0 ? 0 : (ids.Length-1-offset)/4;
    }

    public Guid? Move(Guid current, int direction, bool favoritesOnly)
    {
        var ids = Selection(favoritesOnly);
        int i = ids.IndexOf(current);
        if (i < 0) return null;
        return ids[(i-Math.Sign(direction)+ids.Length)%ids.Length];
    }

    public Guid[] Spread(int index, bool favoritesOnly)
    {
        if (index < 0 || index >= Spreads(favoritesOnly)) return [];
        var ids = Selection(favoritesOnly);
        int last = ids.Length-1-index*4;
        var entries = new Guid[Math.Min(4,last+1)];
        for (int i=0; i<entries.Length; i++) entries[i] = ids[last-i];
        return entries;
    }
}
