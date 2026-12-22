using Pets.Rules;

namespace Pets.Checks;

internal static class VisitGenerationTests
{
    public static void LatestSpread()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var reads = new Pets.Storage.PictureReads<int>();
        var first = reads.Read(() => { started.Set(); release.Wait(3000); return 1; });
        if (!started.Wait(3000)) throw new TimeoutException("Reader did not start.");
        var second = reads.Read(() => 2);
        var latest = reads.Read(() => 3);
        if (!second.IsCanceled || latest.IsCompleted)
            throw new InvalidOperationException("Keep only the latest waiting page.");
        release.Set();
        if (!latest.Wait(3000) || latest.Result != 3 || !first.IsCompleted)
            throw new InvalidOperationException("Latest page was lost.");
    }

    public static void LateArrival()
    {
        var requests = new VisitGeneration();
        var visits = new List<Location>();
        void Finish(long trip, Location target)
        {
            if (requests.Accepts(trip)) visits.Add(target);
        }

        requests.Request(41);
        requests.Request(42);
        Finish(42, Location.Orchard);
        Finish(41, Location.Kitchen);
        if (!visits.SequenceEqual([Location.Orchard]))
            throw new InvalidOperationException("Only B can become active.");
        requests.Clear();
        if (requests.Accepts(42) || requests.Accepts(0))
            throw new InvalidOperationException("An expired ticket cannot bind a view.");
    }
}
