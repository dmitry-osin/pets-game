using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pets.Rules;

public sealed record SettingsData(AudioLevels Audio)
{
    // Stored in the world. Device settings and legacy profiles never gain these fields.
    [JsonIgnore] public EventLevels? Events { get; init; }
    public DisplayChoice Display { get; init; } = DisplayChoice.Desktop;
    public GraphicsOptions Graphics { get; init; } = GraphicsOptions.Defaults;

    private static readonly JsonSerializerOptions Format = new()
    {
        IgnoreReadOnlyProperties = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    public string Encode() => JsonSerializer.Serialize(this, Format);
    private sealed record Device(DisplayChoice Display, GraphicsOptions Graphics);

    public string EncodeDevice() => JsonSerializer.Serialize(new Device(Display, Graphics), Format);

    public static bool TryDevice(string text, out SettingsData? data)
    {
        data = null;
        try
        {
            var device = JsonSerializer.Deserialize<Device>(text, Format);
            if (device == null || !Valid(device.Display, device.Graphics)) return false;
            data = new(AudioLevels.Defaults) { Display = device.Display, Graphics = device.Graphics };
            return true;
        }
        catch (JsonException) { return false; }
    }

    private static bool Valid(DisplayChoice display, GraphicsOptions graphics) =>
        display.Fits(int.MaxValue, int.MaxValue) && graphics.Fps is 30 or 60 or 120 && Enum.IsDefined(graphics.Shadows);

    public static bool TryDecode(string text, out SettingsData? data)
    {
        data = null;
        try
        {
            var parsed = JsonSerializer.Deserialize<SettingsData>(text, Format);
            if (parsed == null || !Valid(parsed.Display, parsed.Graphics)) return false;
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
