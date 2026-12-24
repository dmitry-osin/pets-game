namespace Pets.Rules;

public sealed class EggGesture
{
    private enum Phase { Free, Pressed, Consumed }
    private Phase _phase;
    public bool Pressed=>_phase==Phase.Pressed;
    public void Press(bool inside)
    {
        if (_phase == Phase.Free) _phase = inside ? Phase.Pressed : Phase.Consumed;
    }

    public bool Move(float distance, bool inside)
    {
        if (_phase != Phase.Pressed) return false;
        if (inside && distance <= Gesture.MoveTolerance) return false;
        _phase = Phase.Consumed;
        return inside && float.IsFinite(distance);
    }

    public void Cancel() => _phase = Phase.Free;
}
