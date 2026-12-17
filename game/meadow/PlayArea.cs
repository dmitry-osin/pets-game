using System;
using Godot;

namespace Pets;

public partial class PlayArea : NavigationRegion3D
{
    private readonly record struct Obstacle(Vector2 Center, float Radius);

    private Obstacle[] _obstacles = [];
    public Vector2 HalfSize { get; private set; }

    public override void _Ready()
    {
        var floor = (BoxShape3D)GetNode<CollisionShape3D>("Floor/Surface").Shape;
        HalfSize = new Vector2(floor.Size.X, floor.Size.Z) / 2;
        var shapes = GetNode<StaticBody3D>("Obstacles");
        _obstacles = new Obstacle[shapes.GetChildCount()];
        for (int i = 0; i < _obstacles.Length; i++)
        {
            var shape = shapes.GetChild<CollisionShape3D>(i);
            var position = ToLocal(shape.GlobalPosition);
            _obstacles[i] = new(new(position.X, position.Z), ((CylinderShape3D)shape.Shape).Radius);
        }
    }

    // Work on the floor plane in local metres. The caller supplies and receives world positions.
    public Vector3 NearestFree(Vector3 point, float radius) =>
        FindFree(point, radius, radius, _obstacles);

    // The static pose can overhang the lawn, but must clear the props and the resting ball.
    internal Vector3 PlacePreview(Vector3 point, Vector3 ball)
    {
        var local = ToLocal(ball);
        return FindFree(point, 1.30f, 0.30f, [.. _obstacles, new(new(local.X, local.Z), 0.43f)]);
    }

    private Vector3 FindFree(Vector3 point, float radius, float margin, Obstacle[] obstacles)
    {
        var limits = HalfSize - Vector2.One * margin;
        if (!float.IsFinite(radius) || radius < 0 || limits.X < 0 || limits.Y < 0)
            throw new ArgumentOutOfRangeException(nameof(radius));

        var local = ToLocal(point);
        var desired = new Vector2(local.X, local.Z);
        var best = desired.Clamp(-limits, limits);
        if (!IsClear(best, radius, obstacles))
            best = NearestBoundary(desired, limits, radius, obstacles);

        return ToGlobal(new Vector3(best.X, 0, best.Y));
    }

    private static bool IsClear(Vector2 point, float radius, Obstacle[] obstacles)
    {
        foreach (var obstacle in obstacles)
            if (point.DistanceTo(obstacle.Center) < obstacle.Radius + radius - Mathf.Epsilon)
                return false;
        return true;
    }

    // A clipped arc is closest at its radial projection or at an intersection.
    private static Vector2 NearestBoundary(Vector2 desired, Vector2 limits, float radius, Obstacle[] obstacles)
    {
        var best = Vector2.Zero;
        float distance = float.PositiveInfinity;
        void Consider(Vector2 candidate)
        {
            var d = candidate.DistanceSquaredTo(desired);
            if (d >= distance || candidate.Abs().X > limits.X || candidate.Abs().Y > limits.Y)
                return;
            if (IsClear(candidate, radius, obstacles))
                (best, distance) = (candidate, d);
        }

        for (int i = 0; i < obstacles.Length; i++)
        {
            var (center, size) = obstacles[i];
            float r = size + radius;
            var direction = center.DirectionTo(desired);
            Consider(center + (direction == Vector2.Zero ? Vector2.Right : direction) * r);
            AddWallIntersections(center, r, limits, Consider);
            for (int j = 0; j < i; j++)
                AddIntersections(center, r, obstacles[j], radius, Consider);
        }

        if (!float.IsFinite(distance))
            throw new InvalidOperationException("No landing point for this radius.");
        return best;
    }

    private static void AddWallIntersections(Vector2 center, float r, Vector2 limits, Action<Vector2> add)
    {
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float x = limits.X * sign;
            float y = limits.Y * sign;
            float dy = r * r - (x - center.X) * (x - center.X);
            float dx = r * r - (y - center.Y) * (y - center.Y);
            if (dy >= 0)
            {
                add(new(x, center.Y + Mathf.Sqrt(dy)));
                add(new(x, center.Y - Mathf.Sqrt(dy)));
            }
            if (dx >= 0)
            {
                add(new(center.X + Mathf.Sqrt(dx), y));
                add(new(center.X - Mathf.Sqrt(dx), y));
            }
        }
    }

    private static void AddIntersections(Vector2 center, float r, Obstacle other, float radius, Action<Vector2> add)
    {
        float s = other.Radius + radius;
        float d = center.DistanceTo(other.Center);
        if (d <= Mathf.Abs(r - s) || d > r + s)
            return;

        var axis = center.DirectionTo(other.Center);
        float along = (r * r - s * s + d * d) / (2 * d);
        var middle = center + axis * along;
        var offset = axis.Orthogonal() * Mathf.Sqrt(Mathf.Max(0, r * r - along * along));
        add(middle + offset);
        add(middle - offset);
    }
}
