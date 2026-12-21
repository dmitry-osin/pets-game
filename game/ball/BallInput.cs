using Godot;
using Pets.Rules;

namespace Pets;

public partial class BallInput : Node
{
    [Export] public Material Highlight { get; set; } = null!;
    private BallBody _body = null!;
    private MeshInstance3D _mesh = null!;
    private Camera3D _camera = null!;
    private Vector2 _offset;
    private float _grabHeight;

    public override void _Ready()
    {
        _body = GetParent<BallBody>();
        _mesh = _body.GetNode<MeshInstance3D>("RedBall/StarBall");
        _camera = _body.GetParent<LocationView>().Stage.Camera;
    }

    internal void Press(Vector2 point)
    {
        _offset = _camera.UnprojectPosition(_mesh.GlobalPosition) - point;
        _mesh.MaterialOverlay = Highlight;
        _grabHeight = _body.GlobalPosition.Y;
        _body.Catch();
    }

    internal void Preview(Intent intent, bool moved, Vector2 point)
    {
        if (moved)
            Follow(Center(point));
        else if (intent == Intent.Held)
            _body.PreparePop();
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
        // Keep the grab on the same ray while lowering the ball onto the grass.
        Vector3 At(float height) => new Plane(Vector3.Up, height).IntersectsRay(origin, ray)
            ?? _camera.ProjectPosition(screen, 10);
        var hand = At(Mathf.Max(0.94f, _grabHeight));
        var drop = At(_body.Radius);
        // A ray near the camera can hit the front fence before the hand plane.
        float front = _body.Front;
        if (hand.Z > front && drop.Z < front)
            hand = drop.Lerp(hand, (front - drop.Z) / (hand.Z - drop.Z));
        _body.Drag(hand, drop);
    }

    internal void Release(Intent intent, bool moved, Vector2 point, Vector2 velocity)
    {
        var action = BallGesture.Release(intent, moved, velocity.Length());
        var center = moved ? Center(point) : _camera.UnprojectPosition(_mesh.GlobalPosition);
        if (moved && action != BallAction.Cancel)
            Follow(center);
        _mesh.MaterialOverlay = null;
        _body.Release(action, center, action == BallAction.Throw ? velocity : Vector2.Zero);
    }
}
