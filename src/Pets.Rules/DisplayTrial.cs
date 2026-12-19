using System;

namespace Pets.Rules;

public enum ScreenMode { Desktop, Window, Fullscreen }
public enum ShadowLevel { Low, Medium, High }

public readonly record struct DisplayChoice(ScreenMode Mode, int Width = 0, int Height = 0)
{
    // Both fullscreen modes follow the monitor, including after a desktop resolution change.
    public static DisplayChoice Desktop => new(ScreenMode.Desktop);
    public static ReadOnlySpan<DisplayChoice> Windows => Presets;
    private static readonly DisplayChoice[] Presets = [
        new(ScreenMode.Window, 800, 500), new(ScreenMode.Window, 960, 600),
        new(ScreenMode.Window, 1024, 640), new(ScreenMode.Window, 1280, 720),
        new(ScreenMode.Window, 1280, 800), new(ScreenMode.Window, 1440, 900),
        new(ScreenMode.Window, 1600, 900), new(ScreenMode.Window, 1680, 1050),
        new(ScreenMode.Window, 1920, 1080), new(ScreenMode.Window, 1920, 1200),
        new(ScreenMode.Window, 2560, 1440), new(ScreenMode.Window, 2560, 1600)
    ];

    public bool Fits(int width, int height) => Mode switch
    {
        ScreenMode.Window => Width <= width && Height <= height && Windows.Contains(this),
        ScreenMode.Desktop or ScreenMode.Fullscreen => Width == 0 && Height == 0,
        _ => false
    };
}

public readonly record struct GraphicsOptions(int Fps, bool VSync, ShadowLevel Shadows, bool Blur)
{
    public static GraphicsOptions Defaults => new(60, true, ShadowLevel.High, true);
}

public sealed class DisplayTrial(DisplayChoice initial)
{
    public DisplayChoice Confirmed { get; private set; } = initial;
    public DisplayChoice? Pending { get; private set; }

    public void Begin(DisplayChoice candidate) => Pending = candidate;

    public DisplayChoice Resolve(bool confirmed)
    {
        if (confirmed && Pending is { } next) Confirmed = next;
        Pending = null;
        return Confirmed;
    }
}
