using Pets.Rules;

namespace Pets.Checks;

internal static class ResumeTests
{
    internal static void FocusEdge()
    {
        if (ResumePolicy.Resolve(InterruptKind.Focus, 1, true) != ResumeMode.Manual ||
            ResumePolicy.Resolve(InterruptKind.Minimize, 29_999, false) != ResumeMode.Auto ||
            ResumePolicy.Resolve(InterruptKind.Minimize, 30_000, false) != ResumeMode.Wait ||
            ResumePolicy.Resolve(InterruptKind.Sleep, 0, false) != ResumeMode.Wait)
            throw new InvalidOperationException("Unexpected return policy");
        var pause = new PauseState();
        pause.LoseFocus(10);
        pause.Return(30_009, false);
        if (pause.IsPaused) throw new InvalidOperationException("Short absence");
        pause.LoseFocus(40_000);
        pause.Return(70_000, false);
        if (!pause.IsPaused) throw new InvalidOperationException("30 seconds");
        pause.Resume();
        pause.LoseFocus(71_000);
        pause.Return(71_001, true);
        if (!pause.IsPaused) throw new InvalidOperationException("Lock");
    }

    internal static void ExitDenied()
    {
        var pause = new PauseState();
        var menu = new MenuState();
        pause.Manual(true);
        const MenuAction start = MenuAction.Start;
        menu.Ask(start);
        menu.Ask(MenuAction.Exit);
        pause.LoseFocus(0);
        pause.Return(100, false);
        if (menu.Confirm(false) != MenuAction.None || menu.Pending != start || !pause.IsPaused)
            throw new InvalidOperationException("Lost prior confirmation or manual pause");
        if (menu.Confirm(false) != MenuAction.None || menu.Pending != MenuAction.None || !pause.IsPaused)
            throw new InvalidOperationException("Cancel should keep the pause");
    }

    internal static void NoRestart()
    {
        if (Enum.IsDefined(typeof(MenuAction), "Restart"))
            throw new InvalidOperationException("Reset still present");
    }

    internal static void TitleRoundTrip()
    {
        var launch = new LaunchState();
        launch.Select(LoadStatus.Empty, true);
        launch.ReturnToStart();
        launch.Replay();
        launch.ReturnToStart();
        if (launch.CanSave || launch.Continue() != EntryMode.Intro)
            throw new InvalidOperationException("Interrupted intro was lost");
        launch.FinishGreeting();
        launch.ReturnToStart();
        launch.Replay();
        launch.ReturnToStart();
        if (launch.CanSave || launch.Continue() != EntryMode.Play)
            throw new InvalidOperationException("Replay altered the return point");
    }
}
