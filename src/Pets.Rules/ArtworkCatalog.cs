using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Pets.Rules;

public enum FinishChoice { Book, House, Continue, Leave }
public readonly record struct PublishResult(ArtworkCatalog Catalog, Guid? Original, bool Place);

// Oldest first. A frozen draft version is the idempotency key, not an image hash.
public sealed record ArtworkCatalog
{
    public static ArtworkCatalog Empty { get; } = new([]);
    [System.Text.Json.Serialization.JsonInclude]
    public ImmutableArray<Guid> Originals { get; private init; }
    [System.Text.Json.Serialization.JsonInclude]
    public ImmutableArray<Guid> Favorites { get; private init; }
    internal bool Valid { get; }

    public ArtworkCatalog(ImmutableArray<Guid> originals) : this(originals,[]) { }

    [System.Text.Json.Serialization.JsonConstructor]
    public ArtworkCatalog(ImmutableArray<Guid> originals, ImmutableArray<Guid> favorites)
    {
        Originals = originals;
        Favorites = favorites;
        if (originals.IsDefault || favorites.IsDefault) return;
        var seen = new HashSet<Guid>();
        foreach (var id in originals)
            if (id == Guid.Empty || !seen.Add(id)) return;
        // Favorites must be a subsequence in the same chronological order.
        int index = 0;
        foreach (var id in originals)
            if (index < favorites.Length && favorites[index] == id) index++;
        Valid = index == favorites.Length;
    }

    // Never mutate a catalog that an asynchronous save may still be writing.
    public bool ToggleFavorite(Guid id, out ArtworkCatalog updated)
    {
        if (!Valid || !Originals.Contains(id)) throw new ArgumentException("Unknown drawing.",nameof(id));
        var selected = new HashSet<Guid>(Favorites);
        bool added = selected.Add(id);
        if (!added) selected.Remove(id);
        updated = this with { Favorites = [..Originals.Where(selected.Contains)] };
        return added;
    }

    public PublishResult Publish(Guid draftId, FinishChoice choice)
    {
        if (choice is FinishChoice.Continue or FinishChoice.Leave) return new(this,null,false);
        if (!Valid || draftId == Guid.Empty || choice is not (FinishChoice.Book or FinishChoice.House))
            throw new ArgumentException("Cannot publish an invalid draft or choice.");
        var catalog = Originals.Contains(draftId) ? this : new ArtworkCatalog(Originals.Add(draftId),Favorites);
        return new(catalog,draftId,choice == FinishChoice.House);
    }

    public bool Equals(ArtworkCatalog? other) => ReferenceEquals(this,other) ||
        other != null && Originals.AsSpan().SequenceEqual(other.Originals.AsSpan()) &&
        Favorites.AsSpan().SequenceEqual(other.Favorites.AsSpan());

    public override int GetHashCode() => HashCode.Combine(Originals.AsSpan().Length,Favorites.AsSpan().Length);
}
