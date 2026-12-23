using System;
using Godot;
using Pets.Rules;

namespace Pets;

public partial class PlayArea : NavigationRegion3D
{
    internal readonly record struct Obstacle(Vector2 Center, float Radius);

    private Obstacle[] _obstacles = [];
    private int _originalCount;
    internal bool AtBank { get; set; }
    internal float OpenGrassX { get; set; }
    internal bool HasForeground => OpenGrassX > 0 && !AtBank;
    private float FrontExtra => HasForeground ? MeadowPoint.FrontGrass - HalfSize.Y : 0;
    private float _routeFront;
    private static readonly Obstacle[] Bank = [new(new(0,-3.65f), 2.85f),
        new(new(-2,-2.61f),1.52f), new(new(2,-2.61f),1.52f),
        // Keep the filling station and its four drops in view from the gameplay camera.
        new(new(1.52f,-.58f),.82f)];
    public Vector2 HalfSize { get; private set; }
    internal Vector3 Gate(int direction) => GetNode<Marker3D>(direction < 0 ? "Left" : "Right").Position;

    public override void _Ready()
    {
        var floor = (BoxShape3D)GetNode<CollisionShape3D>("Floor/Surface").Shape;
        HalfSize = new Vector2(floor.Size.X, floor.Size.Z) / 2;
        var shapes = GetNodeOrNull<StaticBody3D>("Obstacles");
        if (shapes == null) return;
        _originalCount = shapes.GetChildCount();
        _obstacles = new Obstacle[_originalCount];
        for (int i = 0; i < _obstacles.Length; i++)
        {
            var shape = shapes.GetChild<CollisionShape3D>(i);
            var position = ToLocal(shape.GlobalPosition);
            _obstacles[i] = new(new(position.X, position.Z), ((CylinderShape3D)shape.Shape).Radius);
        }
    }

    // Retire the temporary meadow props in both physics and the placement solver.
    internal void Retire(string name)
    {
        var shape = GetNode<CollisionShape3D>("Obstacles/" + name);
        if (shape.Disabled) return;
        shape.Disabled = true;
        var center = new Vector2(shape.Position.X, shape.Position.Z);
        _obstacles = Array.FindAll(_obstacles, prop => prop.Center != center);
        _routeObstacles = Array.FindAll(_routeObstacles, prop => prop.Center != center);
    }

    // Work on the floor plane in local metres. The caller supplies and receives world positions.
    public Vector3 NearestFree(Vector3 point, float radius) =>
        FindFree(point, radius, radius, AtBank ? Bank : _obstacles);

    // Temporary obstacles share the same floor-space solver as fixed props.
    internal Obstacle[] PlacementBuffer(int extra)
    {
        var buffer = new Obstacle[_originalCount + extra];
        _obstacles.CopyTo(buffer, extra);
        return buffer;
    }

    internal Vector3 NearestFree(Vector3 point, float radius, Obstacle[] obstacles)
    {
        if (_obstacles.Length != _originalCount)
        {
            // Fixed-size buffers reserve trailing slots for the original furniture.
            int start = obstacles.Length - _originalCount;
            _obstacles.CopyTo(obstacles, start);
            Array.Fill(obstacles, obstacles[0], start + _obstacles.Length, _originalCount - _obstacles.Length);
        }
        return FindFree(point, radius, radius, obstacles);
    }

    // The baked region describes the small navigation agent. The pet also needs
    // clearance for its head and for the ball, which is not part of that bake.
    private const float HeadRadius = 0.69f;
    private const float Edge = 0.30f;
    private Obstacle[] _routeObstacles = [];

    private Vector3? _cupLocal;
    internal Vector3? DroppedCup
    {
        get => _cupLocal is { } local ? ToGlobal(local) : null;
        set => _cupLocal = value is { } point ? ToLocal(point) : null;
    }

    private Obstacle[] TravelObstacles(Vector3? ball, float clearance = 0)
    {
        if (AtBank) return Bank;
        if (ball == null)
        {
            if (DroppedCup is not { } dropped) return _obstacles;
            var at = ToLocal(dropped);
            return [.. _obstacles, new(new(at.X, at.Z), CupView.Radius)];
        }
        var center = ToLocal(ball.Value);
        Obstacle toy = new(new(center.X, center.Z), 0.43f + clearance);
        if (DroppedCup is not Vector3 point)
            return [.. _obstacles, toy];

        var cup = ToLocal(point);
        return [.. _obstacles, toy, new(new(cup.X, cup.Z), CupView.Radius)];
    }

    internal Vector3[] Route(Vector3 start, Vector3 requested, Vector3? ball, bool passage = false)
    {
        if (!requested.IsFinite())
            return [];

        // Leave room for the head's idle sway at the end of a route.
        bool nearBall = ball is Vector3 center && requested.DistanceTo(center with { Y = requested.Y }) < HeadRadius + 0.43f;
        _routeObstacles = TravelObstacles(ball, nearBall ? 0.035f : 0);
        // Include the first part of the bridge in the obstacle search. A ball
        // or a dropped cup can straddle the nominal end of the play area.
        var extension = passage ? new Vector2(2, 0.6f) : Vector2.Zero;
        // Keep the near corners clear of the framing bushes. The extra strip
        // belongs only to walking, not to the ball or dropped objects.
        var goal = ToLocal(requested);
        float reach = FrontExtra * (1 - Mathf.SmoothStep(OpenGrassX, HalfSize.X - Edge, Mathf.Abs(goal.X)));
        // A regular route must not take a shortcut behind the corner shrubs.
        bool near = ToLocal(start).Z > HalfSize.Y - Edge + .001f ||
            goal.Z > HalfSize.Y - Edge && reach > 0;
        _routeFront = near ? FrontExtra : 0;
        var destination = FindFree(requested, HeadRadius, Edge, _routeObstacles, extension, near ? reach : 0);
        // A rolling ball may have entered the route margin since the last step.
        // Leave its footprint before searching for a clear path across the lawn.
        var entry = FindFree(start, HeadRadius, Edge, _routeObstacles, extension, _routeFront);
        var from = ToLocal(entry);
        var to = ToLocal(destination);
        var path = MeadowPath.Find(new(from.X, from.Z), new(to.X, to.Z),
            HalfSize + extension - Vector2.One * Edge, _routeObstacles, HeadRadius, _routeFront);
        var route = Array.ConvertAll(path, p => ToGlobal(new Vector3(p.X, 0, p.Y)));
        return start.DistanceSquaredTo(entry) > 0.0001f ? [entry, .. route] : route;
    }

