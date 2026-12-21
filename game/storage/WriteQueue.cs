using System;
using System.Threading.Tasks;
using Pets.Rules;

namespace Pets.Storage;

// One queue per profile. Only immutable snapshots cross the thread boundary.
internal sealed class WriteQueue(Func<WorldSnapshot, WriteResult> write)
{
    private sealed class Job(WorldSnapshot state)
    {
        internal WorldSnapshot State = state;
        internal TaskCompletionSource<WriteResult> Completion = NewCompletion();

        internal static TaskCompletionSource<WriteResult> NewCompletion() =>
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private readonly object _gate = new();
    private Job? _active, _pending;
    private Guid? _profile;
    private long _latest = -1;
    private bool _failed;

    internal Task<WriteResult> Enqueue(WorldSnapshot state)
    {
        lock (_gate)
        {
            if (!state.IsValid()) return Task.FromResult(WriteResult.Invalid);
            if ((_profile != null && state.ProfileId != _profile) || state.Revision <= _latest)
                return Task.FromResult(WriteResult.Conflict);
            _profile = state.ProfileId;
            _latest = state.Revision;
            if (_active == null)
            {
                _active = new Job(state);
                _ = Task.Run(Drain);
                return _active.Completion.Task;
            }

            // A later snapshot includes the results of every earlier one. All waiters
            // on this slot receive the outcome of publishing the latest snapshot.
            if (_pending == null) _pending = new Job(state);
            else _pending.State = state;
            if (_failed) _pending.Completion.TrySetResult(WriteResult.Failed);
            return _pending.Completion.Task;
        }
    }

    internal Task<WriteResult> Retry()
    {
        lock (_gate)
        {
            if (!_failed || _active == null) return Task.FromResult(WriteResult.Conflict);
            _failed = false;
            _active.Completion = Job.NewCompletion();
            if (_pending != null) _pending.Completion = Job.NewCompletion();
            _ = Task.Run(Drain);
            return (_pending ?? _active).Completion.Task;
        }
    }

    private void Drain()
    {
        while (true)
        {
            Job job;
            lock (_gate) job = _active!;
            WriteResult result;
            try { result = write(job.State); }
            // A fault in the worker must never strand a flush or silently lose a job.
            catch (Exception error)
            {
                System.Diagnostics.Trace.TraceError("Snapshot writer failed: {0}", error.GetType().Name);
                result = WriteResult.Failed;
            }
            lock (_gate)
            {
                job.Completion.SetResult(result);
                if (result != WriteResult.Success)
                {
                    _failed = true;
                    _pending?.Completion.SetResult(result);
                    return;
                }
                _active = _pending;
                _pending = null;
                if (_active == null) return;
            }
        }
    }
}
