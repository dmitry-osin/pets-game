using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pets.Rules;

public sealed record SettingsData(AudioLevels Audio)
{
    private static readonly JsonSerializerOptions Format = new()
    {
        IgnoreReadOnlyProperties = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    public string Encode() => JsonSerializer.Serialize(this, Format);

    public static bool TryDecode(string text, out SettingsData? data)
    {
        data = null;
        try
        {
            var parsed = JsonSerializer.Deserialize<SettingsData>(text, Format);
            if (parsed == null) return false;
            foreach (var channel in Enum.GetValues<Channel>())
                if (parsed.Audio[channel].Percent is < 0 or > 100) return false;
            data = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
