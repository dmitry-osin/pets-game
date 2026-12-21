namespace Pets.Rules;

public enum MenuAction { None, Start, Exit }

public sealed class MenuState
{
    public bool Settings { get; private set; }
    public MenuAction Pending { get; private set; }
    public float Progress { get; private set; }
    private long? _pressedAt;
    private MenuAction _previous;
    private const int HoldMs = 2000;

    public void BeginGear(long ms)
    {
        if (Pending == MenuAction.None && !Settings) _pressedAt = ms;
    }

    public void CancelHold()
    {
        _pressedAt = null;
        Progress = 0;
    }

    public bool HoldGear(long ms)
    {
        if (_pressedAt is not long start) return false;
        Progress = (ms - start) / (float)HoldMs;
        if (Progress < 1) return false;
        CancelHold();
        Settings = true;
        return true;
    }

    public void CloseSettings() => Settings = false;

    public void Ask(MenuAction action)
    {
        CancelHold();
        if (Pending == action) return;
        _previous = Pending;
        Pending = action;
    }

    public MenuAction Confirm(bool accepted)
    {
        var action = Pending;
        Pending = accepted ? MenuAction.None : _previous;
        _previous = MenuAction.None;
        return accepted ? action : MenuAction.None;
    }
}
