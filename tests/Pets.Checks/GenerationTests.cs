using Pets.Rules;
using Pets.Storage;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class GenerationTests
{
    internal static void Check(bool success, string reason)
    {
        if (!success) throw new InvalidOperationException(reason);
    }

    internal sealed class Sandbox : IDisposable
    {
        public readonly string Parent = Directory.CreateTempSubdirectory("Pets-test-generation-").FullName;
        public string Root => Path.Combine(Parent, "world");
        public string Main => Path.Combine(Root, "world.json");
        public string Flag => Path.Combine(Parent, ".pets-v23");

        public Sandbox()
        {
            Directory.CreateDirectory(Root);
            File.WriteAllText(Path.Combine(Parent, ".pets-test"), "");
            File.WriteAllText(Flag, "");
        }

        public WorldSnapshot Seed()
        {
            // Frozen v21 data plus the six v22 skills, independent of the new writer.
            var doc = JsonNode.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "world-02.json")))!;
            doc["Version"] = 22;
            var skills = new JsonObject();
            foreach (string key in new[] { "FeedClick","FeedDrag","DrinkClick","DrinkDrag","Roll","Stroke" })
                skills[key] = new JsonObject { ["Count"] = 3, ["Solo"] = true };
            doc["Skills"] = skills;
            File.WriteAllBytes(Main, JsonSerializer.SerializeToUtf8Bytes(doc));
            var state = WorldCodec.Decode(File.ReadAllBytes(Main)).State!;
            var art = new ArtStore(Root);
            var history = new DraftHistory();
            history.Push(DraftHistoryTests.Dot(0));
            history.Push(DraftHistoryTests.Dot(1));
            history.Undo();
            Check(art.PutDraft(history.Capture() with { Id = state.Draft!.Id }) == WriteResult.Success, "Draft pair");
            foreach (var id in state.Catalog.Originals)
            {
                var pixels = new byte[DraftHistory.Width * DraftHistory.Height];
                pixels[0] = id.ToByteArray()[15];
                Check(art.Put(id, pixels) == WriteResult.Success, "Original pair");
            }
            return state;
        }

        public void Dispose() => Directory.Delete(Parent, true);
    }

    public static void ReleaseProfile()
    {
        using var box = new Sandbox();
        File.Delete(box.Flag);
        File.Delete(Path.Combine(box.Parent,".pets-test"));
        using (var empty = WorldStore.OpenProfile(box.Parent, box.Parent).Store)
            Check(empty?.CanCreateEgg == true, "Ordinary release starts with an egg");
        var old = box.Seed();
        var bytes = File.ReadAllBytes(box.Main);
        var migrated = WorldStore.OpenProfile(box.Parent, box.Parent);
        using (migrated.Store)
        {
            Check(migrated.State is { Version:23, Pet.Day:7 } state && state.ProfileId==old.ProfileId &&
                state.Catalog==old.Catalog && migrated.Draft!=null, "Live profile upgrade");
            Check(Directory.GetFiles(Path.Combine(box.Root,"stories"), "source-*.json")
                .Any(path => File.ReadAllBytes(path).SequenceEqual(bytes)), "Original preserved");
        }
        var reopened = WorldStore.OpenProfile(box.Parent, box.Parent);
        using (reopened.Store)
            Check(reopened.State==migrated.State, "Only migrate once");
    }

    public static void ReferenceWorld()
    {
        using var box = new Sandbox();
        File.Delete(box.Flag);
        var original = box.Seed();
        var before = File.ReadAllBytes(box.Main);
        var result = WorldStore.Open(box.Root);
        using var store = result.Store;
        Check(original.Version == 22 && result.State == original && original.Revision == 71 &&
              original.DaysLived == 4 && original.Cup.Portions == 2 && original.Skills.Roll.Mastered() &&
              original.Catalog.Originals.Length == 2 && result.Draft?.Cursor == 1, "Invalid 0.2 reference");
        Check(store!.Commit(original with { Revision = 72 }) == WriteResult.Success, "Reference write");
        var saved = JsonNode.Parse(File.ReadAllBytes(box.Main))!.AsObject();
        Check(saved["Version"]!.GetValue<int>() == 22 && !saved.ContainsKey("Life"), "Changed ordinary schema");
        saved["Life"] = null;
        Check(WorldCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(saved)).Status == ReadStatus.Invalid, "Mixed schema");
        Check(WorldCodec.Decode(before).State == original, "Reference changed");
    }

    public static void Migration()
    {
        using var box = new Sandbox();
        var old = box.Seed();
        var original = JsonNode.Parse(File.ReadAllBytes(box.Main))!;
        for (int i = 0; i < 2; i++)
        {
            var result = WorldStore.Open(box.Root);
            using var store = result.Store;
            Check(result.State is { Version: 23, Revision: 72 } && result.Draft?.Cursor == 1, "Expected one migration from 22 to 23");
            var bytes = File.ReadAllBytes(box.Main);
            Check(WorldCodec.Decode(bytes).Status == ReadStatus.Unsupported, "Normal decoder must refuse 23");
            var doc = JsonNode.Parse(bytes)!.AsObject();
            Check(doc.Remove("Life"), "No story");
            doc["Version"] = 22;
            doc["Revision"] = old.Revision;
            Check(JsonNode.DeepEquals(original, doc), "Changed 0.2 data");
        }
        File.Delete(box.Flag);
        var blocked = WorldStore.Open(box.Root);
        using var held = blocked.Store;
        Check(blocked.Status == LoadStatus.Unsupported, "Unguarded downgrade");
    }

    public static void MissingArtwork()
    {
        using var box = new Sandbox();
        var original = box.Seed();
        var before = File.ReadAllBytes(box.Main);
        var art = new ArtStore(box.Root);
        foreach (var kind in new[] { "original", "reserve" })
            File.WriteAllText(art.PathFor(original.Catalog.Originals[0], kind), "corrupt");
        var result = WorldStore.Open(box.Root);
        using var store = result.Store;
        Check(result.Status == LoadStatus.Invalid && before.SequenceEqual(File.ReadAllBytes(box.Main)),
            "Cannot migrate without original or reserve");
    }

    public static void DawnBoundary()
    {
        var route = new WorldRoute();
        route.Confirm(new(Location.Bedroom), TravelSource.Map);
        route.Arrive(out _);
        var bed = new Bedtime();
        bed.Enter();
        bed.Evening();
        bed.Cover(true, true);
        foreach (var days in new[] { 0, 7, 100 })
        foreach (var alreadyCounted in new[] { true, false })
        {
            using var box = new Sandbox();
            var evening = WorldSnapshot.New(Guid.NewGuid()) with
            {
                Route = route.State, Mode = MeadowMode.Explore, DaysLived = days,
                ActiveSeconds = 700, Ate = true, Drank = true, Bed = bed.State
            };
            var dawn = Night.Complete(Night.Complete(evening));
            var source = alreadyCounted ? Night.Complete(dawn) : dawn;
            File.WriteAllBytes(box.Main, WorldCodec.Encode(source));
            var opened = WorldStore.Open(box.Root);
            using var store = opened.Store;
            var state = opened.State!;
            Check(state.Pet.Day == 7 && state.DaysLived == source.DaysLived, "Age at migration");
            var next = Night.Complete(state);
            Check(next.Pet.Day == (alreadyCounted ? 7 : 8) && next.DaysLived == days + 1 && next.IsValid(),
                "Waking age was lost or counted twice");
        }
    }

    public static void Routes()
    {
        foreach (bool moving in new[] { false, true })
        {
            using var box = new Sandbox();
            var bank = new RoutePoint(Location.Pots, true);
            var route = new RouteSnapshot(bank, moving ? new(Location.Kitchen) : bank, moving, 127,
                [new(Location.Meadow)]);
            var old = WorldSnapshot.New(Guid.NewGuid()) with
            {
                Mode = MeadowMode.Explore, Route = route, Can = new(GardenSite.Spring, WaterFill.Capacity),
                Transfer = moving ? MeadowChoice.Cup : MeadowChoice.None
            };
            File.WriteAllBytes(box.Main, WorldCodec.Encode(old));
            var result = WorldStore.Open(box.Root);
            using var store = result.Store;
            Check(result.State is { Version: 23 } saved && saved.Route == old.Route && saved.Can == old.Can &&
                  saved.Transfer == old.Transfer, "Spring, watering can or confirmed route lost");
        }
    }

    public static void Gate()
    {
        using var box = new Sandbox();
        var reference = box.Seed();
        File.Delete(Path.Combine(box.Parent, ".pets-test"));
        using (var ordinary = WorldStore.Open(box.Root).Store)
            Check(WorldStore.Read(box.Main).State == reference, "Secondary marker alone enabled migration");
        var nested = Directory.CreateDirectory(Path.Combine(box.Parent, "Pets-test-fake")).FullName;
        File.WriteAllText(Path.Combine(nested, ".pets-test"), "");
        File.WriteAllText(Path.Combine(nested, ".pets-v23"), "");
        var world = Directory.CreateDirectory(Path.Combine(nested, "world")).FullName;
        var path = Path.Combine(world, "world.json");
        File.Copy(box.Main, path);
        using var opened = WorldStore.Open(world).Store;
        Check(WorldStore.Read(path).State == reference, "Nested test root enabled migration");
    }

    public static void EarlierVersions()
    {
        var world = WorldSnapshot.New(Guid.NewGuid()) with { Mode = MeadowMode.Explore };
        var doc = JsonNode.Parse(WorldCodec.Encode(world))!.AsObject();
        for (int v = 22; v >= 1; v--)
        {
            doc["Version"] = v;
            switch (v)
            {
                case 21: doc.Remove("Skills"); break;
                case 20: doc.Remove("Invitations"); break;
                case 19: doc.Remove("Pictures"); break;
                case 18:
                    doc["Catalog"]!.AsObject().Remove("Favorites");
                    foreach (var key in new[] { "OtherAnchor", "FavoritesOnly", "Enlarged" })
                        doc["Album"]!.AsObject().Remove(key);
                    break;
                case 17: doc.Remove("Album"); break;
                case 16: doc.Remove("Catalog"); break;
                case 15: doc.Remove("Draft"); break;
                case 14: doc["Bed"]!.AsObject().Remove("Stage"); break;
                case 13: doc["Bed"]!.AsObject().Remove("Tray"); break;
                case 12: doc.Remove("Bed"); break;
                case 11: doc.Remove("Prompts"); break;
                case 10: doc.Remove("Fatigue"); break;
                case 9: doc.Remove("Orchard"); break;
                case 8: doc.Remove("Garden"); break;
                case 7: doc.Remove("Can"); break;
                case 6: doc.Remove("Transfer"); doc["Cup"]!["ToKitchen"] = false; break;
                case 5: KitchenTests.Legacy(doc); break;
                case 4: doc.Remove("HouseSeen"); break;
                case 3: doc.Remove("Route"); break;
                case 2: doc.Remove("ActiveSeconds"); break;
                case 1: doc.Remove("Audio"); break;
            }
            using var box = new Sandbox();
            var bytes = JsonSerializer.SerializeToUtf8Bytes(doc);
            Check(WorldCodec.Decode(bytes).State == world, $"Legacy fixture v{v}");
            File.WriteAllBytes(box.Main, bytes);
            WorldSnapshot? loaded = null;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var result = WorldStore.Open(box.Root);
                using var store = result.Store;
                Check(result.State is { Version: 23, Revision: 1 } && result.State.ProfileId == world.ProfileId,
                    $"No migration v{v}");
                loaded ??= result.State;
                Check(loaded == result.State, $"Repeated migration v{v}");
            }
        }
    }
}
