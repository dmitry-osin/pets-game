using Godot;
using Pets.Rules;

namespace Pets;

public partial class BallInput : Node3D
{
    // Ball centre in screen pixels and throw velocity in shorter viewport sides per second.
    [Signal] public delegate void ResolvedEventHandler(BallAction action, Vector2 point, Vector2 velocity);

    [Export] public Material Highlight { get; set; } = null!;
    private MeshInstance3D _visual = null!;
    private Camera3D _camera = null!;
    private Vector3 _size;
    private Vector2 _offset;
    private float _squeeze;

    public override void _Ready()
    {
        _visual = GetNode<MeshInstance3D>("RedBall");
        _size = _visual.Scale;
        _camera = GetNode<Camera3D>("../Camera");
        SetProcess(false);
    }

    internal void Press(Vector2 point)
    {
        _offset = _camera.UnprojectPosition(_visual.GlobalPosition) - point;
        _visual.MaterialOverlay = Highlight;
    }

    internal void Preview(Intent intent, bool moved, Vector2 point)
    {
        if (moved)
        {
            ResetSqueeze();
            Follow(Center(point));
        }
        else if (intent == Intent.Held)
            SetProcess(true);
    }

    public override void _Process(double delta)
    {
        _squeeze = Mathf.Min(1, _squeeze + (float)delta / 0.16f);
        float t = Mathf.SmoothStep(0, 1, _squeeze);
        float height = 1 - 0.16f * t;
        float width = 1 / Mathf.Sqrt(height);
        _visual.Scale = _size * new Vector3(width, height, width);
        _visual.Position = Vector3.Up * (0.18f * t);
    }

    private Vector2 Center(Vector2 point)
    {
        var size = GetViewport().GetVisibleRect().Size;
        var margin = Vector2.One * (Mathf.Min(size.X, size.Y) * 0.06f);
        return (point + _offset).Clamp(margin, size - margin);
    }

    private void Follow(Vector2 screen)
    {
        var ray = _camera.ProjectRayNormal(screen);
        var origin = _camera.ProjectRayOrigin(screen);
        var floor = new Plane(Vector3.Up, GlobalPosition.Y);
        var hit = floor.IntersectsRay(origin, ray);
        float depth = hit.HasValue ? Mathf.Min(9.4f, -_camera.ToLocal(hit.Value).Z) : 9.4f;
        _visual.GlobalPosition = _camera.ProjectPosition(screen, depth);
    }

    internal void Release(Intent intent, bool moved, Vector2 point, Vector2 velocity)
    {
        var action = BallGesture.Release(intent, moved, velocity.Length());
        var center = moved ? Center(point) : _camera.UnprojectPosition(_visual.GlobalPosition);
        ResetSqueeze();
        _visual.MaterialOverlay = null;
        // The temporary sphere previews input only. Movement belongs to the ball body.
        _visual.Position = Vector3.Zero;
        EmitSignal(SignalName.Resolved, (int)action, center, action == BallAction.Throw ? velocity : Vector2.Zero);
    }

    private void ResetSqueeze()
    {
        SetProcess(false);
        _squeeze = 0;
        _visual.Scale = _size;
    }
}
