using Godot;
using Pets.Rules;
using Pets.Windows;

namespace Pets;

public partial class PauseController : CanvasLayer
{
    private readonly PauseState _state = new();
    private WindowEvents _events = null!;
    private BaseButton _clock = null!;
    private PauseMenu _panel = null!;
    private Control _shade = null!;
    private SaveCoordinator _saves = null!;
    private bool _away;
    private bool _discardRelease;
    private bool _atStart;

    internal void SetPresentation(EntryMode mode)
    {
        _atStart = mode == EntryMode.Start;
        _panel.SetPresentation(mode);
        Apply();
    }

    public override void _Ready()
    {
        _saves = GetNode<SaveCoordinator>("../Saves");
        _clock = GetNode<BaseButton>("Clock");
        _panel = GetNode<PauseMenu>("Panel");
        _shade = GetNode<Control>("Shade");
        _clock.Pressed += Pause;
        _panel.Continue += Resume;
        _panel.Decided += Decide;
        _events = new WindowEvents(GetWindow(), AskExit);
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
        _clock.Pressed -= Pause;
        _panel.Continue -= Resume;
        _panel.Decided -= Decide;
        _events.Dispose();
        RequestReady();
    }

    // A power notification can arrive without losing focus, before input or either frame loop.
    public override void _Process(double delta) => CheckInterruption();

    public override void _PhysicsProcess(double delta) => CheckInterruption();

    public override void _Input(InputEvent input)
    {
        if (_saves.Blocked) return;
        if (_away || CheckInterruption())
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (GetTree().Paused && input.IsActionPressed("cancel"))
        {
            GetViewport().SetInputAsHandled();
            _panel.Back();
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
        if (_away || _saves.Blocked) return;
        bool space = input.IsActionPressed("pause");
        bool back = input.IsActionPressed("back");
        if (!space && !back) return;

        GetViewport().SetInputAsHandled();
        if (_atStart && !GetTree().Paused) return;
        if (!GetTree().Paused) Pause();
        else if (!space) _panel.Back();
        else if (_panel.OnMainPage) Resume();
    }

    private void AskExit()
    {
        if (_saves.LoadFailed || (_atStart && !GetTree().Paused))
        {
            if (_saves.LoadFailed) GetTree().Quit();
            else _saves.ConfirmExit();
            return;
        }
        if (_saves.Blocked) return;
        _panel.Ask(MenuAction.Exit);
        Apply();
    }

    private void Decide(MenuAction action)
    {
        if (action == MenuAction.Exit)
        {
            _saves.ConfirmExit();
            return;
        }
        Apply();
    }

    internal void Pause()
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
        if (interrupted) _panel.Interrupt();

        _away = false;
        _state.Return((long)Time.GetTicksMsec(), interrupted);
        Apply();
    }

    internal void RefreshSaveBlock() => Apply();

    private void Apply()
    {
        if (_saves.Blocked)
        {
            _discardRelease = true;
            _panel.Interrupt();
            _clock.Visible = _shade.Visible = _panel.Visible = false;
            GetTree().Paused = true;
            return;
        }
        bool paused = _state.IsPaused || _panel.Confirming;
        if (paused && !GetTree().Paused) _saves.Request(SaveReason.Boundary);
        if (paused) _discardRelease = true;
        if (_away || !paused) _panel.Interrupt();
        GetTree().Paused = paused;
        _clock.Disabled = _away;
        _clock.Visible = !paused && !_atStart;
        _shade.Visible = _panel.Visible = paused;
    }
}
