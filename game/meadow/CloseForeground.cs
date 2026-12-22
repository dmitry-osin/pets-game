using Godot;
using System.Collections.Generic;

namespace Pets;

// Fade whole props together, including the fruit and the basket handle.
// Their transforms, collisions and animation continue to belong to the meadow.
internal sealed class CloseForeground
{
    private readonly List<MeshInstance3D> _blockers = [];

    private readonly List<MeshInstance3D> _visitors = [];
    private BallBody? _ball;
    private Vector3 _focus, _right, _toward;
    private BasketView? _hiddenBasket;

    // Prime the transparent variants under the greeting's opening shade.
    // Only the initial scene needs this pass, even when the child restarts.
    internal static void PrepareFirstFrame(LocationView meadow)
    {
        if (DisplayServer.GetName() == "headless")
            return;

        const float initialFade = 0.005f;
        var prepared = new List<MeshInstance3D>();
        string[] groups = ["PlayArea/Obstacles", "Basket", "Cup", "Ball", "Visitors",
            "Background", "Scenery", "House", "Foliage"];
        foreach (var group in groups)
        {
            if (meadow.GetNodeOrNull(group) is not { } root) continue;
            foreach (MeshInstance3D mesh in root.FindChildren("*", "MeshInstance3D", true, false))
            {
                if (mesh.Transparency != 0)
                    continue;

                mesh.Transparency = initialFade;
                prepared.Add(mesh);
            }
        }

        RenderingServer.FramePostDraw += Restore;
        meadow.TreeExiting += Restore;

        void Restore()
        {
            RenderingServer.FramePostDraw -= Restore;
            meadow.TreeExiting -= Restore;
            foreach (var mesh in prepared)
                if (GodotObject.IsInstanceValid(mesh) && mesh.Transparency == initialFade)
                    mesh.Transparency = 0;
        }
    }

    public void Select(LocationView meadow, Vector3 focus, float yaw)
    {
        _blockers.Clear();
        var right = Vector3.Right.Rotated(Vector3.Up, yaw);
        var toward = Vector3.Back.Rotated(Vector3.Up, yaw);

        bool InFront(Node3D prop, float radius)
        {
            var offset = prop.GlobalPosition - focus;
            return offset.Dot(toward) > 0.18f && Mathf.Abs(offset.Dot(right)) < 1.28f + radius;
        }

        if (meadow.Area.GetNodeOrNull("Obstacles") is { } obstacles)
            foreach (CollisionShape3D prop in obstacles.GetChildren())
                if (InFront(prop, ((CylinderShape3D)prop.Shape).Radius)) Add(prop);

        _hiddenBasket = null;
        if (meadow.Food is { } food)
        {
            var basket = food.Basket;
            if (InFront(basket, 0.6f))
            {
                _hiddenBasket = basket;
                Add(basket.GetNode<Node3D>("Willow"));
            }
            foreach (var apple in basket.Outside)
                if (InFront(apple, 0.25f)) Add(apple);
            if (InFront(food.Cup.Model, CupView.Radius)) Add(food.Cup);
        }
        _ball = meadow.Ball;
        _visitors.Clear();
        if (meadow.Guests is { } guests)
            foreach (MeshInstance3D mesh in guests.FindChildren("*", "MeshInstance3D", true, false))
                _visitors.Add(mesh);
        (_focus, _right, _toward) = (focus, right, toward);

        foreach (string group in new[] { "Background", "Scenery", "House", "Foliage" })
            if (meadow.GetNodeOrNull(group) is { } root) CollectScenery(root);
    }

    private void CollectScenery(Node group)
    {
        foreach (MeshInstance3D part in group.FindChildren("*", "MeshInstance3D", true, false))
        {
            // Folded petals can cross the edge of the close-up while it is open.
            if (part.GetParent().IsInGroup("blossoms")) continue;
            var bounds = part.GlobalTransform * part.GetAabb();
            if (bounds.End.Y <= 0.2f)
                continue;

            var offset = bounds.GetCenter() - _focus;
            float radius = Mathf.Max(bounds.Size.X, bounds.Size.Z) / 2;
            bool rosette = part.IsInGroup("blossoms");
            if (rosette) radius += .4f;
            if (offset.Dot(_toward) <= .18f || Mathf.Abs(offset.Dot(_right)) >= 1.28f + radius) continue;
            _blockers.Add(part);
            if (rosette) Add(part);
        }
    }

    private void Add(Node3D group)
    {
        foreach (MeshInstance3D part in group.FindChildren("*", "MeshInstance3D", true, false))
            _blockers.Add(part);
    }

    internal void Clear()
    {
        Fade(0);
        _visitors.Clear();
        _ball = null;
        _hiddenBasket = null;
    }

    public void FadeMoving(float blend)
    {
        _ball?.Fade(blend * Occlusion(_ball.GlobalPosition, _ball.Radius));
        foreach (var mesh in _visitors)
            mesh.Transparency = blend * Occlusion(mesh.GlobalPosition, 0.6f);
    }

    private float Occlusion(Vector3 position, float radius)
    {
        var offset = position - _focus;
        float depth = Mathf.SmoothStep(0, 0.18f, offset.Dot(_toward));
        float side = Mathf.Abs(offset.Dot(_right)) - radius;
        return depth * (1 - Mathf.SmoothStep(1.28f, 1.48f, side));
    }

    public void Fade(float blend)
    {
        float fade = Mathf.SmoothStep(0.12f, 0.72f, blend);
        FadeMoving(fade);
        _hiddenBasket?.FadeContents(fade);
        foreach (var mesh in _blockers)
            mesh.Transparency = fade;
        if (blend == 0)
            _blockers.Clear();
    }
}
