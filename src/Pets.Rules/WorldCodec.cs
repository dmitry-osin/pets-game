using System;
using System.Text.Json;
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
            foreach (var property in info.Properties) property.IsRequired = true;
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

            // Version 1 is the first world format. Settings from 0.1 are a separate file.
            if (version != WorldSnapshot.CurrentVersion) return new(ReadStatus.Unsupported);
            var state = root.Deserialize<WorldSnapshot>(Options);
            return state is not null && state.IsValid() ? new(ReadStatus.Success, state) : new(ReadStatus.Invalid);
        }
        catch (JsonException)
        {
            return new(ReadStatus.Invalid);
        }
    }
}