    // At an edge, guide the tail along the wall towards open grass so a
    // U-turn does not compress the final segment into the corner.
    internal Vector3 GuideTail(Vector3 point, float spacing)
    {
        var local = ToLocal(point);
        var limit = HalfSize - Vector2.One * Edge;
        if (local.Z < -limit.Y || local.Z > limit.Y + _routeFront)
            local.X = Mathf.MoveToward(local.X, 0, spacing);
        if (Mathf.Abs(local.X) > limit.X)
            local.Z = Mathf.MoveToward(local.Z, 0, spacing);
        return ToGlobal(local);
    }

    internal Vector3 ConstrainSegment(Vector3 point, float radius) =>
        FindFree(point, radius, Edge, _routeObstacles, front: _routeFront);

    internal readonly record struct Landing(Vector2 Center, Vector2 Limits, Obstacle[] Exclusions);

    // Each segment limits the same root translation. Intersect the permitted
    // rectangles and expand the obstacles in root space once per pickup.
    internal Landing LandingFor(ReadOnlySpan<Obstacle> segments, Vector3? ball, bool walking)
    {
        var min = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        var max = -min;
        var props = TravelObstacles(ball);
        var exclusions = new Obstacle[segments.Length * props.Length];
        int index = 0;
        foreach (var (offset, radius) in segments)
        {
            var limit = HalfSize - Vector2.One * radius;
            min = min.Max(-limit - offset);
            // A saved walk must fit the same foreground margin on re-entry.
            if (walking && HasForeground) limit.Y = MeadowPoint.FrontGrass - Edge;
            max = max.Min(limit - offset);
            foreach (var obstacle in props)
                exclusions[index++] = new(obstacle.Center - offset, obstacle.Radius + radius);
        }

        // Recenter asymmetric bounds for the same clipped-circle solver used by walking.
        var center = (min + max) / 2;
        for (int i = 0; i < exclusions.Length; i++)
            exclusions[i] = exclusions[i] with { Center = exclusions[i].Center - center };
        return new(center, (max - min) / 2, exclusions);
    }

    internal Vector3 NearestFree(Vector3 point, Landing landing)
    {
        var local = ToLocal(point);
        var desired = new Vector2(local.X, local.Z) - landing.Center;
        var p = Closest(desired, landing.Limits, 0, landing.Exclusions) + landing.Center;
        return ToGlobal(new Vector3(p.X, 0, p.Y));
    }

    private Vector3 FindFree(Vector3 point, float radius, float margin, Obstacle[] obstacles,
        Vector2 extension = default, float front = 0)
    {
        var limits = HalfSize + extension - Vector2.One * margin;
        if (!float.IsFinite(radius) || radius < 0 || limits.X < 0 || limits.Y < 0)
            throw new ArgumentOutOfRangeException(nameof(radius));

        var local = ToLocal(point);
        var desired = new Vector2(local.X, local.Z);
        var best = Closest(desired, limits, radius, obstacles, front);
        return ToGlobal(new Vector3(best.X, 0, best.Y));
    }

    private static Vector2 Closest(Vector2 desired, Vector2 limits, float radius, Obstacle[] obstacles, float front = 0)
    {
        var best = desired.Clamp(-limits, limits + Vector2.Down * front);
        return IsClear(best, radius, obstacles) ? best : NearestBoundary(desired, limits, radius, obstacles, front);
    }

    private static bool IsClear(Vector2 point, float radius, Obstacle[] obstacles)
    {
        foreach (var obstacle in obstacles)
            if (point.DistanceTo(obstacle.Center) < obstacle.Radius + radius - Mathf.Epsilon)
                return false;
        return true;
    }

    // A clipped arc is closest at its radial projection or at an intersection.
    private static Vector2 NearestBoundary(Vector2 desired, Vector2 limits, float radius, Obstacle[] obstacles, float front)
    {
        var best = Vector2.Zero;
        float distance = float.PositiveInfinity;
        void Consider(Vector2 candidate)
        {
            var d = candidate.DistanceSquaredTo(desired);
            if (d >= distance || Mathf.Abs(candidate.X) > limits.X || candidate.Y < -limits.Y || candidate.Y > limits.Y + front)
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
            AddWallIntersections(center, r, limits, front, Consider);
            for (int j = 0; j < i; j++)
                AddIntersections(center, r, obstacles[j], radius, Consider);
        }

        if (!float.IsFinite(distance))
            throw new InvalidOperationException("No landing point for this radius.");
        return best;
    }

    private static void AddWallIntersections(Vector2 center, float r, Vector2 limits, float front, Action<Vector2> add)
    {
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float x = limits.X * sign;
            float y = sign < 0 ? -limits.Y : limits.Y + front;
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
