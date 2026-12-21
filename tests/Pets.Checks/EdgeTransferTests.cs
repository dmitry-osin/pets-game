using Pets.Rules;

namespace Pets.Checks;

internal static class EdgeTransferTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void EdgeFocus()
    {
        var edge = new EdgeTransfer();
        Check(edge.Update(.399, true, true) == EdgePhase.Ring, "Show only the ring.");
        Check(edge.Update(.4, true, true) == EdgePhase.Preview, "Preview starts at 400 ms.");
        edge.Update(.79, true, true);
        Check(edge.Release() == DropPolicy.Origin, "Too soon to travel.");
        Check(edge.Update(.8, true, true) == EdgePhase.Confirm, "Commit at 800 ms.");
        Check(edge.Release() == DropPolicy.Destination, "Leave selected beside the pet.");
        Check(edge.Release() == DropPolicy.Normal, "Do not replay a release.");
    }

    public static void SameEdgeHeld()
    {
        var edge = new EdgeTransfer();
        Check(edge.Update(4, true, false) == EdgePhase.Blocked, "Unsupported vessel.");
        Check(edge.Update(0, false, true) == EdgePhase.Idle, "Leave the leaf.");
        Check(edge.Update(.801, true, true) == EdgePhase.Confirm, "First traversal.");
        Check(edge.Update(3, true, true) == EdgePhase.Locked, "No repeated trip.");
        edge.Arrive();
        Check(edge.Update(4, true, true) == EdgePhase.Locked, "Stationary after arrival.");
        Check(edge.Update(0, false, true) == EdgePhase.Idle, "Re-arm outside.");
        Check(edge.Update(.41, true, true) == EdgePhase.Preview, "Fresh dwell.");
        Check(edge.Update(.8, true, true) == EdgePhase.Confirm, "Return trip.");
        edge.Arrive();
        Check(edge.Release() == DropPolicy.Normal, "Ordinary drop after landing.");
    }

    public static void FocusLost()
    {
        foreach (var time in new[] { .799, .801 })
        {
            var edge = new EdgeTransfer();
            var stock = new Pantry();
            stock.Reserve(FruitKind.Apple);
            var id = stock.Take(FruitKind.Apple, Location.Meadow);
            stock.Settle(id, Location.Meadow, new(1, 0));
            if (edge.Update(time, true, true) == EdgePhase.Confirm)
            {
                var order = new TransferOrder(Location.Meadow, MeadowChoice.Loose1);
                order.Confirm(1, Location.Bedroom);
                order.Commit(1, stock);
            }
            Check(edge.Release() == (time < .8 ? DropPolicy.Origin : DropPolicy.Destination), "Interruption.");
            var apple = stock.Outside.Single();
            Check(stock.Count(FruitKind.Apple) == 2 && apple.Id == id && apple.Remaining == 4 &&
                apple.Place == (time < .8 ? Location.Meadow : Location.Bedroom), "One intact apple.");
        }
    }
}
