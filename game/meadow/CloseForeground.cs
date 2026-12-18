using Godot;
using System.Collections.Generic;

namespace Pets;

// Fade whole props together, including the fruit and the basket handle.
// Their transforms, collisions and animation continue to belong to the meadow.
internal sealed class CloseForeground
{
    private readonly List<MeshInstance3D> _blockers = [];

    private BasketView? _hiddenBasket;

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

        var ball = meadow.GetNode<Node3D>("Ball");
        if (InFront(ball, 0.43f))
            Add(ball);

        foreach (MeshInstance3D prop in meadow.GetNode("Background").GetChildren())
        {
            var bounds = prop.GlobalTransform * prop.GetAabb();
            if (bounds.Size.Y > 0.15f && bounds.End.Y > 0.2f &&
                InFront(prop, Mathf.Max(bounds.Size.X, bounds.Size.Z) / 2))
                _blockers.Add(prop);
        }
    }

    private void Add(Node3D group)
    {
        foreach (MeshInstance3D part in group.FindChildren("*", "MeshInstance3D", true, false))
            _blockers.Add(part);
    }

    public void Fade(float blend)
    {
        float fade = Mathf.SmoothStep(0.12f, 0.72f, blend);
        _hiddenBasket?.FadeContents(fade);
        foreach (var mesh in _blockers)
            mesh.Transparency = fade;
        if (blend == 0)
            _blockers.Clear();
    }
}
