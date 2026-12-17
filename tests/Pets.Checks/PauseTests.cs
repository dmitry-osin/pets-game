using Pets.Rules;

namespace Pets.Checks;

internal static class PauseTests
{
    public static void FocusBoundary()
    {
        var state = new PauseState();
        state.LoseFocus(100);
        Expect(state, true, "Focus loss must pause immediately");
        state.Return(30_099, false);
        Expect(state, false, "29,999 ms should resume automatically");
        state.LoseFocus(40_000);
        state.Return(70_000, false);
        Expect(state, true, "30,000 ms must require confirmation");
        state.Resume();
        Expect(state, false, "Confirmation should resume");
    }

    public static void Locked()
    {
        var state = new PauseState();
        state.LoseFocus(100);
        state.Return(101, true);
        Expect(state, true, "Even a 1 ms lock requires confirmation");
        state.LoseFocus(200);
        state.Return(201, false);
        Expect(state, true, "A second focus cycle must not dismiss the panel");
        state.Resume();
        Expect(state, false, "Confirmation after lock");
    }

    public static void ManualSurvivesFocus()
    {
        var state = new PauseState();
        state.Manual(true);
        state.LoseFocus(100);
        state.Return(5_100, false);
        Expect(state, true, "Short absence must preserve manual pause");
        state.Manual(false);
        Expect(state, false, "Manual pause cleared");
    }

    public static void DuplicateFocus()
    {
        var state = new PauseState();
        state.LoseFocus(0);
        state.LoseFocus(10_000);
        state.Resume();
        Expect(state, true, "Cannot resume in background");
        state.Return(30_000, false);
        state.Return(30_001, false);
        Expect(state, true, "Count from first loss and preserve the decision");
    }

    public static void SleepWithoutFocusChange()
    {
        var state = new PauseState();
        state.Return(10, true);
        Expect(state, true, "Sleep can leave the window focused");
        state.Manual(false);
        Expect(state, true, "Manual and system pauses are independent");
    }

    private static void Expect(PauseState state, bool paused, string message)
    {
        if (state.IsPaused != paused)
            throw new InvalidOperationException(message);
    }
}
