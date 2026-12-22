using System;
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
    internal bool Valid { get; }

    public ArtworkCatalog(ImmutableArray<Guid> originals)
    {
        Originals = originals;
        if (originals.IsDefault) return;
        var seen = new HashSet<Guid>();
        foreach (var id in originals)
            if (id == Guid.Empty || !seen.Add(id)) return;
        Valid = true;
    }

    public PublishResult Publish(Guid draftId, FinishChoice choice)
    {
        if (choice is FinishChoice.Continue or FinishChoice.Leave) return new(this,null,false);
        if (!Valid || draftId == Guid.Empty || choice is not (FinishChoice.Book or FinishChoice.House))
            throw new ArgumentException("Cannot publish an invalid draft or choice.");
        var catalog = Originals.Contains(draftId) ? this : new ArtworkCatalog(Originals.Add(draftId));
        return new(catalog,draftId,choice == FinishChoice.House);
    }

    public bool Equals(ArtworkCatalog? other) => ReferenceEquals(this,other) ||
        other != null && Originals.AsSpan().SequenceEqual(other.Originals.AsSpan());

    public override int GetHashCode() => Originals.AsSpan().Length;
}
