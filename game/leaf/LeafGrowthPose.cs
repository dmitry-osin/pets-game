using Godot;
using Pets.Rules;

namespace Pets;

// Runs after locomotion, play and touch. Move feet with their segment, including
// the invisible middle step markers. All interaction markers keep their bone parents.
internal partial class LeafGrowthPose : SkeletonModifier3D
{
    private readonly int[] _segments = new int[5], _left = new int[5], _right = new int[5];
    private int _head, _a, _b;
    internal MeshInstance3D? WavePaw;
    internal BodyForm Form = Growth.At(7).Body;

    public override void _Ready()
    {
        var rig = GetSkeleton();
        for (int i=0;i<5;i++)
        {
            _segments[i] = rig.FindBone($"Body{i+1:00}");
            _left[i] = rig.FindBone($"Step{i+1:00}L");
            _right[i] = rig.FindBone($"Step{i+1:00}R");
        }
        _head = rig.FindBone("Skull");
        _a = rig.FindBone("AntennaL");
        _b = rig.FindBone("AntennaR");
    }

    internal static Vector3 ShiftFrom(Vector3 first, Vector3 center, BodyForm form) =>
        ((center - first) * (form.Spacing - 1)) with { Y = 0 };

    public override void _ProcessModificationWithDelta(double delta)
    {
        var rig = GetSkeleton();
        var first = rig.GetBoneGlobalPose(_segments[0]).Origin;
        for (int i=1;i<5;i++)
        {
            var offset = ShiftFrom(first, rig.GetBoneGlobalPose(_segments[i]).Origin, Form);
            Shift(_segments[i],offset);
            Shift(_left[i],offset);
            Shift(_right[i],offset);
        }
        if (WavePaw != null)
        {
            // Keep the separate waving paw outside the cheek. The folded paw
            // on the continuous mesh stays tucked beneath the shoulder.
            var paw = rig.GetBoneGlobalPose(_left[0]);
            float raised = Mathf.SmoothStep(.035f,.34f,paw.Origin.Y-first.Y);
            WavePaw.Layers = raised > 0 ? 1u : 0u;
            if (raised > 0)
            {
                paw.Origin += new Vector3(-.218f,-.275f,-.115f)*raised;
                paw.Basis = paw.Basis.Scaled(Vector3.One*raised);
                rig.SetBoneGlobalPose(_left[0],paw);
            }
        }
        var skull = rig.GetBoneGlobalPose(_head);
        skull.Origin += (skull.Origin-first).Normalized()*(Form.Head-1)*.52f;
        skull.Basis = skull.Basis.Scaled(Vector3.One*Form.Head);
        rig.SetBoneGlobalPose(_head,skull);
        rig.SetBonePoseScale(_a,rig.GetBonePoseScale(_a)*Form.Sprouts);
        rig.SetBonePoseScale(_b,rig.GetBonePoseScale(_b)*Form.Sprouts);

        void Shift(int index,Vector3 shift)
        {
            var pose = rig.GetBoneGlobalPose(index);
            pose.Origin += shift;
            rig.SetBoneGlobalPose(index,pose);
        }
    }
}
