using System;
using Godot;
using Pets.Rules;

namespace Pets;

public partial class PauseMenu : Control
{
    internal event Action? Continue;
    internal event Action<MenuAction>? Decided;
    private readonly MenuState _state = new();
    private BaseButton[] _buttons = [];
    private TextureButton _resume = null!, _restart = null!, _exit = null!, _gear = null!;
    private Control _confirm = null!, _settings = null!;
    private TextureRect _badge = null!;
    private Texture2D _clock = null!;
    private TextureProgressBar _ring = null!;
    private Label _summary = null!;
    private bool _holding;

    internal bool Confirming => _state.Pending != MenuAction.None;
    internal bool OnMainPage => !Confirming && !_state.Settings;
    private static long Now => (long)Time.GetTicksMsec();

    public override void _Ready()
    {
        _badge = GetNode<TextureRect>("Badge");
        _clock = _badge.Texture;
        _confirm = GetNode<Control>("Confirm");
        _settings = GetNode<Control>("Settings");
        _summary = _settings.GetNode<Label>("Summary");
        _gear = GetNode<TextureButton>("Gear");
        _ring = _gear.GetNode<TextureProgressBar>("Ring");
        _exit = GetNode<TextureButton>("Exit");
        _restart = GetNode<TextureButton>("Restart");
        _resume = GetNode<TextureButton>("Resume");
        var accept = _confirm.GetNode<BaseButton>("Accept");
        var cancel = _confirm.GetNode<BaseButton>("Cancel");
        var back = _settings.GetNode<BaseButton>("Back");
        _buttons = [_resume, _restart, _exit, _gear, accept, cancel, back];
        foreach (var button in _buttons) button.PivotOffset = button.Size / 2;

        _resume.Pressed += () => Continue?.Invoke();
        _restart.Pressed += () => Ask(MenuAction.Restart);
        _exit.Pressed += () => Ask(MenuAction.Exit);
        _gear.ButtonDown += StartHold;
        _gear.ButtonUp += Release;
        _gear.MouseExited += CancelHold;
        accept.Pressed += () => Confirm(true);
        cancel.Pressed += Back;
        back.Pressed += Back;
        GetViewport().SizeChanged += Fit;
        Fit();
        Refresh();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Fit;

    private void Fit()
    {
        var size = GetViewport().GetVisibleRect().Size;
        PivotOffset = Size / 2;
        Scale = Vector2.One * Mathf.Min(size.X / 940, size.Y / 740);
        var window = GetWindow().Size;
        int Level(string bus)
        {
            int index = AudioServer.GetBusIndex(bus);
            return AudioServer.IsBusMute(index) ? 0 : Mathf.RoundToInt(AudioServer.GetBusVolumeLinear(index) * 100);
        }
        _summary.Text = $"Экран     {window.X} × {window.Y}\nГромкость   {Level("Master")}%     Голос   {Level("Leaf")}%\nИгра   {Level("Effects")}%     Природа   {Level("Ambience")}%";
    }

    internal void Interrupt()
    {
        CancelHold();
        // Clear Godot's armed buttons as well as the hold timer on focus loss.
        foreach (var button in _buttons)
        {
            button.Disabled = true;
            button.Disabled = false;
        }
    }

    internal void Ask(MenuAction action)
    {
        Interrupt();
        _state.Ask(action);
        Refresh();
    }

    internal void Back()
    {
        if (Confirming) Confirm(false);
        else
        {
            CancelHold();
            _state.CloseSettings();
            Refresh();
        }
    }

    private void Confirm(bool accepted)
    {
        var action = _state.Confirm(accepted);
        Refresh();
        Decided?.Invoke(action);
    }

    private void Refresh()
    {
        _gear.Visible = _restart.Visible = _exit.Visible = _resume.Visible = OnMainPage;
        _confirm.Visible = Confirming;
        _settings.Visible = !Confirming && _state.Settings;
        _badge.Texture = _state.Pending switch
        {
            MenuAction.Exit => _exit.TextureNormal,
            MenuAction.Restart => _restart.TextureNormal,
            _ => _state.Settings ? _gear.TextureNormal : _clock
        };
    }

    private void StartHold()
    {
        _holding = true;
        _state.BeginGear(Now);
    }

    private void CancelHold()
    {
        _holding = false;
        _state.CancelHold();
        _ring.Value = 0;
    }

    private void Release()
    {
        if (_holding) UpdateHold();
        CancelHold();
    }

    private void UpdateHold()
    {
        if (_state.HoldGear(Now))
        {
            CancelHold();
            Fit();
            Refresh();
        }
        _ring.Value = _state.Progress;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        if (_holding) UpdateHold();
        foreach (var button in _buttons)
        {
            if (!button.IsVisibleInTree()) continue;
            float size = button.IsPressed() ? 0.94f : button.IsHovered() ? 1.055f : 1;
            button.Scale = Vector2.One * Mathf.MoveToward(button.Scale.X, size, (float)delta * 1.7f);
        }
    }
}
