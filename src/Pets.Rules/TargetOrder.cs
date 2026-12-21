namespace Pets.Rules;

public enum TargetKind { None, Ground, Decoration, Object, Leaf, Panel, Background }

public readonly record struct Target(TargetKind Kind, ulong Id);

public static class TargetOrder
{
    // Hits of the same priority keep their input order.
    public static Target Pick(Target[] hits, Target selected, Target captured = default)
    {
        var best = captured;
        int priority = captured.Kind == TargetKind.None ? 0 : 6;
        foreach (var hit in hits)
        {
            int rank = hit.Kind switch
            {
                TargetKind.Panel => 7,
                TargetKind.Object when hit == selected => 5,
                TargetKind.Leaf => 4,
                TargetKind.Object => 3,
                TargetKind.Decoration => 2,
                TargetKind.Ground => 1,
                _ => 0
            };
            if (rank > priority)
                (best, priority) = (hit, rank);
        }
        return best;
    }
}
