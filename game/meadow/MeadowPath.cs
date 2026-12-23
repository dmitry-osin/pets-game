using Godot;
using System;
using System.Collections.Generic;
using Obstacle = Pets.PlayArea.Obstacle;

namespace Pets;

// Visibility graph for the four round footprints on the lawn. Check whole
// chords, including the entry and exit, so even a short cut clears every prop.
internal static class MeadowPath
{
    internal static Vector2[] Find(Vector2 start, Vector2 goal, Vector2 limits,
        Obstacle[] obstacles, float radius, float front)
    {
        if (Clear(start, goal, obstacles, radius))
            return [goal];

        var points = new List<Vector2> { start, goal };
        const int sides = 32;
        foreach (var (center, size) in obstacles)
        {
            float reach = (size + radius) / Mathf.Cos(Mathf.Pi / sides) + 0.002f;
            for (int i = 0; i < sides; i++)
            {
                var point = center + Vector2.FromAngle(Mathf.Tau * i / sides) * reach;
                if (Mathf.Abs(point.X) <= limits.X && point.Y >= -limits.Y && point.Y <= limits.Y + front)
                    points.Add(point);
            }
        }

        var cost = new float[points.Count];
        Array.Fill(cost, float.PositiveInfinity);
        cost[0] = 0;
        var previous = new int[points.Count];
        var open = new PriorityQueue<int, float>();
        open.Enqueue(0, 0);
        // A pocket behind props can be free but disconnected from the lawn.
        // Fall back to the closest point actually reached by the search.
        int closest = 0;
        while (open.TryDequeue(out int current, out float distance))
        {
            if (distance > cost[current])
                continue;
            if (current == 1)
                return Trace(points, previous, 1);
            if (points[current].DistanceSquaredTo(goal) < points[closest].DistanceSquaredTo(goal))
                closest = current;
            for (int next = 1; next < points.Count; next++)
            {
                float candidate = distance + points[current].DistanceTo(points[next]);
                if (candidate >= cost[next] || !Clear(points[current], points[next], obstacles, radius))
                    continue;

                cost[next] = candidate;
                previous[next] = current;
                open.Enqueue(next, candidate);
            }
        }
        return closest == 0 ? [start] : Trace(points, previous, closest);
    }

    private static Vector2[] Trace(List<Vector2> points, int[] previous, int end)
    {
        var path = new List<Vector2>();
        for (int i = end; i != 0; i = previous[i])
            path.Add(points[i]);
        path.Reverse();
        return path.ToArray();
    }

    private static bool Clear(Vector2 a, Vector2 b, Obstacle[] obstacles, float radius)
    {
        var edge = b - a;
        float length = edge.LengthSquared();
        foreach (var (center, size) in obstacles)
        {
            float t = length == 0 ? 0 : Mathf.Clamp((center - a).Dot(edge) / length, 0, 1);
            if (center.DistanceTo(a + edge * t) < size + radius - Mathf.Epsilon)
                return false;
        }
        return true;
    }
}
