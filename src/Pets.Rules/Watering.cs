using System;

namespace Pets.Rules;

public enum WaterResult { None, Growth, Refresh }

public sealed class Watering
{
    private readonly Pot[] _pots = new Pot[4];
    private readonly CanHome _can;
    private long _lastGesture;

    public Watering(Pantry stock, CanHome can, GardenState state)
    {
        if (!state.Valid()) throw new ArgumentException("Invalid pots.", nameof(state));
        _can = can;
        for (int i = 0; i < _pots.Length; i++) _pots[i] = new(stock, state.At(i));
    }

    public Pot this[int index] => _pots[index];
    public GardenState Capture() => new(_pots[0].State, _pots[1].State, _pots[2].State, _pots[3].State);

    // A gesture is one click or one entry into a pot, never a frame of hovering.
    public WaterResult Apply(int potIndex, long gesture)
    {
        if ((uint)potIndex >= _pots.Length || gesture <= _lastGesture) return WaterResult.None;
        _lastGesture = gesture;
        var pot = _pots[potIndex];
        if (pot.State.Kind == null || pot.Remaining > 0 || _can.State.Site != GardenSite.Pots || !_can.Spend())
            return WaterResult.None;
        return pot.Grow();
    }

    public void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        foreach (var pot in _pots) pot.Remaining = Math.Max(0, pot.Remaining - seconds);
    }
}
