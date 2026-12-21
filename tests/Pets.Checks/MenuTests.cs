using Pets.Rules;

namespace Pets.Checks;

internal static class MenuTests
{
    internal static void Gear()
    {
        var menu = new MenuState();
        menu.BeginGear(31);
        if (menu.HoldGear(2030)) throw new InvalidOperationException("Opened early");
        menu.CancelHold();
        if (menu.HoldGear(2040) || menu.Progress != 0) throw new InvalidOperationException("Stale hold");
        menu.BeginGear(2500);
        if (menu.HoldGear(4499) || !menu.HoldGear(4500) || menu.HoldGear(4501) || !menu.Settings)
            throw new InvalidOperationException("Hold must open once after two seconds");
        menu.Ask(MenuAction.Exit);
        menu.Confirm(false);
        if (!menu.Settings) throw new InvalidOperationException("Lost prior settings page");
    }

    internal static void RejectStart()
    {
        var menu = new MenuState();
        menu.Ask(MenuAction.Start);
        if (menu.Confirm(false) != MenuAction.None || menu.Confirm(true) != MenuAction.None)
            throw new InvalidOperationException("Rejected request survived");
        menu.Ask(MenuAction.Start);
        if (menu.Confirm(true) != MenuAction.Start || menu.Confirm(true) != MenuAction.None)
            throw new InvalidOperationException("Return to title must fire only once");
    }

    internal static void WindowClose()
    {
        var menu = new MenuState();
        menu.BeginGear(1);
        menu.Ask(MenuAction.Exit);
        menu.Ask(MenuAction.Exit);
        if (menu.HoldGear(3000) || menu.Pending != MenuAction.Exit || menu.Confirm(true) != MenuAction.Exit)
            throw new InvalidOperationException("Close must interrupt hold and await confirmation");
    }
}
