using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Pets.Rules;

namespace Pets.Storage;

internal sealed record BirthSnapshot(LeafColor Color, FruitKind Food, BallId Toy, FavoriteActivity Activity,
    MeadowPoint Position, int Day);
internal sealed record StoryPage(StoryId Story, StoryEvent Opening, Guid[] Drawings)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BirthSnapshot? Birth { get; init; }
}

// Immutable pages are addressed by their content. The world is the commit point.
// A failed import can leave a complete but unreferenced file, never a partial page.
internal sealed class StoryStore
{
    private readonly string _folder;
    private readonly ArtStore _art;

    internal StoryStore(string root)
    {
        _folder = Path.Combine(root, "stories");
        _art = new(root);
    }

    internal static StoryStore? ForTest(string root)
    {
        var world = new DirectoryInfo(root);
        if (world.Name != "world" || world.Parent is not { } profile ||
            !File.Exists(Path.Combine(profile.FullName, ".pets-v23"))) return null;
        return StorageRoot.ValidateTestPath(profile.FullName) == null ? null : new StoryStore(root);
    }

    private static string Key(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static StoryPage Opening(LifeState life) =>
        new(life.Story,StoryEvent.Birth,[]) { Birth = new(life.Color,life.Preferences.Food,
            life.Preferences.Toy,life.Preferences.Activity,new(-.46f,.48f),1) };

    internal static string BirthKey(LifeState life) => Key(JsonSerializer.SerializeToUtf8Bytes(Opening(life)));

    internal void PrepareBirth(LifeState life, Action<WriteStage,string>? checkpoint)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(Opening(life));
        if (Key(bytes) != life.FirstPage) throw new IOException("Unexpected birth page.");
        Directory.CreateDirectory(_folder);
        Keep(life.FirstPage + ".page",bytes,checkpoint);
        Keep(life.FirstPage + ".reserve",bytes,checkpoint);
    }

    internal void PrepareEnd(WorldSnapshot previous, Grant entry, Action<WriteStage,string>? checkpoint)
    {
        var data=StoryEnding.From(previous).Encode();
        string key=Key(data);
        if (entry.Ending!=key) throw new IOException("Unexpected story ending.");
        Directory.CreateDirectory(_folder);
        Keep(key + ".ending", data, checkpoint);
        Keep(key + ".backup", data, checkpoint);
    }

