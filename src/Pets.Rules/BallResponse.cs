namespace Pets.Rules;

public enum BallReaction { Watch, LookUp, Chase, Nudge, Return }

public sealed class BallResponse
{
    public static BallReaction Choose(bool held, bool airborne, bool approaching, float speed)
    {
        if (held) return BallReaction.Watch;
        if (airborne) return BallReaction.LookUp;
        if (speed < 0.05f) return BallReaction.Watch;
        if (!approaching) return BallReaction.Chase;
        return speed < 1.8f ? BallReaction.Nudge : BallReaction.Return;
    }

    private bool _armed;
    public void Arm() => _armed = true;

    public bool Contact(bool held, bool inReach)
    {
        bool hit = _armed && !held && inReach;
        _armed = false;
        return hit;
    }
}
