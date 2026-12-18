using Godot;

namespace Pets;

// Adapt the contact part of a Blender clip to the actual ball and the curved spine.
internal partial class BallPose : SkeletonModifier3D
{
    private int _skull, _front, _second, _left, _right;
    private Vector3 _target;
    private float _weight;
    private string _clip = "";

    public override void _Ready()
    {
        var rig = GetSkeleton();
        _skull = rig.FindBone("Skull");
        _front = rig.FindBone("Body01");
        _second = rig.FindBone("Body02");
        _left = rig.FindBone("Step01L");
        _right = rig.FindBone("Step01R");
    }

    internal void Reach(string clip, Vector3 target, float weight)
    {
        _target = target;
        _weight = weight;
        _clip = clip;
    }

    internal void Release() => _weight = 0;

    public override void _ProcessModificationWithDelta(double delta)
    {
        if (_weight <= 0) return;
        var rig = GetSkeleton();
        var ball = rig.ToLocal(_target);
        var front = rig.GetBoneGlobalPose(_front).Origin;
        if (_clip is "BallPaws" or "BallPop" or "BallClimb")
        {
            var toward = (front - ball) with { Y = 0 };
            var back = toward.Normalized();
            var across = Vector3.Up.Cross(back) * 0.175f;
            var grip = _clip == "BallClimb" ? back * 0.31f + Vector3.Up * 0.38f
                : back * 0.49f - Vector3.Up * (_clip == "BallPop" ? 0.13f : 0.03f);
            Place(rig, _left, ball + grip + across);
            Place(rig, _right, ball + grip - across);
            return;
        }

        var skull = rig.GetBoneGlobalPose(_skull);
        var aim = skull.Origin.DirectionTo(ball);
        var forward = -skull.Basis.Y.Normalized();
        var turn = Quaternion.Identity.Slerp(new Quaternion(forward, aim), _weight * 0.82f);
        var spine = front - rig.GetBoneGlobalPose(_second).Origin;
        var look = turn * forward;
        float yaw = (spine with { Y = 0 }).SignedAngleTo(look with { Y = 0 }, Vector3.Up);
        var limit = new Basis(Vector3.Up, Mathf.Clamp(yaw, -1.13f, 1.13f) - yaw);
        skull.Basis = limit * new Basis(turn) * skull.Basis;
        float reach = _clip == "BallNose" ? 0.95f : 0.91f;
        var correction = ball - aim * reach - skull.Origin;
        skull.Origin += correction.LimitLength(0.35f) * _weight;
        rig.SetBoneGlobalPose(_skull, skull);
    }

    private void Place(Skeleton3D rig, int bone, Vector3 target)
    {
        var pose = rig.GetBoneGlobalPose(bone);
        var front = rig.GetBoneGlobalPose(_front).Origin;
        var safe = front + (target - front).LimitLength(0.96f);
        pose.Origin = pose.Origin.Lerp(safe, _weight);
        rig.SetBoneGlobalPose(bone, pose);
    }
}
