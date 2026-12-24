using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Pets.Rules;

public enum ReadStatus { Invalid, Unsupported, Success }
public readonly record struct ReadResult(ReadStatus Status, WorldSnapshot? State = null);

public static class WorldCodec
{
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(info =>
        {
            // Missing fields, even zero-valued struct members, are not valid saves.
            for (int i = info.Properties.Count - 1; i >= 0; i--)
            {
                var property = info.Properties[i];
                if (info.Type == typeof(Volume) && property.Name == nameof(Volume.Gain)) info.Properties.RemoveAt(i);
                else if (info.Type == typeof(ChangeReadiness) && property.Name is nameof(ChangeReadiness.Ready)
                    or nameof(ChangeReadiness.Pending)) info.Properties.RemoveAt(i);
                else if (info.Type == typeof(Grant) && property.Name == nameof(Grant.Ending)) continue;
                else if (info.Type == typeof(LifeState) && property.Name is nameof(LifeState.Guidance) or nameof(LifeState.Shelf) or nameof(LifeState.Journal) or nameof(LifeState.Visitors) or nameof(LifeState.Readiness) or nameof(LifeState.Change) or nameof(LifeState.Rewards)) continue;
                // The first test revision of format 23 contained imported worlds only.
                else if (info.Type == typeof(LifeState) && property.Name is nameof(LifeState.Native) or
                    nameof(LifeState.Egg) or nameof(LifeState.Name) or nameof(LifeState.Discoveries)) continue;
                else if (info.Type != typeof(WorldSnapshot) || property.Name != nameof(WorldSnapshot.Life))
                    property.IsRequired = true;
            }
        })
    };

    public static byte[] Encode(WorldSnapshot state)
    {
        if (!state.IsValid()) throw new ArgumentException("Invalid world snapshot.", nameof(state));
        return JsonSerializer.SerializeToUtf8Bytes(state, Options);
    }

    public static ReadResult Decode(byte[] data) => Decode(data, false);

    public static ReadResult Decode(byte[] data, bool allowGeneration)
    {
        try
        {
            using var document = JsonDocument.Parse(data, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(nameof(WorldSnapshot.Version), out var field)
                || field.ValueKind != JsonValueKind.Number || !field.TryGetInt32(out int version) || version < 1)
                return new(ReadStatus.Invalid);

            int limit = allowGeneration ? WorldSnapshot.GenerationVersion : WorldSnapshot.CurrentVersion;
            if (version > limit) return new(ReadStatus.Unsupported);
            if ((version == WorldSnapshot.GenerationVersion) != root.TryGetProperty(nameof(WorldSnapshot.Life), out _))
                return new(ReadStatus.Invalid);
            if (version == WorldSnapshot.GenerationVersion)
            {
                var life = root.GetProperty(nameof(WorldSnapshot.Life));
                if (life.ValueKind != JsonValueKind.Object) return new(ReadStatus.Invalid);
                // Only an intact first-revision import may omit the entire extension.
                bool extended = life.TryGetProperty(nameof(LifeState.Native),out _);
                if (life.TryGetProperty(nameof(LifeState.Egg),out _) != extended ||
                    life.TryGetProperty(nameof(LifeState.Name),out _) != extended ||
                    life.TryGetProperty(nameof(LifeState.Discoveries),out _) != extended)
                    return new(ReadStatus.Invalid);
            }
            WorldSnapshot? state;
            if (version < WorldSnapshot.CurrentVersion)
            {
                if (version < 5 && root.TryGetProperty(nameof(WorldSnapshot.HouseSeen), out _) ||
                    version < 4 && root.TryGetProperty(nameof(WorldSnapshot.Route), out _)) return new(ReadStatus.Invalid);
                var upgraded = JsonObject.Create(root)!;
                if (version == 1)
                {
                    // Pre-launch snapshots had no sound preferences. Never read device settings here.
                    if (root.TryGetProperty(nameof(WorldSnapshot.Audio), out _)) return new(ReadStatus.Invalid);
                    upgraded[nameof(WorldSnapshot.Audio)] = JsonSerializer.SerializeToNode(AudioLevels.Defaults, Options);
                }
                upgraded[nameof(WorldSnapshot.Version)] = WorldSnapshot.CurrentVersion;
                if (version < 3)
                {
                    if (root.TryGetProperty(nameof(WorldSnapshot.ActiveSeconds), out _)) return new(ReadStatus.Invalid);
                    upgraded[nameof(WorldSnapshot.ActiveSeconds)] = 0;
                }
                if (version < 4)
                    upgraded[nameof(WorldSnapshot.Route)] = JsonSerializer.SerializeToNode(RouteSnapshot.Initial, Options);
                if (version < 5) upgraded[nameof(WorldSnapshot.HouseSeen)] = false;
                if (version < 7)
                {
                    if (upgraded.ContainsKey("Transfer")) return new(ReadStatus.Invalid);
                    upgraded["Transfer"] = (int)MeadowChoice.None;
                    if (version < 6 ? !UpgradeKitchen(upgraded) : !UpgradeTransfer(upgraded))
                        return new(ReadStatus.Invalid);
                }
                if (version < 8)
                {
                    if (upgraded.ContainsKey("Can")) return new(ReadStatus.Invalid);
                    upgraded["Can"] = JsonSerializer.SerializeToNode(default(CanPlacement), Options);
                }
                if (version < 9)
                {
                    if (upgraded.ContainsKey("Garden")) return new(ReadStatus.Invalid);
                    upgraded["Garden"] = JsonSerializer.SerializeToNode(GardenState.Initial, Options);
                }
                if (version < 10)
                {
                    if (upgraded.ContainsKey("Orchard")) return new(ReadStatus.Invalid);
                    upgraded["Orchard"] = JsonSerializer.SerializeToNode(OrchardState.Initial, Options);
                }
                if (version < 11)
                {
                    if (upgraded.ContainsKey("Fatigue")) return new(ReadStatus.Invalid);
                    upgraded["Fatigue"] = 0;
                }
                if (version < 12)
                {
                    if (upgraded.ContainsKey("Prompts")) return new(ReadStatus.Invalid);
                    upgraded["Prompts"] = JsonSerializer.SerializeToNode(default(PromptState), Options);
                }
                if (version < 13)
                {
                    if (upgraded.ContainsKey("Bed")) return new(ReadStatus.Invalid);
                    var lamp = root.TryGetProperty("ActiveSeconds", out var time) && time.ValueKind == JsonValueKind.Number &&
                        time.TryGetDouble(out double seconds) && WorldClock.PhaseAt(seconds) == DayPhase.Evening;
                    upgraded["Bed"] = JsonSerializer.SerializeToNode(new BedState(LampOn: lamp), Options);
                }
                else if (version < 15)
                {
                    if (upgraded["Bed"] is not JsonObject bed || bed.ContainsKey("Stage") ||
                        bed["Covered"] is not JsonValue cover || !cover.TryGetValue<bool>(out bool covered))
                        return new(ReadStatus.Invalid);
                    if (version == 13)
                    {
                        if (bed.ContainsKey("Tray")) return new(ReadStatus.Invalid);
                        bed["Tray"] = JsonSerializer.SerializeToNode(default(TrayState), Options);
                    }
                    bed["Stage"] = (int)(covered ? NightStage.Settling : NightStage.Awake);
                }
                if (version < 16)
                {
                    if (upgraded["Draft"] != null) return new(ReadStatus.Invalid);
                    upgraded["Draft"] = null;
                }
                if (version < 17)
                {
                    if (!upgraded.ContainsKey("Catalog"))
                        upgraded["Catalog"] = JsonSerializer.SerializeToNode(ArtworkCatalog.Empty, Options);
                    else if (upgraded["Catalog"] is not JsonObject catalog || catalog["Originals"] is not JsonArray { Count: 0 })
                        return new(ReadStatus.Invalid);
                }
                var blank = JsonSerializer.SerializeToNode(default(AlbumState), Options);
                if (version < 18)
                {
                    if (upgraded.ContainsKey("Album") && !JsonNode.DeepEquals(upgraded["Album"],blank))
                        return new(ReadStatus.Invalid);
                    upgraded["Album"] = blank;
                }
                if (version < 19)
                {
                    if (upgraded["Catalog"] is not JsonObject works || upgraded["Album"] is not JsonObject book)
                        return new(ReadStatus.Invalid);
                    if (!works.ContainsKey("Favorites")) works["Favorites"] = new JsonArray();
                    else if (works["Favorites"] is not JsonArray { Count: 0 }) return new(ReadStatus.Invalid);
                    if (book["OtherAnchor"] != null) return new(ReadStatus.Invalid);
                    book["OtherAnchor"] = null;
                    foreach (string flag in new[] { "FavoritesOnly", "Enlarged" })
                    {
                        if (book.ContainsKey(flag) && !JsonNode.DeepEquals(book[flag],false)) return new(ReadStatus.Invalid);
                        book[flag] = false;
                    }
                }
                if (version < 20)
                {
                    var emptyFrames = JsonSerializer.SerializeToNode(default(PictureState),Options);
                    if (upgraded.ContainsKey("Pictures") && !JsonNode.DeepEquals(upgraded["Pictures"],emptyFrames))
                        return new(ReadStatus.Invalid);
                    upgraded["Pictures"] = emptyFrames;
                }
                if (version < 21)
                {
                    var blankHistory = JsonSerializer.SerializeToNode(default(InvitationHistory),Options);
                    if (upgraded.ContainsKey("Invitations") && !JsonNode.DeepEquals(upgraded["Invitations"],blankHistory))
                        return new(ReadStatus.Invalid);
                    upgraded["Invitations"] = blankHistory;
                }
                var blankSkills = JsonSerializer.SerializeToNode(default(SkillProgress),Options);
                if (upgraded.ContainsKey("Skills") && !JsonNode.DeepEquals(upgraded["Skills"],blankSkills))
                    return new(ReadStatus.Invalid);
                upgraded["Skills"] = blankSkills;
                state = upgraded.Deserialize<WorldSnapshot>(Options);
                // v13/14 let a child select an item while tucked in. Keep it at its saved place.
                if (version < 15 && state is { Bed.Covered: true, Choice: not MeadowChoice.None })
                {
                    if (state.Route is not { Valid: true } || !state.ValidFood()) return new(ReadStatus.Invalid);
                    state = state with { Choice = MeadowChoice.None };
                }
            }
            else state = root.Deserialize<WorldSnapshot>(Options);
            // A pre-growth test world past day ten necessarily completed care to sleep.
            if (state?.Life is { } prior && state.Pet.Day >= 10 &&
                !root.GetProperty(nameof(WorldSnapshot.Life)).TryGetProperty(nameof(LifeState.Readiness),out _) &&
                (state.Pet.Day > 10 || state.Ate && state.Drank))
                state = state with { Life = prior with { Readiness = new(10,false) } };
            return state is not null && state.IsValid() ? new(ReadStatus.Success, state) : new(ReadStatus.Invalid);
        }
        catch (JsonException)
        {
            return new(ReadStatus.Invalid);
        }
    }

    private static bool UpgradeTransfer(JsonObject doc)
    {
        if (doc["Cup"] is not JsonObject cup || cup["ToKitchen"] is not JsonValue flag ||
            !flag.TryGetValue<bool>(out bool held)) return false;
        cup.Remove("ToKitchen");
        var route = doc["Route"]?.Deserialize<RouteSnapshot>(Options);
        if (route is not { Valid: true } || doc["Choice"] is not JsonValue field ||
            !field.TryGetValue<int>(out int choice) || choice > (int)MeadowChoice.Loose6) return false;
        if (route.InTransit && choice != 0) return false;
        var saved = cup.Deserialize<CupSnapshot>(Options);
        if (!saved.Valid || held && saved.Position.HasValue) return false;
        if (!held)
        {
            var home = route.Visited(new(Location.Kitchen)) ? Location.Kitchen : Location.Meadow;
            if (route.InTransit || route.Origin.Place != home) cup["Position"] = null;
            return true;
        }
        if (!route.InTransit || route.Target.Place != Location.Kitchen) return false;
        doc["Transfer"] = (int)MeadowChoice.Cup;
        return true;
    }

    private static bool UpgradeKitchen(JsonObject doc)
    {
        if (doc["Basket"] is not JsonObject old || doc["Cup"] is not JsonObject mug ||
            doc["Choice"] is not JsonValue field || !field.TryGetValue<int>(out int choice)) return false;
        var basket = old.Deserialize<BasketSnapshot>(Options);
        var cup = mug.Deserialize<LegacyCup>(Options);
        if (!basket.Valid || !cup.Valid) return false;
        var selected = (MeadowChoice)choice;
        if (selected == MeadowChoice.Cup && cup.Portions == 0 ||
            selected > MeadowChoice.Cup && !basket.Has(selected)) return false;

        var stock = new Pantry().Capture();
        var fruit = stock.Outside.ToBuilder();
        void Add(GrassApple apple)
        {
            var id = new Guid(fruit.Count + 1, 0, 0, new byte[8]);
            fruit.Add(new(id, FruitKind.Apple, Location.Meadow, FruitUse.Free, apple.Portions, false, apple.Position));
        }
        foreach (var apple in new[] { basket.Oldest, basket.Next, basket.Last })
            if (apple.HasValue) Add(apple.Value);
        int whole = 0;
        AppleSeat[] seats = [basket.First, basket.Second, basket.Third];
        for (int i = 0; i < seats.Length; i++)
        {
            int left = seats[i].Portions;
            if (left == 0) continue;
            bool intact = left == Basket.Portions;
            if (selected == MeadowChoice.Seat1 + i)
                doc["Choice"] = (int)(intact ? MeadowChoice.Seat1 + whole : MeadowChoice.Loose1 + fruit.Count);
            if (intact) whole++;
            else Add(new(left, new(-3.85f + 0.62f * i, 2.19f)));
        }
        stock = stock with { Counts = stock.Counts.SetItem((int)FruitKind.Apple, whole.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            Outside = fruit.ToImmutable() };
        doc["Basket"] = JsonSerializer.SerializeToNode(stock, Options);
        var route = doc["Route"]?.Deserialize<RouteSnapshot>(Options);
        if (route is not { Valid: true }) return false;
        bool relocated = route.Visited(new(Location.Kitchen));
        var selection = (MeadowChoice)doc["Choice"]!.GetValue<int>();
        if (route.InTransit || route.Origin.Place != Location.Meadow ||
            relocated && selection is >= MeadowChoice.Cup and <= MeadowChoice.Seat3)
            doc["Choice"] = (int)MeadowChoice.None;
        // Until v6 all saved cup coordinates were relative to the meadow.
        bool onMeadow = !relocated && !route.InTransit && route.Origin.Place == Location.Meadow;
        doc["Cup"] = JsonSerializer.SerializeToNode(new CupSnapshot(cup.Portions, onMeadow ? cup.Position : null), Options);
        return true;
    }
}
