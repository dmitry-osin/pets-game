using System;
using System.IO;
using System.Security.Cryptography;
using Pets.Rules;

namespace Pets.Storage;

internal readonly record struct ArtReadResult(Guid Id, byte[]? Image = null, byte[]? Preview = null)
{
    internal bool Unavailable => Image == null;
}

// Each profile owns a directory. Only verified, independent files can publish a new id.
// Full pictures are 1440x800 palette indices (including bare paper), never previews.
internal sealed class ArtStore(string root)
{
    private const int Pixels = DraftHistory.Width * DraftHistory.Height;
    private readonly string _folder = Path.Combine(root, "art");
    internal string PathFor(Guid id, string kind) => Path.Combine(_folder, $"{id:N}.{kind}");

    internal WriteResult Put(Guid id, byte[] image)
    {
        if (id == Guid.Empty || !ValidPixels(image, Pixels)) return WriteResult.Invalid;
        return PutPair(id, image, "original", "reserve");
    }

    private volatile bool _unavailable;
    internal bool Unavailable => _unavailable;

    internal ArtReadResult Read(Guid id)
    {
        var image = Load(id,"original",Pixels) ?? Load(id,"reserve",Pixels);
        if (image == null)
        {
            _unavailable = true;
            return new(id);
        }
        var preview = Load(id, "preview", Pixels / 25);
        if (preview == null)
        {
            preview = new byte[Pixels / 25];
            for (int y=0; y<DraftHistory.Height/5; y++)
            for (int x=0; x<DraftHistory.Width/5; x++)
                preview[y*(DraftHistory.Width/5)+x] = image[(y*5+2)*DraftHistory.Width+x*5+2];
            try { Write(id,"preview",preview,true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A failed cache update does not make an original unavailable.
            }
        }
        return new(id,image,preview);
    }

    internal WriteResult PutDraft(DraftSnapshot draft)
    {
        var bytes = DraftCodec.Encode(draft);
        if (draft.Id == Guid.Empty || DraftCodec.Decode(draft.Id,bytes) == null) return WriteResult.Invalid;
        return PutPair(draft.Id,bytes,"draft","backup");
    }

    internal void RetireDraft(Guid id)
    {
        // Leave damaged or incomplete versions in place for adult recovery.
        if (Load(id,"draft",0) is not { } primary || Load(id,"backup",0) is not { } reserve ||
            !primary.AsSpan().SequenceEqual(reserve)) return;
        File.Delete(PathFor(id,"draft"));
        File.Delete(PathFor(id,"backup"));
    }

    internal DraftSnapshot? ReadDraft(Guid id)
    {
        foreach (var kind in new[] { "draft", "backup" })
            if (Load(id,kind,0) is { } data && DraftCodec.Decode(id,data) is { } result) return result;
        return null;
    }

    private WriteResult PutPair(Guid id, byte[] data, string first, string second)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            // Validate every surviving copy before creating a missing sibling.
            var kinds = new[] { first, second };
            foreach (var kind in kinds)
            {
                if (!File.Exists(PathFor(id,kind))) continue;
                var existing = Load(id,kind,0);
                if (existing == null) return WriteResult.Failed;
                if (!existing.AsSpan().SequenceEqual(data)) return WriteResult.Conflict;
            }
            foreach (var kind in kinds)
            {
                if (File.Exists(PathFor(id,kind))) continue;
                Write(id,kind,data,false);
                if (Load(id,kind,0) is not { } read || !read.AsSpan().SequenceEqual(data))
                    return WriteResult.Failed;
            }
            return WriteResult.Success;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return WriteResult.Failed;
        }
    }

    private static bool ValidPixels(byte[] data, int length) =>
        data.Length == length && !data.AsSpan().ContainsAnyExceptInRange((byte)0,(byte)Ink.Sponge);

    // Header identifies the exact revision and payload type, even if two files are swapped.
    private static string Header(Guid id,string kind) => $"PetsArt/1/{id:N}/{kind}";

    // Migration requires two independent verified files. Complete a missing pair
    // without modifying the surviving file. Never overwrite an unreadable sibling.
    internal bool PrepareMigration(WorldSnapshot state)
    {
        foreach (var id in state.Catalog.Originals)
        {
            var bytes = Load(id, "original", Pixels, true) ?? Load(id, "reserve", Pixels, true);
            if (bytes == null || Put(id, bytes) != WriteResult.Success) return false;
        }
        if (state.Draft is not { } link) return true;
        var draft = Load(link.Id, "draft", 0, true) ?? Load(link.Id, "backup", 0, true);
        return draft != null && DraftCodec.Decode(link.Id, draft) != null &&
            PutPair(link.Id, draft, "draft", "backup") == WriteResult.Success;
    }

    // Do not generate previews while evaluating a recovery candidate. A sharing or
    // permission error must block recovery, not make an older revision look newer.
    internal bool CanRestore(WorldSnapshot state)
    {
        foreach (var id in state.Catalog.Originals)
            if (Load(id, "original", Pixels, true) == null && Load(id, "reserve", Pixels, true) == null)
                return false;
        if (state.Draft is not { } link) return true;
        foreach (var kind in new[] { "draft", "backup" })
            if (Load(link.Id, kind, 0, true) is { } data && DraftCodec.Decode(link.Id, data) != null)
                return true;
        return false;
    }

    private byte[]? Load(Guid id, string kind, int pixels, bool strict = false)
    {
        try
        {
            using var stream = File.OpenRead(PathFor(id,kind));
            using var reader = new BinaryReader(stream);
            if (stream.Length is < 40 or > DraftCodec.MaxBytes + 1024 ||
                reader.ReadString() != Header(id,kind)) return null;
            var expected = reader.ReadBytes(32);
            var data = reader.ReadBytes((int)(stream.Length-stream.Position));
            if (data.Length==0 || !SHA256.HashData(data).AsSpan().SequenceEqual(expected)) return null;
            return pixels==0 || ValidPixels(data,pixels) ? data : null;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or
            EndOfStreamException or FormatException || !strict && (e is IOException or UnauthorizedAccessException))
        {
            return null;
        }
    }

    private void Write(Guid id, string kind, byte[] data, bool replace)
    {
        var path = PathFor(id,kind);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        bool owned = false;
        try
        {
            using (var stream = new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                owned = true;
                using var writer = new BinaryWriter(stream);
                writer.Write(Header(id,kind));
                writer.Write(SHA256.HashData(data));
                writer.Write(data);
                stream.Flush(true);
            }
            File.Move(temporary,path,replace);
            owned = false;
        }
        finally
        {
            if (owned) File.Delete(temporary);
        }
    }
}
