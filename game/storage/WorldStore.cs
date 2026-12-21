using System;
using System.IO;
using Pets.Rules;

namespace Pets.Storage;

internal enum LoadStatus { Denied, Locked, Invalid, Unsupported, Empty, Success }
internal enum WriteResult { Failed, Closed, Invalid, Conflict, Success }
internal enum WriteStage { Created, Written, Flushed, BeforePublish }
internal readonly record struct OpenResult(LoadStatus Status, WorldStore? Store = null, WorldSnapshot? State = null);

internal sealed class WorldStore : IDisposable
{
    internal const string FileName = "world.json";
    private readonly object _gate = new();
    private readonly string _primary;
    private WorldLease? _lease;
    private WorldSnapshot? _published;

    private WorldStore(string primary, WorldLease lease, WorldSnapshot? state)
    {
        _primary = primary;
        _lease = lease;
        _published = state;
    }

    internal static OpenResult Open(string root)
    {
        WorldLease? lease = null;
        try
        {
            root = Path.GetFullPath(root);
            lease = WorldLease.TryAcquire(root);
            if (lease == null) return new(LoadStatus.Locked);

            var primary = Path.Combine(root, FileName);
            var result = ReadPrimary(primary);
            if (result.Status is not (LoadStatus.Empty or LoadStatus.Success)) return result;

            var store = new WorldStore(primary, lease, result.State);
            lease = null; // Ownership passes to the store only on a successful open.
            return result with { Store = store };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new(LoadStatus.Denied);
        }
        finally
        {
            lease?.Dispose();
        }
    }

    private static OpenResult ReadPrimary(string path)
    {
        try
        {
            var decoded = WorldCodec.Decode(File.ReadAllBytes(path));
            return decoded.Status switch
            {
                ReadStatus.Success => new(LoadStatus.Success, State: decoded.State),
                ReadStatus.Unsupported => new(LoadStatus.Unsupported),
                _ => new(LoadStatus.Invalid)
            };
        }
        catch (FileNotFoundException)
        {
            // File.Exists also returns false for access errors. Only absence means a new world.
            return new(LoadStatus.Empty);
        }
    }

    internal WriteResult Commit(WorldSnapshot state) => Commit(state, null);

    internal WriteResult Commit(WorldSnapshot state, Action<WriteStage, string>? checkpoint)
    {
        lock (_gate)
        {
            if (_lease == null) return WriteResult.Closed;
            if (!state.IsValid()) return WriteResult.Invalid;
            if (_published != null &&
                (state.ProfileId != _published.ProfileId || state.Revision <= _published.Revision))
                return WriteResult.Conflict;

            return Publish(state, checkpoint);
        }
    }

    private WriteResult Publish(WorldSnapshot state, Action<WriteStage, string>? checkpoint)
    {
        string temporary = $"{_primary}.{Guid.NewGuid():N}.tmp";
        bool created = false;
        try
        {
            byte[] data = WorldCodec.Encode(state);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                checkpoint?.Invoke(WriteStage.Created, temporary);
                stream.Write(data);
                checkpoint?.Invoke(WriteStage.Written, temporary);
                stream.Flush(flushToDisk: true);
            }
            checkpoint?.Invoke(WriteStage.Flushed, temporary);

            // Windows must allow the rename while denying writes to the verified file.
            using var input = new FileStream(temporary, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (input.Length != data.Length) return WriteResult.Failed;
            input.ReadExactly(data);
            var verified = WorldCodec.Decode(data);
            if (verified.Status != ReadStatus.Success || verified.State != state) return WriteResult.Failed;
            checkpoint?.Invoke(WriteStage.BeforePublish, temporary);

            // One same-directory rename. A first commit must never replace an unexpected primary.
            File.Move(temporary, _primary, overwrite: _published != null);
            created = false;
            _published = state;
            return WriteResult.Success;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return WriteResult.Failed;
        }
        finally
        {
            if (created) Discard(temporary);
        }
    }

    private static void Discard(string temporary)
    {
        try { File.Delete(temporary); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // An orphaned temporary file is never a candidate on open.
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _lease?.Dispose();
            _lease = null;
        }
    }
}
