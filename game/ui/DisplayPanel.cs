using System;
using System.Linq;
using Godot;
using Pets.Rules;
using Pets.Windows;

namespace Pets;

public partial class DisplayPanel : Control
{
    private const ulong TrialMilliseconds = 15000;
    private DisplayController _display = null!;
    private Action _showNotice = null!;
    private Control _options = null!, _sizes = null!, _trial = null!;
    private Label _actual = null!, _countdown = null!;
    private BaseButton[] _buttons = [];
    private ulong _deadline;
    private int _seconds;

    private Button Option(string name) => _options.GetNode<Button>(name);

    public override void _Ready() => SetProcess(false);

    private void BuildControls()
    {
        _options = GetNode<Control>("Options");
        _sizes = GetNode<Control>("Sizes");
        _trial = GetNode<Control>("Trial");
        _actual = _trial.GetNode<Label>("Actual");
        _countdown = _trial.GetNode<Label>("Countdown");
        Option("Desktop").Pressed += () => TryMode(DisplayChoice.Desktop);
        Option("Fullscreen").Pressed += () => TryMode(new(ScreenMode.Fullscreen));
        Option("Window").Pressed += Sizes;
        Option("Choose").Pressed += Sizes;
        Option("Defaults").Pressed += () => TryMode(DisplayChoice.Desktop, true);
        _trial.GetNode<Button>("Accept").Pressed += () => Resolve(Time.GetTicksMsec() < _deadline);
        _trial.GetNode<Button>("Return").Pressed += () => Resolve(false);
        foreach (int fps in new[] { 30, 60, 120 })
            Option($"Fps{fps}").Pressed += () => Change(_display.Graphics with { Fps = fps });
        foreach (var level in Enum.GetValues<ShadowLevel>())
            Option(level.ToString()).Pressed += () => Change(_display.Graphics with { Shadows = level });
        Option("Sync").Pressed += () => Change(_display.Graphics with { VSync = !_display.VSync });
        Option("Blur").Pressed += () => Change(_display.Graphics with { Blur = !_display.Graphics.Blur });
        foreach (var size in DisplayChoice.Windows)
        {
            var button = new Button
            {
                Text = $"{size.Width} × {size.Height}", Name = $"Size{size.Width}x{size.Height}",
                CustomMinimumSize = new Vector2(208, 54), FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand, ToggleMode = true
            };
            button.Pressed += () => TryMode(size);
            _sizes.GetNode("Presets").AddChild(button);
        }
        _buttons = FindChildren("*", "BaseButton", true, false).Cast<BaseButton>().ToArray();
    }

    internal void Bind(DisplayController display, Action showNotice)
    {
        _display = display;
        _showNotice = showNotice;
    }

    private void Page(Control page)
    {
        _options.Visible = page == _options;
        _sizes.Visible = page == _sizes;
        _trial.Visible = page == _trial;
        SetProcess(_trial.Visible);
    }

    internal void Open()
    {
        // Only create and wire the preset buttons when the page is first visited.
        if (_buttons.Length == 0) BuildControls();
        Page(_options);
        _showNotice();
        var graphics = _display.Graphics;
        var mode = _display.Mode;
        foreach (var button in _buttons) button.SetPressedNoSignal(false);
        Option(mode.ToString()).SetPressedNoSignal(true);
        var room = _display.Available();
        Option("Window").Disabled = !DisplayChoice.Windows[0].Fits(room.X, room.Y);
        Option("Choose").Visible = mode == ScreenMode.Window;
        _options.GetNode<Label>("Size").Text = Resolution();
        Option($"Fps{graphics.Fps}").SetPressedNoSignal(true);
        Option(graphics.Shadows.ToString()).SetPressedNoSignal(true);
        Toggle("Sync", "VSync", _display.VSync);
        Toggle("Blur", "Размытие фона", graphics.Blur);
    }

    private string Resolution()
    {
        var size = _display.Size;
        float rate = DisplayServer.ScreenGetRefreshRate();
        return $"{size.X} × {size.Y}" + (rate > 0 ? $"    ·    {rate:0} Гц" : "");
    }

    private void Toggle(string name, string label, bool enabled)
    {
        var button = Option(name);
        button.Text = label + (enabled ? "   Вкл" : "   Выкл");
        button.SetPressedNoSignal(enabled);
    }

    private void Change(GraphicsOptions graphics)
    {
        _display.Change(graphics);
        Open();
    }

    private void Sizes()
    {
        var room = _display.Available();
        var grid = _sizes.GetNode("Presets");
        int i = 0;
        foreach (var size in DisplayChoice.Windows)
        {
            var button = grid.GetChild<Button>(i++);
            button.Visible = size.Fits(room.X, room.Y);
            button.SetPressedNoSignal(_display.Mode == ScreenMode.Window &&
                _display.Size == new Vector2I(size.Width, size.Height));
        }
        Page(_sizes);
    }

    private void TryMode(DisplayChoice choice, bool reset = false)
    {
        _display.Begin(choice, reset);
        if (!_display.Pending)
        {
            Open();
            return;
        }
        _deadline = Time.GetTicksMsec() + TrialMilliseconds;
        _seconds = 0;
        Page(_trial);
        UpdateTimer();
    }

    public override void _Process(double delta) => UpdateTimer();

    private void UpdateTimer()
    {
        ulong now = Time.GetTicksMsec();
        if (now >= _deadline)
        {
            Resolve(false);
            return;
        }
        int remaining = (int)((_deadline - now + 999) / 1000);
        if (remaining == _seconds) return;
        _seconds = remaining;
        _actual.Text = ModeName(_display.Mode) + "    ·    " + Resolution();
        _countdown.Text = $"Автоматический возврат через {remaining} с";
    }

    private static string ModeName(ScreenMode mode) => mode switch
    {
        ScreenMode.Window => "В окне",
        ScreenMode.Fullscreen => "Полный экран",
        _ => "Без рамки"
    };

    private void Resolve(bool accept)
    {
        _display.Resolve(accept);
        Open();
    }

    internal bool Back()
    {
        if (_options.Visible) return false;
        Resolve(false);
        return true;
    }

    internal void Interrupt()
    {
        if (!Visible) return;
        foreach (var button in _buttons)
        {
            if (button.Disabled) continue;
            button.Disabled = true;
            button.Disabled = false;
        }
        if (_display.Pending) Resolve(false);
    }
}
