using System;

namespace Pets.Rules;

public enum ShakeKind { Click, Pull, Rock }
public readonly record struct ShakeResult(ShakeKind Kind, int Count);

public sealed class TreeGesture
{
    // Screen heights, measured from the captured trunk, not accumulated pointer travel.
    private const float Excursion = .045f;
    private bool _left, _right, _finished;

    public void Sample(float dx)
    {
        _left |= dx <= -Excursion;
        _right |= dx >= Excursion;
    }

    public ShakeResult Finish(TreeKind tree, int ripe, bool watering)
    {
        if (_finished) return default;
        _finished = true;
        if (watering || !Enum.IsDefined(tree)) return default;
        var kind = _left && _right ? ShakeKind.Rock : _left || _right ? ShakeKind.Pull : ShakeKind.Click;
        if (ripe<=0) return new(kind,0);
        int minimum = kind switch { ShakeKind.Rock => 3, ShakeKind.Pull => 2, _ => 1 };
        return new(kind,Math.Min(ripe,minimum+Random.Shared.Next(2)));
    }
}
