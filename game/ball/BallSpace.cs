using Godot;

namespace Pets;

// Use the same grass limits and prop footprints as pet and fruit placement.
internal sealed class BallSpace
{
    private readonly PlayArea _area;
    private readonly PointerRouter _pointer;
    private readonly BasketView _basket;
    private readonly Node3D[] _segments = new Node3D[6];
    private readonly PlayArea.Obstacle[] _avoid;
    private readonly float _radius;
    private readonly Vector2 _limit;
    private const int LooseProps = 5;

    internal BallSpace(Node meadow, float radius)
    {
        _area = meadow.GetNode<PlayArea>("PlayArea");
        _pointer = meadow.GetNode<PointerRouter>("PointerRouter");
        _basket = meadow.GetNode<BasketView>("Basket");
        _radius = radius;
        _limit = _area.HalfSize - Vector2.One * radius;
        _avoid = _area.PlacementBuffer(_segments.Length + LooseProps);
        var pet = meadow.GetNode("Target");
        for (int i = 0; i < _segments.Length; i++)
            _segments[i] = (Node3D)pet.FindChild(i == 0 ? "Head" : $"Body{i:00}", true, false);
    }

    internal bool WideView => _pointer.WideView;
    internal float Front => _limit.Y;
    internal Vector3 Head => _segments[0].GlobalPosition;

    internal Vector3 Clamp(Vector3 point, float ceiling) =>
        point.Clamp(new Vector3(-_limit.X, _radius, -_limit.Y), new(_limit.X, ceiling, _limit.Y));

    // The pet has input priority. Check the actual silhouette once at rest,
    // looking outwards in rings only when it would intercept the next catch.
    internal Vector3 Reachable(Vector3 point)
    {
        if (!_pointer.LeafCovers(point))
            return point;

        for (int ring = 1; ring <= 8; ring++)
        {
            for (int i = 0; i < 12; i++)
            {
                var offset = Vector3.Right.Rotated(Vector3.Up, i * Mathf.Tau / 12);
                var candidate = Landing(point + offset * (ring * _radius));
                if (!_pointer.LeafCovers(candidate))
                    return candidate;
            }
        }
        return point;
    }

    internal Vector3 Landing(Vector3 point, bool rolling = false)
    {
        int count = 0;
        void Exclude(Vector3 world, float size)
        {
            var p = _area.ToLocal(world);
            _avoid[count++] = new(new(p.X, p.Z), size);
        }
        // A rolling ball can touch the face. Keep the extra pick margin for drops.
        Exclude(Head, rolling ? 0.44f : 0.62f);
        for (int i = 1; i < _segments.Length; i++)
            Exclude(_segments[i].GlobalPosition, 0.38f);
        if (_area.DroppedCup is Vector3 cup)
            Exclude(cup, CupView.Radius);
        foreach (var apple in _basket.Outside)
            Exclude(apple.GlobalPosition, 0.25f);
        while (count < _segments.Length + LooseProps)
            _avoid[count++] = _avoid[0];
        return _area.NearestFree(point, _radius, _avoid) + Vector3.Up * _radius;
    }
}
