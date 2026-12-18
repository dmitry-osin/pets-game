using Godot;

namespace Pets;

public partial class MeadowCamera : Camera3D
{
    private const float ReferenceAspect = 16f / 10f;
    private const float FollowRate = 6f;
    private Node3D _target = null!;
    private Vector2 _halfSize;
    private Vector3 _home;
    private float _halfFovTangent;
    private bool _interacting;

    public void Follow(Node3D target, Vector2 halfSize)
    {
        _target = target;
        _halfSize = halfSize;
    }

    public override void _EnterTree()
    {
        if (_halfFovTangent == 0)
        {
            _home = Position;
            _halfFovTangent = Mathf.Tan(Mathf.DegToRad(Fov / 2));
        }
        GetViewport().SizeChanged += FitView;
        FitView();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= FitView;

    public void SetInteraction(bool active) => _interacting = active;

    public override void _Process(double delta)
    {
        if (_interacting)
            return;

        // The target marker and camera share the meadow coordinate system.
        var point = _target.Position;
        var offset = new Vector3(Edge(point.X / _halfSize.X) * 0.22f, 0,
            Edge(point.Z / _halfSize.Y) * 0.16f);
        Position = Position.Lerp(_home + offset, 1 - Mathf.Exp(-FollowRate * (float)delta));
    }

    private static float Edge(float value) =>
        Mathf.Sign(value) * Mathf.SmoothStep(0.55f, 1, Mathf.Abs(value));

    private void FitView()
    {
        var size = GetViewport().GetVisibleRect().Size;
        if (size.X <= 0 || size.Y <= 0)
            return;

        // Keep the 16:10 composition on narrow screens. Wider screens reveal more scenery.
        float scale = Mathf.Max(1, ReferenceAspect * size.Y / size.X);
        Fov = Mathf.RadToDeg(2 * Mathf.Atan(_halfFovTangent * scale));
    }
}
