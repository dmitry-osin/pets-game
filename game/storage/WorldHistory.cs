using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Pets.Rules;

namespace Pets.Storage;

// Each successful publication adds an immutable pair. Directory and file names are
// the index, so a torn rewrite of a shared catalogue cannot hide the older copies.
internal sealed class WorldHistory(string root, StoryStore? stories = null)
{
    private sealed record Copy(string Path, long Revision, DateOnly? Day);
    private sealed record Batch(string Directory, Guid Profile, long Revision, DateOnly Day);

    private readonly string _primary = Path.Combine(root, WorldStore.FileName);
    private readonly HashSet<string> _rejected = [];
    private Batch? _writing;
    private Batch? _committed;
    private bool _hasGeneration;

    private string Pending(Guid profile) => Path.Combine(root, $"pending-{profile:N}");

    private static string Daily(Batch batch) => Path.Combine(batch.Directory,
        FormattableString.Invariant($"daily-{batch.Revision}-{batch.Day:yyyyMMdd}.json"));

    internal void Prepare(WorldSnapshot? previous, WorldSnapshot next, DateOnly date)
    {
        if (_committed != null) FinishRotation();

        // Only one intent per profile. An interrupted attempt cannot be mistaken for
        // a retry of the same revision on a different day.
        var batch = new Batch(Pending(next.ProfileId), next.ProfileId, next.Revision, date);
        if (Directory.Exists(batch.Directory)) DiscardPending(batch.Directory);
        Directory.CreateDirectory(batch.Directory);
        _writing = batch;
        if (previous != null)
        {
            string file = FormattableString.Invariant($"previous-{previous.Revision}.json");
            WorldStore.Publish(Path.Combine(batch.Directory, file), previous, false);
        }
        WorldStore.Publish(Daily(batch), next, false);
    }

    internal void Abort()
    {
        if (_writing == null) return;
        var folder = _writing.Directory;
        _writing = null;
        try { DiscardPending(folder); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Unpublished directories are excluded from recovery.
        }
    }

    private static void DiscardPending(string folder)
    {
        foreach (var pattern in new[] { "previous-*.json", "daily-*.json", "*.json.*.tmp" })
            foreach (var path in Directory.EnumerateFiles(folder, pattern))
                File.Delete(path);
        Directory.Delete(folder);
    }

    internal void Rotate(long revision, DateOnly localDate)
    {
        var batch = _writing ?? throw new InvalidOperationException("No prepared history.");
        if (batch.Revision != revision || batch.Day != localDate)
            throw new InvalidOperationException("History belongs to another commit.");
        _writing = null;
        _committed = batch;
        try { FinishRotation(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The old set remains available if Windows delays the directory rename.
        }
    }

    private void FinishRotation()
    {
        var batch = _committed!;
        Directory.Move(batch.Directory, Path.Combine(root, $"history-{batch.Profile:N}-{Guid.NewGuid():N}"));
        _committed = null;
        Prune(batch.Profile);
    }

    private static IEnumerable<Copy> CopiesIn(string folder)
    {
        foreach (var path in Directory.EnumerateFileSystemEntries(folder, "*.json"))
        {
            var parts = Path.GetFileNameWithoutExtension(path).Split('-');
            if (parts.Length < 2 || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture,
                    out long revision)) continue;
            if (parts[0] == "previous" && parts.Length == 2)
                yield return new(path, revision, null);
            if (parts[0] == "daily" && parts.Length == 3 &&
                DateOnly.TryParseExact(parts[2], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None,
                    out var day))
                yield return new(path, revision, day);
        }
    }

    private IEnumerable<Copy> Copies(Guid profile) =>
        Directory.EnumerateDirectories(root, $"history-{profile:N}-*").SelectMany(CopiesIn);

    private void Prune(Guid profile)
    {
        var expired = new HashSet<Guid>();
        var days = new HashSet<DateOnly>();
        var revisions = new HashSet<long>();
        foreach (var copy in Copies(profile).OrderByDescending(c => c.Revision))
        {
            if (_rejected.Contains(copy.Path)) continue;
            // Order by commit, never by file timestamp or the direction of the wall clock.
            bool keep = copy.Day is DateOnly date
                ? days.Count < 3 && days.Add(date)
                : revisions.Count < 3 && revisions.Add(copy.Revision);
            if (keep) continue;
            if (Directory.Exists(Path.Combine(root,"art")) &&
                WorldStore.Read(copy.Path, stories != null).State?.Draft is { } draft) expired.Add(draft.Id);
            File.Delete(copy.Path);
            RemoveEmptyFolder(copy.Path);
        }
        if (expired.Count != 0) RetireDrafts(profile,expired);
    }

