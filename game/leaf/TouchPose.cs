using Godot;

namespace Pets;

// Applied after steering so the roll follows the current bend of the spine.
internal partial class TouchPose : SkeletonModifier3D
{
    private readonly record struct Link(int Body, int Left, int Right);
    private readonly Link[] _links = new Link[5];
    private float _direction = 1;
    private bool _rolling;
    private int _skull, _left, _right;
    private static readonly Vector3 LocalFront = new Vector3(-0.875f, -0.484f, 0).Normalized();

    public float Nuzzle, Stretch, Giggle, Lean, Roll;
    public float Spring, Tilt, Sneeze;
    public int Variation, Side;
    public float Phase { get; private set; }

    public override void _Ready()
    {
        var rig = GetSkeleton();
        for (int i = 0; i < _links.Length; i++)
        {
            string id = $"{i + 1:00}";
            _links[i] = new(rig.FindBone("Body" + id), rig.FindBone("Step" + id + "L"), rig.FindBone("Step" + id + "R"));
        }
        _skull = rig.FindBone("Skull");
        _left = rig.FindBone("AntennaL");
        _right = rig.FindBone("AntennaR");
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        if (Nuzzle + Stretch + Giggle + Roll + Tilt + Sneeze + Mathf.Abs(Spring) == 0)
        {
            _rolling = false;
            return;
        }

        Phase = (Phase + (float)delta * Mathf.Tau) % Mathf.Tau;
        var rig = GetSkeleton();
        // Keep the face clear of the grass while the torso rolls underneath.
        var head = rig.GetBoneGlobalPose(_skull);
        var front = rig.GetBoneGlobalPose(_links[0].Body);
        var axis = (front.Basis * LocalFront) with { Y = 0 };
        axis = axis.Normalized();
        // Choose the camera-facing side once, even on a curved route.
        var right = GetViewport().GetCamera3D()?.GlobalBasis.X ?? Vector3.Right;
        if (!_rolling && Roll > 0)
        {
            var middle = rig.GetBoneGlobalPose(_links[2].Body).Basis * LocalFront;
            _direction = middle.Dot(right) > 0 ? -1 : 1;
        }
        _rolling = Roll > 0;
        for (int i = 0; i < _links.Length; i++)
            Twist(rig, i);

        head.Origin += right * (Nuzzle * Lean * 0.21f);
        // Lead the roll with the chin before the front paws swing past it.
        head.Origin += axis * (0.10f * Stretch + 0.45f * Mathf.SmoothStep(0, 0.50f, Roll));
        head.Origin.Y += 0.055f * Stretch - 0.35f * Roll - 0.065f * Sneeze;
        float tilt = -0.72f * Roll * _direction + 0.18f * Tilt * Side + 0.09f * Stretch * Variation;
        tilt += Nuzzle * Variation * 0.14f;
        float yaw = Stretch * (0.14f + 0.09f * Variation) * (1 - Mathf.Cos(Phase)) * 0.5f;
        head.Basis *= Basis.FromEuler(new Vector3(0.31f * Sneeze - 0.46f * Roll, tilt, yaw));
        rig.SetBoneGlobalPose(_skull, head);
        if (Spring != 0)
        {
            int tip = Side > 0 ? _left : _right;
            var flick = new Quaternion(Vector3.Up, Side * Spring * 1.08f);
            rig.SetBonePoseRotation(tip, flick * rig.GetBonePoseRotation(tip));
        }
    }

    private void Twist(Skeleton3D rig, int index)
    {
        var link = _links[index];
        var pose = rig.GetBoneGlobalPose(link.Body);
        var center = pose.Origin;
        float wave = Mathf.Sin(Phase - index * 1.07f);
        float angle = Roll * 2.67f * _direction + Giggle * 0.16f * wave;
        var axis = (pose.Basis * LocalFront).Normalized();
        var spin = new Basis(axis, angle);
        pose.Basis = spin * pose.Basis;
        pose.Origin += axis * ((2 - index) * 0.03f * Stretch);
        pose.Origin.Y -= 0.064f * Roll;
        pose.Origin.Y += (1 + wave) * 0.032f * Stretch + 0.08f * Mathf.Sin(Roll * Mathf.Pi);
        rig.SetBoneGlobalPose(link.Body, pose);
        float kick = Phase * 2 - index * 0.94f + Variation;
        // Give the tucked paws room on a bend. The third segment has no feet.
        var target = index == 1 ? pose.Origin - axis * (0.09f * Roll) : pose.Origin;
        Paw(rig, link.Left, center, target, spin, axis, kick);
        Paw(rig, link.Right, center, target, spin, axis, kick + Mathf.Pi);
    }

    private void Paw(Skeleton3D rig, int bone, Vector3 center, Vector3 target, Basis spin, Vector3 axis, float kick)
    {
        var pose = rig.GetBoneGlobalPose(bone);
        var offset = pose.Origin - center;
        float reach = 0.09f;
        if (Roll > 0 && (bone == _links[0].Left || bone == _links[0].Right))
        {
            // Fold the front pair towards the chest in the segment's local frame.
            float side = bone == _links[0].Left ? 1 : -1;
            var tucked = axis.Cross(Vector3.Up) * (side * 0.21f) - Vector3.Up * 0.38f - axis * 0.02f;
            offset = offset.Lerp(tucked, Mathf.SmoothStep(0, 0.62f, Roll));
            reach = 0.036f;
        }
        float drive = Roll * (0.38f + 0.62f * Giggle);
        var pedal = reach * axis * Mathf.Sin(kick) + 0.055f * Vector3.Up * Mathf.Cos(kick);
        pose.Origin = target + spin * offset + drive * pedal;
        pose.Origin.Y = Mathf.Max(pose.Origin.Y, rig.GetBoneGlobalRest(bone).Origin.Y);
        pose.Basis = spin * pose.Basis;
        rig.SetBoneGlobalPose(bone, pose);
    }
}
