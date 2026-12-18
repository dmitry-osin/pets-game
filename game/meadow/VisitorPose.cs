using Godot;

namespace Pets;

// All pivots are in model space. The three visitors face +Z in the meadow.
internal sealed class VisitorPose
{
    internal Node3D Root { get; }
    private readonly Node3D _left, _right;
    private readonly Node3D? _coverL, _coverR, _feetL, _feetR;

    internal VisitorPose(Node3D root)
    {
        Root = root;
        string model = $"Morning{root.Name}/{root.Name}";
        _left = root.GetNode<Node3D>(model + "WingL");
        _right = root.GetNode<Node3D>(model + "WingR");
        if (root.Name != "Ladybug") return;
        _coverL = root.GetNode<Node3D>(model + "ShellL");
        _coverR = root.GetNode<Node3D>(model + "ShellR");
        _feetL = root.GetNode<Node3D>(model + "FeetL");
        _feetR = root.GetNode<Node3D>(model + "FeetR");
    }

    private void Wings(float lift, float fold = 0)
    {
        _left.Rotation = new(0, -fold, -lift);
        _right.Rotation = new(0, fold, lift);
    }

    internal void Crawl(float time, float open, float walking)
    {
        float stride = walking * Mathf.Sin(time * 17);
        _feetL!.Rotation = new(stride * 0.21f, 0, stride * 0.27f);
        _feetR!.Rotation = new(-stride * 0.21f, 0, -stride * 0.27f);
        _coverL!.Rotation = Vector3.Up * (0.73f * open);
        _coverR!.Rotation = -_coverL.Rotation;
        Wings(open * (0.64f + 0.51f * Mathf.Sin(time * 48)), Mathf.Lerp(1.39f, 0.12f, open));
        Root.Rotation = new(0.06f * open, 0.53f + 0.21f * Mathf.Sin(time * 2), 0.054f * stride);
    }

    internal void Hover(float time, float bank)
    {
        Wings(0.43f + 0.81f * Mathf.Sin(time * 66));
        Root.Rotation = new(-0.14f + 0.085f * Mathf.Sin(time * 6), bank * 0.77f, -bank * 0.32f);
    }

    internal void Perch(float time, float flying)
    {
        Wings(Mathf.Lerp(-1.35f, 0.88f * Mathf.Sin(time * 30), flying));
        float tilt = (1 - flying) * Mathf.Sin(time * 4);
        Root.Rotation = new(0.047f * tilt - 0.18f * flying, 0.41f + 0.22f * Mathf.Sin(time * 2), 0.04f * tilt);
    }
}
