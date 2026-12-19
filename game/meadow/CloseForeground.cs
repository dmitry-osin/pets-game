using Godot;
using System.Collections.Generic;

namespace Pets;

// Fade whole props together, including the fruit and the basket handle.
// Their transforms, collisions and animation continue to belong to the meadow.
internal sealed class CloseForeground
{
    private readonly List<MeshInstance3D> _blockers = [];

    private readonly List<MeshInstance3D> _visitors = [];
    private BallBody _ball = null!;
    private Vector3 _focus, _right, _toward;
    private BasketView? _hiddenBasket;

    // Prime the transparent variants under the greeting's opening shade.
    // Only the initial scene needs this pass, even when the child restarts.
    internal static void PrepareFirstFrame(Meadow meadow)
    {
        if (DisplayServer.GetName() == "headless")
            return;

        const float initialFade = 0.005f;
        var prepared = new List<MeshInstance3D>();
        string[] groups = ["PlayArea/Obstacles", "Basket", "Cup", "Ball", "Visitors",
            "Background", "Scenery", "House", "Foliage"];
        foreach (var group in groups)
        {
            foreach (MeshInstance3D mesh in meadow.GetNode(group).FindChildren("*", "MeshInstance3D", true, false))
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

    public void Select(Node meadow, Vector3 focus, float yaw)
    {
        _blockers.Clear();
        var right = Vector3.Right.Rotated(Vector3.Up, yaw);
        var toward = Vector3.Back.Rotated(Vector3.Up, yaw);

        bool InFront(Node3D prop, float radius)
        {
            var offset = prop.GlobalPosition - focus;
            return offset.Dot(toward) > 0.18f && Mathf.Abs(offset.Dot(right)) < 1.28f + radius;
        }

        foreach (CollisionShape3D prop in meadow.GetNode("PlayArea/Obstacles").GetChildren())
        {
            if (InFront(prop, ((CylinderShape3D)prop.Shape).Radius))
                Add(prop);
        }

        var basket = meadow.GetNode<BasketView>("Basket");
        _hiddenBasket = InFront(basket, 0.6f) ? basket : null;
        if (_hiddenBasket != null)
            Add(basket.GetNode<Node3D>("Willow"));
        foreach (var apple in basket.Outside)
            if (InFront(apple, 0.25f))
                Add(apple);

        var cup = meadow.GetNode<CupView>("Cup");
        if (InFront(cup.Model, CupView.Radius))
            Add(cup);

        _ball = meadow.GetNode<BallBody>("Ball");
        _visitors.Clear();
        foreach (MeshInstance3D mesh in meadow.GetNode("Visitors").FindChildren("*", "MeshInstance3D", true, false))
            _visitors.Add(mesh);
        (_focus, _right, _toward) = (focus, right, toward);

        CollectScenery(meadow.GetNode("Background"));
        CollectScenery(meadow.GetNode("Scenery"));
        CollectScenery(meadow.GetNode("House"));
        CollectScenery(meadow.GetNode("Foliage"));
    }

    private void CollectScenery(Node group)
    {
        foreach (MeshInstance3D part in group.FindChildren("*", "MeshInstance3D", true, false))
        {
            var bounds = part.GlobalTransform * part.GetAabb();
            if (bounds.End.Y <= 0.2f)
                continue;

            var offset = bounds.GetCenter() - _focus;
            float radius = Mathf.Max(bounds.Size.X, bounds.Size.Z) / 2;
            if (offset.Dot(_toward) > 0.18f && Mathf.Abs(offset.Dot(_right)) < 1.28f + radius)
                _blockers.Add(part);
        }
    }

    private void Add(Node3D group)
    {
        foreach (MeshInstance3D part in group.FindChildren("*", "MeshInstance3D", true, false))
            _blockers.Add(part);
    }

    public void FadeMoving(float blend)
    {
        _ball.Fade(blend * Occlusion(_ball.GlobalPosition, _ball.Radius));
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
