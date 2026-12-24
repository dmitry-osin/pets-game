using Godot;

namespace Pets;

public partial class LeafMotion : AnimationTree
{
    // Speeds in m/s and stride lengths in metres, matched to the three Blender cycles.
    private const float Explore = 0.20f, Crawl = 0.45f, Chase = 0.92f;
    private const float ShortStep = 0.24f, NormalStep = 0.36f, LongStep = 0.46f;
    private static readonly StringName Weight = "parameters/Move/blend_amount";
    private static readonly StringName Pace = "parameters/Pace/blend_position";
    private static readonly StringName Cadence = "parameters/Cadence/scale";
    private static readonly StringName Reaction = "parameters/Stop/request";

    private static readonly StringName Nuzzle = "parameters/Pet/blend_amount";
    private static readonly StringName Giggle = "parameters/Tickle/blend_amount";

    private static readonly StringName BallShot = "parameters/BallShot/request";
    private static readonly StringName PassageShot = "parameters/PassageShot/request";
    private static readonly StringName Nest = "parameters/NestBlend/blend_amount";
    private float _nest;
    internal void Nestle(float weight, float tucked = 0)
    {
        if (_nest == 0 && weight > 0) EndRest();
        _nest = weight;
        _pose.Pillow = weight * (1 - tucked);
        Set(Nest, weight);
    }
    public string CrossingClip { get; private set; } = "";

    internal void FollowPassage(string clip)
    {
        if (clip == CrossingClip) return;
        CrossingClip = clip;
        if (clip == "")
        {
            Set(PassageShot, (int)AnimationNodeOneShot.OneShotRequest.FadeOut);
            return;
        }
        var graph = (AnimationNodeBlendTree)TreeRoot;
        ((AnimationNodeAnimation)graph.GetNode("PassageClip")).Animation = clip;
        Set(PassageShot, (int)AnimationNodeOneShot.OneShotRequest.Fire);
    }

    private readonly TurnPose _pose = new();
    private float _speed;
    private float _targetSpeed;
    private float _turn;

    public override void _Ready()
    {
        var skeleton = (Skeleton3D)GetNode(RootNode).FindChild("Skeleton3D", true, false);
        _pose.Skull = skeleton.FindBone("Skull");
        skeleton.AddChild(_pose);
    }

    // Only the scene moves the pet. Turn is a signed steering input in [-1, 1].
    public void SetPace(float speed, float turn)
    {
        if (_targetSpeed == 0 && speed > 0)
            Set(Reaction, (int)AnimationNodeOneShot.OneShotRequest.FadeOut);

        _targetSpeed = Mathf.Max(0, speed);
        _turn = Mathf.Clamp(turn, -1, 1);
    }

    internal void BlendTouch(float nuzzle, float giggle)
    {
        Set(Nuzzle, nuzzle);
        Set(Giggle, giggle);
    }

    public void PlayReaction(string clip)
    {
        if (clip is "Settle" or "StretchYawn" or "CurlUp")
        {
            var graph = (AnimationNodeBlendTree)TreeRoot;
            ((AnimationNodeAnimation)graph.GetNode("Settle")).Animation = clip;
            Set(Reaction, (int)AnimationNodeOneShot.OneShotRequest.Fire);
        }
        else if (clip.StartsWith("Ball", System.StringComparison.Ordinal))
        {
            var graph = (AnimationNodeBlendTree)TreeRoot;
            ((AnimationNodeAnimation)graph.GetNode("BallClip")).Animation = clip;
            Set(BallShot, (int)AnimationNodeOneShot.OneShotRequest.Fire);
        }
    }

    internal void Wake()
    {
        var graph = (AnimationNodeBlendTree)TreeRoot;
        ((AnimationNodeAnimation)graph.GetNode("Settle")).Animation = "WakeStretch";
        Set(Reaction, (int)AnimationNodeOneShot.OneShotRequest.Fire);
    }

    internal void EndPlay() => Set(BallShot, (int)AnimationNodeOneShot.OneShotRequest.FadeOut);
    internal void EndRest() => Set(Reaction, (int)AnimationNodeOneShot.OneShotRequest.FadeOut);

    public override void _PhysicsProcess(double delta)
    {
        _pose.Turn = Mathf.MoveToward(_pose.Turn, _turn, 5f * (float)delta);
        if (_speed == _targetSpeed)
            return;

        _speed = Mathf.MoveToward(_speed, _targetSpeed, 2.4f * (float)delta);
        float slow = Mathf.Clamp(Mathf.InverseLerp(Explore, Crawl, _speed), 0, 1);
        float fast = Mathf.Clamp(Mathf.InverseLerp(Crawl, Chase, _speed), 0, 1);
        float stride = Mathf.Lerp(Mathf.Lerp(ShortStep, NormalStep, slow), LongStep, fast);

        // At low speeds blending with Idle shortens the step at a fixed cadence.
        Set(Weight, Mathf.Min(_speed / Explore, 1));
        Set(Pace, slow + fast);
        Set(Cadence, Mathf.Max(_speed, Explore) / stride);
        if (_speed == 0 && _nest == 0)
            PlayReaction("Settle");
    }

    private partial class TurnPose : SkeletonModifier3D
    {
        public int Skull { get; set; }
        public float Turn { get; set; }
        public float Pillow { get; set; }

        public override void _ProcessModificationWithDelta(double delta)
        {
            if (Turn == 0 && Pillow == 0)
                return;

            var skeleton = GetSkeleton();
            // Slide the awake head along the pillow so the near cheek clears the shoulder.
            if (Pillow > 0)
            {
                var offset = new Vector3(-.12f, -.14f, .04f) * Pillow;
                skeleton.SetBonePosePosition(Skull, skeleton.GetBonePosePosition(Skull) + offset);
            }
            if (Turn == 0) return;
            int parent = skeleton.GetBoneParent(Skull);
            var up = skeleton.GetBoneGlobalPose(parent).Basis.Inverse() * Vector3.Up;
            var yaw = new Quaternion(up.Normalized(), -Turn * 0.18f);
            skeleton.SetBonePoseRotation(Skull, yaw * skeleton.GetBonePoseRotation(Skull));
        }
    }
}
