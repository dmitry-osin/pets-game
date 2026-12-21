using System;

namespace Pets.Rules;

// Changed is background progress. Burst marks each movement, stroke or settings edit.
public enum SaveReason { Changed, Burst, Result, Boundary }

public sealed class SaveSchedule
{
    private double _limit = double.PositiveInfinity;
    private double _quiet = double.PositiveInfinity;

    public void Request(SaveReason reason, double now)
    {
        _limit = Math.Min(_limit, now + 30);
        if (reason == SaveReason.Burst) _quiet = now + 1.5;
        if (reason is SaveReason.Result or SaveReason.Boundary) _limit = now;
    }

    public bool Due(double now) => now >= _limit || now >= _quiet;

    // The queue now owns the snapshot, including retries. Later edits start a new interval.
    public void Submitted() => _quiet = _limit = double.PositiveInfinity;
}
