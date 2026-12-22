using System;
using System.Collections.Immutable;
using System.Linq;

namespace Pets.Rules;

public enum TreeKind { Apple, Pear }
public enum TreeStage { Bud, Flower, Green, Ripening, Ripe }

// Seconds remaining, ordered by permanent branch attachment, independent of loose fruit.
public readonly record struct OrchardState(ImmutableArray<double> Apples, ImmutableArray<double> Pears)
{
    public static OrchardState Initial { get; } = new([0,0,0,0,0,0,0,0], [0,0,0,0,0,0]);
    internal bool Valid() => !Apples.IsDefault && Apples.Length == 8 && Apples.All(t => t is >= 0 and <= 60)
        && !Pears.IsDefault && Pears.Length == 6 && Pears.All(t => t is >= 0 and <= 90);
    public bool Equals(OrchardState other) => Apples.AsSpan().SequenceEqual(other.Apples.AsSpan())
        && Pears.AsSpan().SequenceEqual(other.Pears.AsSpan());
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (double t in Apples.AsSpan()) hash.Add(t);
        foreach (double t in Pears.AsSpan()) hash.Add(t);
        return hash.ToHashCode();
    }
}

public sealed class Orchard
{
    private readonly Pantry _stock;
    private readonly CanHome _can;
    private readonly double[][] _left;
    private readonly double[][] _error = [new double[8],new double[6]];

    public Orchard(Pantry stock, CanHome can, OrchardState state)
    {
        if (!state.Valid()) throw new ArgumentException("Invalid tree timers.", nameof(state));
        _stock = stock;
        _can = can;
        _left = [state.Apples.ToArray(), state.Pears.ToArray()];
    }

    public OrchardState Capture() => new([.. _left[0]], [.. _left[1]]);
    public static int Duration(TreeKind tree) => tree == TreeKind.Apple ? 60 : 90;
    public double Remaining(TreeKind tree, int slot) => _left[(int)tree][slot];

    public static TreeStage StageAt(TreeKind tree, double remaining)
    {
        int unit = Duration(tree)/6;
        if (remaining > 5*unit) return TreeStage.Bud;
        if (remaining > 4*unit) return TreeStage.Flower;
        if (remaining > 2*unit) return TreeStage.Green;
        return remaining > 0 ? TreeStage.Ripening : TreeStage.Ripe;
    }

    public TreeStage Stage(TreeKind tree, int slot) => StageAt(tree, Remaining(tree,slot));

    public Guid Pick(TreeKind tree, int slot)
    {
        int index = (int)tree;
        if ((uint)index >= _left.Length || (uint)slot >= _left[index].Length || _left[index][slot] > 0)
            return Guid.Empty;
        var kind = tree == TreeKind.Apple ? FruitKind.Apple : FruitKind.Pear;
        var id = _stock.Harvest(kind, Location.Orchard);
        _left[index][slot] = Duration(tree);
        _error[index][slot] = 0;
        return id;
    }

    // Each id corresponds to one slot in order. An empty id means direct to basket.
    public Guid[] Detach(TreeKind tree, ShakeResult result) =>
        Detach(tree,result,Enumerable.Range(0,_left[(int)tree].Length).ToArray());

    public Guid[] Detach(TreeKind tree, ShakeResult result, ReadOnlySpan<int> slots)
    {
        if (result.Count<=0) return [];
        var ids = new Guid[Math.Min(4,result.Count)];
        int n = 0;
        foreach (int slot in slots)
        {
            if ((uint)slot >= _left[(int)tree].Length || Remaining(tree,slot)>0) continue;
            var id = Pick(tree,slot);
            if (id!=Guid.Empty)
            {
                // A safe rest position exists even before the view refines it against obstacles.
                _stock.Settle(id,Location.Orchard,new((tree==TreeKind.Apple ? -1 : 1)*(1+slot*.38f),0));
                _stock.Protect(id,FruitUse.InAction);
            }
            ids[n++] = id;
            if (n==ids.Length) break;
        }
        return n==ids.Length ? ids : ids[..n];
    }

    public WaterResult Water(TreeKind tree)
    {
        if (!Enum.IsDefined(tree) || _can.State.Site != GardenSite.Orchard || !_can.Spend())
            return WaterResult.None;
        return AdvanceTree((int)tree,30) ? WaterResult.Growth : WaterResult.Refresh;
    }

    public void Advance(double activeSeconds)
    {
        if (!double.IsFinite(activeSeconds) || activeSeconds <= 0) return;
        AdvanceTree(0,activeSeconds);
        AdvanceTree(1,activeSeconds);
    }

    private bool AdvanceTree(int index, double seconds)
    {
        var left = _left[index];
        var error = _error[index];
        bool growing = false;
        for (int i=0; i<left.Length; i++)
        {
            if (left[i] <= 0) continue;
            growing = true;
            // Keep fractional frames from delaying a stage change by one tick.
            double step = seconds - error[i];
            double next = left[i] - step;
            error[i] = (left[i] - next) - step;
            left[i] = next < 1e-10 ? 0 : next;
        }
        return growing;
    }
}