    // The verified grant is the compact index. Read a story only when its book opens.
    internal StoryEnding? ReadEnd(Grant entry)
    {
        if (entry.Photo == null) return null;
        if (entry.Ending is not { Length:64 } key || key.AsSpan().ContainsAnyExcept("0123456789ABCDEF".AsSpan())) return null;
        foreach (var suffix in new[] { ".ending", ".backup" })
        {
            try
            {
                var bytes = ReadFile(Path.Combine(_folder, key + suffix));
                if (bytes == null || Key(bytes)!=key) continue;
                var page = JsonSerializer.Deserialize<StoryEnding>(bytes);
                if (page is { FirstPage.Length:64, Change:not null, Preferences:not null } &&
                    (page.Journal==null || page.Journal.Valid(page.Story,entry.Color)) &&
                    page.Story == entry.Offer.Story && page.Gift == entry with { Ending=null } && Enum.IsDefined(page.Name) &&
                    JsonSerializer.SerializeToUtf8Bytes(page).AsSpan().SequenceEqual(bytes) &&
                    Read(page.Story, page.FirstPage) != null) return page;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return null;
    }

    internal StoryVolume? Volume(WorldSnapshot world,long owner)
    {
        var life=world.Life!;
        var current=life.Story.Generation;
        if(owner<=0 || owner>current || owner==current && life.Egg!=null) return null;
        var id=new StoryId(world.ProfileId,owner);
        var grants=life.Rewards?.Grants ?? [];
        var end=owner<current ? ReadEnd(grants[owner-1]) : null;
        if(owner<current && end==null) return null;
        string key=end?.FirstPage ?? life.FirstPage;
        var opening=Read(id,key);
        if(opening==null) return null;
        var color=opening.Birth?.Color ?? LeafColor.Spring;
        var history=owner==current ? life.Journal : end?.Journal;
        var frames=history?.Frames ?? [];
        // Legacy imports have no real birth. A replayable greeting is not a recorded fact.
        if(opening.Opening==StoryEvent.FirstMeeting || !Array.Exists(frames,f=>f.Action==1))
        {
            bool imported=opening.Opening==StoryEvent.FirstMeeting;
            var first=new MemoryFrame(1,new Guid(Convert.FromHexString(key[..32])),0,imported ? 0 : 1,0,
                imported ? 7 : 1,color,new(imported ? Location.Meadow : Location.Grove),
                DayPhase.Morning,0,BranchChoice.None,default,0);
            frames=[first,..frames];
        }
        // Earlier test builds kept the decision IDs but no recording of age or lighting.
        if (end!=null && !Array.Exists(frames,f=>f.Action==52))
        {
            MemoryFrame Milestone(int code,Guid token)=>new(1,token,0,code,0,0,color,new(Location.Grove),
                DayPhase.Day,0,end.Change.Branch,default,0);
            frames=[..frames,Milestone(52,end.Change.Decision),Milestone(54,end.Change.Emergence),
                Milestone(55,end.Change.FirstFlight)];
        }
        if(end!=null && !Array.Exists(frames,f=>f.Action==57) && end.Gift.Photo is {} photo)
            frames=[..frames,new(1,photo.Id,0,57,0,0,color,new(Location.Grove),DayPhase.Day,
                end.Gift.Item,end.Change.Branch,default,0)];
        int last=end?.DrawingEnd ?? world.Catalog.Originals.Length;
        int start=owner==1 ? 0 : ReadEnd(grants[owner-2])?.DrawingEnd ?? last;
        if(start<0 || last<start || last>world.Catalog.Originals.Length) return null;
        var drawings=world.Catalog.Originals.AsSpan(start,last-start).ToArray();
        var name=end?.Name ?? life.Name;
        if(name==PetName.None) name=life.Shelf?.For(owner).LateName ?? PetName.None;
        return new(id,name,color,frames,drawings,end?.Preferences ?? life.Preferences,
            end!=null || life.Phase==LifePhase.StoryEnd,history?.Works);
    }

    internal bool Complete(WorldSnapshot state)
    {
        if (!_art.CanRestore(state)) return false;
        if (state.Life is not { } life) return true;
        if (life.Egg != null) return true;
        var page = Read(life.Story, life.FirstPage);
        if (life.Native) return page?.Opening == StoryEvent.Birth && life.FirstPage == BirthKey(life);
        if (page?.Opening != StoryEvent.FirstMeeting || page.Birth != null) return false;
        return page != null && state.Catalog.Originals.AsSpan().StartsWith(page.Drawings);
    }

    internal StoryPage? Read(StoryId story, string key)
    {
        if (key.Length != 64 || key.AsSpan().ContainsAnyExcept("0123456789ABCDEF".AsSpan())) return null;
        foreach (string extension in new[] { ".page", ".reserve" })
        {
            var bytes = ReadFile(Path.Combine(_folder, key + extension));
            if (bytes == null || Key(bytes) != key) continue;
            try
            {
                var page = JsonSerializer.Deserialize<StoryPage>(bytes);
                if (page is { Opening: StoryEvent.FirstMeeting or StoryEvent.Birth, Drawings: not null } &&
                    page.Story == story && JsonSerializer.SerializeToUtf8Bytes(page).AsSpan().SequenceEqual(bytes))
                    return page;
            }
            catch (JsonException) { }
        }
        return null;
    }

    internal WorldSnapshot Prepare(string primary, WorldSnapshot old, Action<WriteStage,string>? checkpoint)
    {
        byte[] source = File.ReadAllBytes(primary);
        if (WorldCodec.Decode(source).State != old) throw new IOException("Import source changed.");
        var page = new StoryPage(new(old.ProfileId, 1), StoryEvent.FirstMeeting, old.Catalog.Originals.ToArray());
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(page);
        string key = Key(data);
        Directory.CreateDirectory(_folder);
        Keep("source-" + Key(source) + ".json", source, checkpoint);
        Keep(key + ".page", data, checkpoint);
        Keep(key + ".reserve", data, checkpoint);
        return LifeState.Import(old, key);
    }

    // The pinned pre-import root retains its draft after the normal three-copy rotation.
    internal bool CheckSources(ref Guid? profile, HashSet<Guid>? expired = null)
    {
        if (!Directory.Exists(_folder)) return true;
        foreach (var path in Directory.EnumerateFiles(_folder, "source-*.json"))
        {
            var source = File.ReadAllBytes(path);
            if (Path.GetFileName(path) != "source-" + Key(source) + ".json" ||
                WorldCodec.Decode(source).State is not { } state ||
                profile.HasValue && state.ProfileId != profile) return false;
            profile = state.ProfileId;
            if (state.Draft is { } draft) expired?.Remove(draft.Id);
        }
        return true;
    }

    // Even when the schema is invalid, an intact ID must veto another world's backups.
    internal static Guid? ReadIdentity(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path),
                new JsonDocumentOptions { AllowDuplicateProperties = false });
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("ProfileId", out var value) &&
                value.ValueKind == JsonValueKind.String && value.TryGetGuid(out var id))
                return id;
        }
        catch (JsonException) { }
        return null;
    }

    private static byte[]? ReadFile(string path)
    {
        try { return File.ReadAllBytes(path); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    private void Keep(string name, byte[] bytes, Action<WriteStage,string>? checkpoint)
    {
        string path = Path.Combine(_folder, name);
        if (ReadFile(path) is { } existing)
        {
            if (!existing.AsSpan().SequenceEqual(bytes)) throw new IOException("Conflicting story file.");
            return;
        }
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        bool owned = false;
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                stream.Write(bytes);
                stream.Flush(true);
            }
            if (!File.ReadAllBytes(temp).AsSpan().SequenceEqual(bytes)) throw new IOException("Story verification failed.");
            File.Move(temp, path);
            owned = false;
            checkpoint?.Invoke(WriteStage.Flushed, path);
        }
        finally
        {
            if (owned) File.Delete(temp);
        }
    }
}
