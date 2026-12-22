using System;

namespace Pets.Rules;

// A visit belongs to one live world. A replacement or a turn supersedes the
// previous request even when both trips point at the same room.
public sealed class VisitGeneration
{
    public long Current { get; private set; }

    public void Request(long trip)
    {
        if (trip <= 0) throw new ArgumentOutOfRangeException(nameof(trip));
        Current = trip;
    }

    public bool Accepts(long trip) => trip > 0 && trip == Current;
    public void Clear() => Current = 0;
}
