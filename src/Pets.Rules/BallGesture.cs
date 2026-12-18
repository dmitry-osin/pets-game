namespace Pets.Rules;

public enum BallAction { Cancel, RollToLeaf, Pop, Place, Throw }

public static class BallGesture
{
    // Speed is expressed in shorter viewport sides per second.
    private const float ThrowSpeed = 0.85f;

    public static BallAction Release(Intent intent, bool moved, float endSpeed) => intent switch
    {
        Intent.Click when !moved => BallAction.RollToLeaf,
        Intent.Held when !moved => BallAction.Pop,
        Intent.Held or Intent.Drag when moved => endSpeed >= ThrowSpeed ? BallAction.Throw : BallAction.Place,
        _ => BallAction.Cancel
    };
}
