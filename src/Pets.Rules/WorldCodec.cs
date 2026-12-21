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
                else property.IsRequired = true;
            }
        })
    };

    public static byte[] Encode(WorldSnapshot state)
    {
        if (!state.IsValid()) throw new ArgumentException("Invalid world snapshot.", nameof(state));
        return JsonSerializer.SerializeToUtf8Bytes(state, Options);
    }

    public static ReadResult Decode(byte[] data)
    {
        try
        {
            using var document = JsonDocument.Parse(data, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(nameof(WorldSnapshot.Version), out var field)
                || field.ValueKind != JsonValueKind.Number || !field.TryGetInt32(out int version) || version < 1)
                return new(ReadStatus.Invalid);

            if (version > WorldSnapshot.CurrentVersion) return new(ReadStatus.Unsupported);
            WorldSnapshot? state;
            if (version < WorldSnapshot.CurrentVersion)
            {
                if (root.TryGetProperty(nameof(WorldSnapshot.HouseSeen), out _) ||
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
                upgraded[nameof(WorldSnapshot.HouseSeen)] = false;
                state = upgraded.Deserialize<WorldSnapshot>(Options);
            }
            else state = root.Deserialize<WorldSnapshot>(Options);
            return state is not null && state.IsValid() ? new(ReadStatus.Success, state) : new(ReadStatus.Invalid);
        }
        catch (JsonException)
        {
            return new(ReadStatus.Invalid);
        }
    }
}
