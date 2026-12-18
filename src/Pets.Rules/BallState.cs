namespace Pets.Rules;

public sealed class BallState
{
    public bool IsHeld { get; private set; }

    public void Catch() => IsHeld = true;

    public BallAction Release(BallAction action)
    {
        if (!IsHeld)
            return BallAction.Cancel;
        IsHeld = false;
        return action;
    }

    // Only an open capture needs a landing. Never reissue a flight on resume.
    public BallAction Interrupt() => Release(BallAction.Place);
}
