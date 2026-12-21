namespace Pets.Rules;

public enum EdgePhase { Idle, Blocked, Ring, Preview, Confirm, Locked }
public enum DropPolicy { Normal, Origin, Destination }

public sealed class EdgeTransfer
{
    public const double Delay = .8;
    public EdgePhase Phase { get; private set; }
    public bool Travelling { get; private set; }

    // heldSeconds is continuous time on one leaf, never the age of the whole drag.
    public EdgePhase Update(double heldSeconds, bool inside, bool allowed)
    {
        if (Travelling || inside && Phase == EdgePhase.Locked) return Phase = EdgePhase.Locked;
        if (!inside) return Phase = EdgePhase.Idle;
        if (!allowed) return Phase = EdgePhase.Blocked;
        if (heldSeconds < .4) return Phase = EdgePhase.Ring;
        if (heldSeconds < Delay) return Phase = EdgePhase.Preview;
        Travelling = true;
        return Phase = EdgePhase.Confirm;
    }

    public void Arrive()
    {
        if (!Travelling) return;
        Travelling = false;
        Phase = EdgePhase.Locked;
    }

    public DropPolicy Release()
    {
        var result = Travelling ? DropPolicy.Destination :
            Phase is EdgePhase.Ring or EdgePhase.Preview or EdgePhase.Blocked ? DropPolicy.Origin : DropPolicy.Normal;
        Travelling = false;
        Phase = EdgePhase.Idle;
        return result;
    }
}
