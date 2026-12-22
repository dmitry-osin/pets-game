using System;
using System.IO;
using Pets.Rules;

namespace Pets.Storage;

internal enum WriteResult { Failed, Closed, Invalid, Conflict, Success }
internal enum WriteStage { Created, Written, Flushed, BeforePublish }
internal readonly record struct OpenResult(LoadStatus Status, WorldStore? Store = null, WorldSnapshot? State = null,
    bool Recovered = false, DraftSnapshot? Draft = null, bool ArtUnavailable = false);

internal sealed class WorldStore : IDisposable
{
    internal const string FileName = "world.json";
    private readonly object _gate = new();
    private readonly string _primary;
    private readonly WorldHistory _history;
    internal ArtStore Art { get; }
    private WorldLease? _lease;
    private WorldSnapshot? _published;

    private WorldStore(string primary, WorldLease lease, WorldSnapshot? state, WorldHistory history)
    {
        _primary = primary;
        Art = new ArtStore(Path.GetDirectoryName(primary)!);
        _history = history;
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
            var history = new WorldHistory(root);
            var result = history.Recover();
            if (result.Status is not (LoadStatus.Empty or LoadStatus.Success)) return result;

            var store = new WorldStore(primary, lease, result.State, history);
            var link = result.State?.Draft;
            var draft = link == null ? null : store.Art.ReadDraft(link.Id);
            lease = null; // Ownership passes to the store only on a successful open.
            return result with { Store = store, Draft = draft, ArtUnavailable = link != null && draft == null };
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

    internal static OpenResult Read(string path)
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
        => Commit(state, DateOnly.FromDateTime(DateTime.Now), checkpoint);

    internal WriteResult CommitDraft(WorldSnapshot state, DraftSnapshot? draft, DateOnly? date = null) =>
        Commit(state,date ?? DateOnly.FromDateTime(DateTime.Now),null,draft);

    internal WriteResult Commit(WorldSnapshot state, DateOnly localDate, Action<WriteStage, string>? checkpoint = null,
        DraftSnapshot? draft = null)
    {
        lock (_gate)
        {
            if (_lease == null) return WriteResult.Closed;
            if (!state.IsValid()) return WriteResult.Invalid;
            if (_published != null &&
                (state.ProfileId != _published.ProfileId || state.Revision <= _published.Revision))
                return WriteResult.Conflict;

            try
            {
                var previous = _published?.Catalog ?? ArtworkCatalog.Empty;
                // Heart changes only affect references. Only a new original needs a verified draft.
                if (!state.Catalog.Originals.AsSpan().SequenceEqual(previous.Originals.AsSpan()))
                {
                    if (state.Draft != null || draft == null || _published?.Draft?.Id != draft.Id ||
                        state.Catalog != previous.Publish(draft.Id, FinishChoice.Book).Catalog)
                        return WriteResult.Invalid;
                    // The preceding revision owns the exact canvas. Replay only to its undo cursor.
                    var verified = Art.ReadDraft(draft.Id);
                    if (verified == null) return WriteResult.Failed;
                    if (verified.Cursor != draft.Cursor) return WriteResult.Invalid;
                    var pixels = new DraftHistory(verified).Pixels.ToArray();
                    var result = Art.Put(draft.Id, pixels);
                    if (result != WriteResult.Success) return result;
                }
                if (state.Draft is { } link && _published?.Draft?.Id != link.Id)
                {
                    if (draft == null || draft.Id != link.Id) return WriteResult.Invalid;
                    var result = Art.PutDraft(draft);
                    if (result != WriteResult.Success) return result;
                }
                _history.Prepare(_published, state, localDate);
                Publish(_primary, state, _published != null, checkpoint);
                _published = state;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                _history.Abort();
                return WriteResult.Failed;
            }

            // The primary is committed. A pending rotation can safely finish on the next open.
            _history.Rotate(state.Revision, localDate);
            return WriteResult.Success;
        }
    }

    internal static void Publish(string path, WorldSnapshot state, bool replace,
        Action<WriteStage, string>? checkpoint = null, string? damaged = null)
    {
        string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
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
            if (input.Length != data.Length) throw new IOException("Incomplete world snapshot.");
            input.ReadExactly(data);
            var verified = WorldCodec.Decode(data);
            if (verified.Status != ReadStatus.Success || verified.State != state)
                throw new IOException("Snapshot verification failed.");
            checkpoint?.Invoke(WriteStage.BeforePublish, temporary);

            // One same-directory rename. A first commit must never replace an unexpected primary.
            if (damaged == null) File.Move(temporary, path, overwrite: replace);
            else
            {
                // ReplaceFile on Windows also requests write access to the replacement.
                input.Dispose();
                File.Replace(temporary, path, damaged);
            }
            created = false;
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
