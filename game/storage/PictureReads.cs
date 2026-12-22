using System;
using System.Threading.Tasks;

namespace Pets.Storage;

// One disk reader per viewer. A turn replaces only the waiting request.
// In-flight reads own immutable data and never touch a Godot object.
internal sealed class PictureReads<T>
{
    private sealed record Request(Func<T> Read, TaskCompletionSource<T> Reply);
    private readonly object _gate = new();
    private Request? _waiting;
    private bool _running;

    internal Task<T> Read(Func<T> read)
    {
        var reply = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            _waiting?.Reply.TrySetCanceled();
            _waiting = new(read,reply);
            if (!_running)
            {
                _running = true;
                Task.Run(Drain);
            }
        }
        return reply.Task;
    }

    internal void Clear()
    {
        lock (_gate)
        {
            _waiting?.Reply.TrySetCanceled();
            _waiting = null;
        }
    }

    private void Drain()
    {
        while (true)
        {
            Request request;
            lock (_gate)
            {
                if (_waiting == null)
                {
                    _running = false;
                    return;
                }
                request = _waiting;
                _waiting = null;
            }
            try { request.Reply.SetResult(request.Read()); }
            catch (Exception error) { request.Reply.SetException(error); }
        }
    }
}
