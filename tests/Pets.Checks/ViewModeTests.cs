using Pets.Rules;

namespace Pets.Checks;

internal static class ViewModeTests
{
    private static readonly ViewMode Close = new(true);

    public static void CloseAllows()
    {
        if (!Close.Allows(TargetKind.Leaf) || !Close.Allows(Intent.Click) || !Close.Allows(Intent.Drag))
            throw new InvalidOperationException("Keep taps and strokes available.");
        if (!Close.Allows(TargetKind.Panel))
            throw new InvalidOperationException("Keep pause and return controls available.");
    }

    public static void CloseRejects()
    {
        foreach (var target in new[] { TargetKind.Ground, TargetKind.Object, TargetKind.Decoration })
        {
            if (Close.Allows(target) || !default(ViewMode).Allows(target))
                throw new InvalidOperationException($"Block {target} only in close view.");
        }
        if (Close.Allows(Intent.Held) || !default(ViewMode).Allows(Intent.Held))
            throw new InvalidOperationException("Only a wide view permits lifting.");
    }

    public static void BellyHold()
    {
        var gesture = new Gesture();
        gesture.Begin(new(TargetKind.Leaf, 1), 0, Close);
        gesture.Advance(1600, 0, false);
        if (gesture.Carrying)
            throw new InvalidOperationException("A still hand lifted the pet.");

        var intent = gesture.Advance(1800, 0.04f, false);
        var reaction = new TouchState().Apply(Zone.Belly, intent, 0);
        if (reaction.Kind != Response.Tickle)
            throw new InvalidOperationException("Moving after a hold must still tickle.");
        gesture.Cancel();
        gesture.Begin(new(TargetKind.Leaf, 1), 2100);
        gesture.Advance(2600, 0, false);
        if (!gesture.Carrying)
            throw new InvalidOperationException("A new wide-view press must allow lifting again.");
    }
}
