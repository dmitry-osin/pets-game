using Pets.Rules;
using Pets.Storage;

namespace Pets.Checks;

internal static class SaveScheduleTests
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static WriteResult Finish(Task<WriteResult> write) =>
        write.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();

    public static void Burst()
    {
        var schedule = new SaveSchedule();
        schedule.Request(SaveReason.Burst, 0);
        Check(!schedule.Due(1.49) && schedule.Due(1.50), "Expected a 1.5 s delay.");
        schedule.Request(SaveReason.Burst, 2);
        schedule.Request(SaveReason.Burst, 3);
        schedule.Request(SaveReason.Changed, 4);
        Check(!schedule.Due(4.49) && schedule.Due(4.5), "Only another movement should restart the delay.");
    }

    public static void Dirty()
    {
        var schedule = new SaveSchedule();
        Check(!schedule.Due(99), "Clean world triggered a write.");
        schedule.Request(SaveReason.Changed, 100);
        for (int i = 101; i <= 129; i++) schedule.Request(SaveReason.Changed, i);
        Check(!schedule.Due(129.99) && schedule.Due(130), "Periodic write missed the first change.");
        schedule.Submitted();
        Check(!schedule.Due(200), "No changes after capture.");
        for (int i = 200; i <= 230; i++) schedule.Request(SaveReason.Burst, i);
        Check(schedule.Due(230), "A continuous gesture starved the periodic write.");
    }

    public static void Immediate()
    {
        var schedule = new SaveSchedule();
        foreach (var reason in new[] { SaveReason.Result, SaveReason.Boundary })
        {
            schedule.Request(reason, 10);
            schedule.Request(SaveReason.Burst, 10);
            Check(schedule.Due(10), $"{reason} was delayed by a movement.");
            schedule.Submitted();
            Check(!schedule.Due(40), "Stale timer after an immediate write.");
        }
    }

    public static void SaveOrder()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var state = WorldSnapshot.New(Guid.NewGuid());
        var writes = new System.Collections.Concurrent.ConcurrentQueue<long>();
        var queue = new WriteQueue(snapshot =>
        {
            writes.Enqueue(snapshot.Revision);
            if (snapshot.Revision == 11)
            {
                started.Set();
                if (!release.Wait(TimeSpan.FromSeconds(5))) return WriteResult.Failed;
            }
            return WriteResult.Success;
        });
        var first = queue.Enqueue(state with { Revision = 11 });
        Task<WriteResult> old, latest;
        try
        {
            Check(started.Wait(TimeSpan.FromSeconds(3)), "Writer did not start.");
            old = queue.Enqueue(state with { Revision = 12 });
            latest = queue.Enqueue(state with { Revision = 13 });
            Check(!first.IsCompleted && !old.IsCompleted && !latest.IsCompleted, "Acknowledged before publication.");
        }
        finally { release.Set(); }
        Check(Finish(latest) == WriteResult.Success && Finish(old) == WriteResult.Success &&
            Finish(first) == WriteResult.Success, "Waiters did not observe publication.");
        Check(Finish(queue.Enqueue(state with { Revision = 12 })) == WriteResult.Conflict,
            "An older snapshot was accepted after revision 13.");
        Check(writes.SequenceEqual([11L, 13L]), "Only pending snapshots may be merged.");
    }

    public static void Retry()
    {
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Revision = 8, Drank = true };
        var writes = new List<WorldSnapshot>();
        var queue = new WriteQueue(snapshot =>
        {
            writes.Add(snapshot);
            if (writes.Count == 1) throw new IOException("Simulated disk full");
            return writes.Count == 2 ? WriteResult.Failed : WriteResult.Success;
        });
        Check(Finish(queue.Enqueue(state)) == WriteResult.Failed, "Missing disk error.");
        Check(Finish(queue.Retry()) == WriteResult.Failed, "Retry ignored a second failure.");
        Check(Finish(queue.Retry()) == WriteResult.Success, "Could not retry the same snapshot.");
        Check(writes.Count == 3 && writes.All(x => x == state), "Retry changed the pending result.");
    }

    public static void WorkerFailure()
    {
        int attempts = 0;
        var queue = new WriteQueue(_ => ++attempts == 1
            ? throw new InvalidOperationException("Unexpected writer error") : WriteResult.Success);
        var job = queue.Enqueue(WorldSnapshot.New(Guid.NewGuid()));
        Check(Finish(job) == WriteResult.Failed, "An unexpected writer error must unblock the caller.");
        Check(Finish(queue.Retry()) == WriteResult.Success, "Worker could not restart.");
    }

    public static void RetryWithNewerResult()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Revision = 1, Ate = true };
        var next = state with { Revision = 2, Drank = true };
        var writes = new List<WorldSnapshot>();
        var queue = new WriteQueue(snapshot =>
        {
            writes.Add(snapshot);
            if (writes.Count > 1) return WriteResult.Success;
            started.Set();
            release.Wait(TimeSpan.FromSeconds(5));
            return WriteResult.Failed;
        });
        var first = queue.Enqueue(state);
        Check(started.Wait(TimeSpan.FromSeconds(3)), "No active write.");
        var second = queue.Enqueue(next);
        release.Set();
        Check(Finish(first) == WriteResult.Failed && Finish(second) == WriteResult.Failed &&
            writes.Count == 1, "The queue ran past a failure.");
        Check(Finish(queue.Retry()) == WriteResult.Success && writes.SequenceEqual([state, state, next]),
            "Retry must include the later sip after publishing the failed bite.");
    }
}
