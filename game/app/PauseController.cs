using Godot;
using Pets.Rules;
using Pets.Windows;

namespace Pets;

public partial class PauseController : CanvasLayer
{
    private readonly PauseState _state = new();
    private WindowEvents _events = null!;
    private BaseButton _clock = null!;
    private BaseButton _resume = null!;
    private Control _panel = null!;
    private bool _away;
    private bool _discardRelease;

    public override void _Ready()
    {
        _clock = GetNode<BaseButton>("Clock");
        _panel = GetNode<Control>("Panel");
        _resume = _panel.GetNode<BaseButton>("Resume");
        _clock.Pressed += Pause;
        _resume.Pressed += Resume;
        _events = new WindowEvents();
        GetWindow().FocusExited += LoseFocus;
        GetWindow().FocusEntered += ReturnToWindow;
        if (DisplayServer.GetName() != "headless" && !GetWindow().HasFocus())
            LoseFocus();
        else
            Apply();
    }

    public override void _ExitTree()
    {
        GetWindow().FocusExited -= LoseFocus;
        GetWindow().FocusEntered -= ReturnToWindow;
        _events.Dispose();
    }

    // A power notification can arrive without losing focus, before input or either frame loop.
    public override void _Process(double delta) => CheckInterruption();

    public override void _PhysicsProcess(double delta) => CheckInterruption();

    public override void _Input(InputEvent input)
    {
        if (_away || CheckInterruption())
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        // A release may arrive after the window regains focus and the world resumes.
        if (input.IsActionPressed("primary"))
            _discardRelease = false;
        if (_discardRelease && input.IsActionReleased("primary"))
            GetViewport().SetInputAsHandled();
    }

    private bool CheckInterruption()
    {
        if (_away || !_events.TakeInterruption())
            return false;

        Restore(true);
        return true;
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (_away || (!input.IsActionPressed("pause") && !input.IsActionPressed("back")))
            return;

        GetViewport().SetInputAsHandled();
        if (!_state.IsPaused)
            Pause();
        else if (input.IsActionPressed("pause"))
            Resume();
    }

    private void Pause()
    {
        _state.Manual(true);
        Apply();
    }

    private void Resume()
    {
        _state.Resume();
        Apply();
    }

    private void LoseFocus()
    {
        _away = true;
        _state.LoseFocus((long)Time.GetTicksMsec());
        Apply();
    }

    private void ReturnToWindow()
    {
        Restore(_events.TakeInterruption() || (_away && _events.RequireConfirmationOnReturn));
    }

    private void Restore(bool interrupted)
    {
        // Disabling also cancels a held press. Only a fresh click may resume after waking.
        if (interrupted)
            _resume.Disabled = true;

        _away = false;
        _state.Return((long)Time.GetTicksMsec(), interrupted);
        Apply();
    }

    private void Apply()
    {
        if (_state.IsPaused)
            _discardRelease = true;
        GetTree().Paused = _state.IsPaused;
        _clock.Disabled = _away;
        _resume.Disabled = _away;
        _clock.Visible = !_state.IsPaused;
        _panel.Visible = _state.IsPaused;
    }
}