    private void RetireDrafts(Guid profile, HashSet<Guid> expired)
    {
        // Only versions known to belong to retired copies can be released. Never
        // infer ownership from orphan files or prune through an unreadable index.
        foreach (var path in Copies(profile).Select(c => c.Path).Prepend(_primary))
        {
            if (WorldStore.Read(path, stories != null).State is not { } state || state.ProfileId != profile) return;
            if (state.Draft != null) expired.Remove(state.Draft.Id);
            if (expired.Count == 0) return;
        }
        Guid? sourceProfile = profile;
        if (stories != null && !stories.CheckSources(ref sourceProfile, expired)) return;
        var art = new ArtStore(root);
        foreach (var id in expired) art.RetireDraft(id);
    }

    private static void RemoveEmptyFolder(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }

    private string ArchivePath() => Path.Combine(root, $"damaged-{Guid.NewGuid():N}.json");

    private void ArchiveRejected()
    {
        foreach (string path in _rejected)
        {
            try
            {
                File.Move(path, ArchivePath());
                RemoveEmptyFolder(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Preserve an inaccessible file in place, outside the count of usable copies.
            }
        }
    }

    private OpenResult Read(string path)
    {
        var result = WorldStore.Read(path, stories != null);
        _hasGeneration |= result.State?.Life != null;
        if (stories != null && result.State is { } state && !stories.Complete(state))
            return new(LoadStatus.Invalid);
        return result;
    }

    internal OpenResult Recover()
    {
        var primary = Read(_primary);
        if (primary.Status == LoadStatus.Unsupported) return primary;
        Guid? profile = primary.State?.ProfileId;
        if (stories != null && (primary.Status is LoadStatus.Invalid or LoadStatus.Empty))
        {
            if (primary.Status == LoadStatus.Invalid) profile = StoryStore.ReadIdentity(_primary);
            if (!stories.CheckSources(ref profile)) return new(LoadStatus.Invalid);
        }
        foreach (var folder in Directory.EnumerateDirectories(root, "history-*"))
        {
            var fields = Path.GetFileName(folder).Split('-');
            if (fields.Length != 3 || !Guid.TryParseExact(fields[1], "N", out var id) ||
                !Guid.TryParseExact(fields[2], "N", out _) || (profile != null && id != profile))
                return new(LoadStatus.Invalid);
            profile = id;
        }

        if (profile == null)
        {
            // A missing index must not turn a child's surviving work into a new profile.
            if (Directory.Exists(Path.Combine(root, "stories")) ||
                Directory.EnumerateDirectories(root, "pending-*").Any() ||
                Directory.EnumerateFiles(root, "damaged-*.json").Any() ||
                Directory.EnumerateDirectories(root, "art").Any(folder =>
                    Directory.EnumerateFileSystemEntries(folder).Any()))
                return new(LoadStatus.Invalid);
            return primary;
        }

        WorldSnapshot? best = null;
        bool indexed = false;
        foreach (var copy in Copies(profile.Value))
        {
            var candidate = Read(copy.Path);
            if (candidate.Status == LoadStatus.Unsupported) return candidate;
            if (candidate.State is not { } state || state.ProfileId != profile || state.Revision != copy.Revision)
            {
                _rejected.Add(copy.Path);
                continue;
            }
            if (copy.Day.HasValue && state == primary.State) indexed = true;
            if (best == null || state.Revision > best.Revision) best = state;
        }

        if (primary.State != null)
        {
            if (!indexed) _committed = PendingRotation(primary.State);
            if (_committed != null) FinishRotation();
            else Prune(primary.State.ProfileId);
            return primary;
        }
        // A pre-import copy cannot replace a broken story. Its missing pages and
        // later progress cannot be reconstructed by running the import again.
        if (best == null || best.Life == null && (_hasGeneration || Directory.Exists(Path.Combine(root, "stories"))))
            return new(LoadStatus.Invalid);

        string? damaged = primary.Status == LoadStatus.Invalid ? ArchivePath() : null;
        WorldStore.Publish(_primary, best, false, damaged: damaged);
        ArchiveRejected();
        return new(LoadStatus.Success, State: best, Recovered: true);
    }

    private Batch? PendingRotation(WorldSnapshot current)
    {
        var folder = Pending(current.ProfileId);
        if (!Directory.Exists(folder)) return null;

        // The daily snapshot must match the published primary. Check its companion
        // independently before allowing it to displace a known good previous revision.
        DateOnly? date = null;
        foreach (var copy in CopiesIn(folder))
        {
            var candidate = Read(copy.Path).State;
            if (candidate == null || candidate.ProfileId != current.ProfileId || candidate.Revision != copy.Revision)
                return null;
            if (copy.Day.HasValue)
            {
                if (date.HasValue || candidate != current) return null;
                date = copy.Day;
            }
            else if (candidate.Revision >= current.Revision) return null;
        }
        return date.HasValue ? new(folder, current.ProfileId, current.Revision, date.Value) : null;
    }
}
