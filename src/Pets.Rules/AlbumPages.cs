using System;

namespace Pets.Rules;

public readonly record struct AlbumState(bool Open, bool Pages, Guid? Anchor)
{
    internal bool Valid(WorldSnapshot state) =>
        (!Open || state.Mode == MeadowMode.Explore && !state.Route.InTransit &&
            state.Draft?.AtEasel != true && !state.Bed.Covered) &&
        (Anchor == null || state.Catalog.Originals.Contains(Anchor.Value));
}

// Only published ids participate. Keep a bookmark on a work rather than a mutable array offset.
public sealed class AlbumPages(ArtworkCatalog catalog)
{
    public int Count => catalog.Originals.Length;
    public int SpreadCount => (Count+3)/4;
    public bool Invitation => Count == 0;

    public int Find(Guid? anchor)
    {
        if (anchor == null) return 0;
        int offset = catalog.Originals.IndexOf(anchor.Value);
        return offset < 0 ? 0 : (Count-1-offset)/4;
    }

    public Guid[] Spread(int index, bool favoritesOnly)
    {
        if (favoritesOnly || index < 0 || index >= SpreadCount) return [];
        int last = Count-1-index*4;
        var entries = new Guid[Math.Min(4,last+1)];
        for (int i=0; i<entries.Length; i++) entries[i] = catalog.Originals[last-i];
        return entries;
    }
}
