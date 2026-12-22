using Godot;
using Pets.Rules;

namespace Pets.Windows;

internal sealed class DisplayController
{
    private readonly Window _window;
    private readonly SettingsStore _store;
    private DisplayTrial _trial;
    private WorldStage? _world;
    private bool _reset;

    internal bool Pending => _trial.Pending.HasValue;
    internal GraphicsOptions Graphics => _store.Data.Graphics;
    internal Vector2I Size => _window.Size;
    internal ScreenMode Mode => _window.Mode switch
    {
        Window.ModeEnum.Fullscreen => ScreenMode.Desktop,
        Window.ModeEnum.ExclusiveFullscreen => ScreenMode.Fullscreen,
        _ => ScreenMode.Window
    };

    internal DisplayController(Window window, SettingsStore store)
    {
        _window = window;
        _store = store;
        _trial = new(store.Data.Display);
        if (DisplayServer.GetName() == "headless") return;
        Restore();
        SetTiming(Graphics);
        SetShadows(Graphics.Shadows);
    }

    internal void Bind(WorldStage world)
    {
        _world = world;
        world.Detail = Graphics.Shadows;
        world.Camera.SetBlur(Graphics.Blur);
    }

    internal void Unbind() => _world = null;

    internal Vector2I Available()
    {
        // Reserve room for the Windows title bar and borders even when currently fullscreen.
        var frame = Mode == ScreenMode.Window
            ? DisplayServer.WindowGetSizeWithDecorations() - Size
            : new Vector2I(32, 72);
        return DisplayServer.ScreenGetUsableRect().Size - frame;
    }

    private bool Fits(DisplayChoice choice)
    {
        var room = Available();
        return choice.Fits(room.X, room.Y);
    }

    internal void Begin(DisplayChoice choice, bool reset = false)
    {
        if (Pending || !Fits(choice)) return;
        if (choice == _trial.Confirmed)
        {
            if (reset) Change(GraphicsOptions.Defaults);
            return;
        }
        _reset = reset;
        _trial.Begin(choice);
        Apply(choice);
    }

    private bool Matches(DisplayChoice choice) =>
        Mode == choice.Mode && (Mode != ScreenMode.Window ||
            (_window.Unresizable && Size == new Vector2I(choice.Width, choice.Height)));

    internal void Resolve(bool accept)
    {
        if (_trial.Pending is not { } choice) return;
        bool keep = accept && Fits(choice) && Matches(choice);
        _trial.Resolve(keep);
        if (keep) Change(_reset ? GraphicsOptions.Defaults : Graphics);
        else Restore();
    }

    private void Restore()
    {
        // Fullscreen has no measurable title bar. Recreate a previously confirmed
        // window before checking its actual frame against today's work area.
        var room = DisplayServer.ScreenGetUsableRect().Size;
        if (_trial.Confirmed.Fits(room.X, room.Y))
        {
            Apply(_trial.Confirmed);
            if (Matches(_trial.Confirmed) && Fits(_trial.Confirmed)) return;
        }
        // A monitor or work area can change between launches. Never persist a trial.
        _trial = new(DisplayChoice.Desktop);
        Apply(DisplayChoice.Desktop);
    }

    private void Apply(DisplayChoice choice)
    {
        if (choice.Mode == ScreenMode.Window)
        {
            _window.Mode = Window.ModeEnum.Windowed;
            _window.Unresizable = true;
            _window.Size = new(choice.Width, choice.Height);
            var area = DisplayServer.ScreenGetUsableRect();
            var frame = DisplayServer.WindowGetSizeWithDecorations();
            var inset = _window.Position - DisplayServer.WindowGetPositionWithDecorations();
            _window.Position = area.Position + (area.Size - frame) / 2 + inset;
        }
        else
        {
            _window.Unresizable = false;
            _window.Mode = choice.Mode == ScreenMode.Desktop
                ? Window.ModeEnum.Fullscreen : Window.ModeEnum.ExclusiveFullscreen;
        }
    }

    internal void Change(GraphicsOptions options)
    {
        if (Pending) return;
        if (options.Shadows != Graphics.Shadows) SetShadows(options.Shadows);
        if (_world != null) _world.Detail = options.Shadows;
        if (options.Blur != Graphics.Blur) _world?.Camera.SetBlur(options.Blur);
        SetTiming(options);
        _store.SetDisplay(_trial.Confirmed, options with { VSync = VSync });
    }

    internal bool VSync => DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Disabled;

    private static void SetTiming(GraphicsOptions options)
    {
        Engine.MaxFps = options.Fps;
        var mode = options.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled;
        if (DisplayServer.WindowGetVsyncMode() != mode) DisplayServer.WindowSetVsyncMode(mode);
    }

    private static void SetShadows(ShadowLevel level)
    {
        var (size, filter) = level switch
        {
            ShadowLevel.Low => (1024, RenderingServer.ShadowQuality.SoftLow),
            ShadowLevel.Medium => (2048, RenderingServer.ShadowQuality.SoftMedium),
            _ => (4096, RenderingServer.ShadowQuality.SoftHigh)
        };
        RenderingServer.DirectionalShadowAtlasSetSize(size, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(filter);
    }
}
