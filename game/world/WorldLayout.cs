using Godot;
using Pets.Rules;
using System;
using System.Collections.Generic;

namespace Pets;

// Unroll the ring along the camera rail. Keep the active floor at the origin so
// picking, local physics, the walking solver and stored poses keep their units.
public partial class WorldLayout : Node3D
{
    internal const float Pitch = 16;
    private Node3D _shortcut = null!;
    internal bool Direct { get; set; }
    private const float GateX = 4;
    private const float FlatPart = 0.13f;
    internal bool HasGrove { get; private set; }
    internal int Count => WorldRoute.AddressCount(HasGrove);
    internal int KitchenSlot => HasGrove ? 3 : 2;
    private float Lap => Count * Pitch;
    private LocationView[] _places = [];
    private Vector3[] _centres = [];
    private Node3D[] _links = [];
    internal IEnumerable<Location> Addresses
    {
        get { for (int i = 0; i < Count; i++) yield return (Location)i; }
    }

    internal void IncludeGrove()
    {
        HasGrove = true;
        AddChild(GD.Load<PackedScene>("res://grove/Grove.tscn").Instantiate<GroveView>());
    }
    private Node3D _spring = null!;
    private Atmosphere _air = null!;
    private readonly List<(Node3D Node, float X, float Height)> _wings = [];
    internal SceneResidency Residency { get; private set; } = null!;
    internal Vector3 Origin { get; private set; }
    internal float InteriorBlend { get; private set; }

    public LocationView Resolve(Location place) => _places[(int)place];
    private Location Place(int index) => (Location)Mathf.PosMod(index + (int)Location.Meadow, Count);
    internal Vector3 Centre(Location place) => _centres[(int)place];

    public override void _Ready()
    {
        _places = new LocationView[Count];
        _centres = new Vector3[Count];
        _links = new Node3D[Count];
        foreach (Location place in Addresses)
        {
            var view = place == Location.Meadow ? GetNode<LocationView>("../Meadow") : GetNode<LocationView>(place.ToString());
            _places[(int)place] = view;
            // The meadow's near daisies project farther into the lawn than the garden trim.
            if (MeadowPoint.HasGrass(place))
                view.Area.OpenGrassX = place == Location.Meadow ? 2.0f : 3.1f;
            _centres[(int)place] = view.Position + (HasGrove && place != Location.Meadow ? Vector3.Right * Pitch : Vector3.Zero);
        }
        var meadow = Resolve(Location.Meadow);
        _air = meadow.GetNode<Atmosphere>("Atmosphere");
        _spring = GetNode<Node3D>("Spring");
        foreach (string group in new[] { "Scenery", "Background", "Foliage/Shrubs", "Foliage/Flowers" })
        foreach (Node3D prop in meadow.GetNode(group).GetChildren())
        {
            if (Mathf.Abs(prop.Position.X) >= 4.3f && (prop.Position.Z > -3.1f || prop.Position.X > 10))
                _wings.Add((prop, prop.Position.X, prop.Position.Y));
        }
        var interior = meadow.GetNode<Node3D>("House/Cottage/Interior");
        interior.Hide();
        var sets = new ToySets(interior);
        for (int i = 0; i < Count; i++)
        {
            var place = Place(i);
            if (place == Location.Grove) GroveView.Furnish(Resolve(place).GetNode<Node3D>("Scenery"), sets);
            else if (i > 0) sets.Furnish(place, Resolve(place).GetNode<Node3D>("Scenery"));
            var link = new Node3D { Name = place + "Path" };
            AddChild(link);
            _links[i] = link;
            sets.Bridge(link, Path(place, Place(i + 1)), place);
            if (place == Location.Studio)
                sets.Veranda(link, Path(Location.Studio, Location.Pots), Path(Location.Pots, Location.Studio));
        }
        _shortcut = new Node3D { Name = "KitchenShortcut" };
        AddChild(_shortcut);
        sets.Bridge(_shortcut, Path(Location.Meadow, Location.Kitchen), Location.Meadow);
        Residency = new(this);
        Settle(Location.Meadow);
    }

    // Both ends are authored just inside walkable bounds. The two sides of the
    // spring share the same span. A kitchen shortcut passes below the bedroom.
    public Vector3[] Path(Location from, Location to)
    {
        bool uphill = from == Location.Pots && to == Location.Studio;
        bool direct = from == Location.Meadow && to == Location.Kitchen;
        if (from == Location.Kitchen && to == Location.Meadow || !uphill && WorldRoute.Step(to, 1, HasGrove) == from)
        {
            var reversed = Path(to, from);
            Array.Reverse(reversed);
            return reversed;
        }
        if (uphill)
        {
            var steps = Path(to, from);
            Array.Reverse(steps);
            for (int i = 0; i < steps.Length; i++) steps[i].Z *= -1;
            return steps;
        }
        if (!direct && WorldRoute.Step(from, 1, HasGrove) != to) return [];
        var a = Centre(from) + Resolve(from).Area.Gate(1);
        var b = Centre(to) + Resolve(to).Area.Gate(-1);
        if (to == Location.Meadow) b.X += Lap;
        float bend = direct ? 3.2f : from switch
        {
            Location.Meadow => 1.65f,
            Location.Bedroom => -0.75f,
            Location.Studio => 1.48f,
            Location.Orchard => -0.8f,
            _ => 0.48f
        };
        int count = direct ? 72 : 24;
        var path = new Vector3[count + 1];
        for (int i = 0; i <= count; i++)
        {
            float t = (float)i / count;
            float u = Mathf.SmoothStep(FlatPart, 1 - FlatPart, t);
            float curve = Mathf.Sin(Mathf.Pi * t);
            path[i] = new(Mathf.Lerp(a.X, b.X, t), Mathf.Lerp(a.Y, b.Y, u),
                Mathf.Lerp(a.Z, b.Z, u) + bend * curve * curve);
        }
        return path;
    }

    public bool Reachable(Location from, Location to)
    {
        var path = Path(from, to);
        if (path.Length == 0) return false;
        int direction = Mathf.Sign(path[^1].X - path[0].X);
        bool Clear(Location place, int side)
        {
            var area = Resolve(place).Area;
            var gate = area.ToGlobal(area.Gate(side));
            var points = area.Route(area.GlobalPosition, gate, Resolve(place).Ball?.GlobalPosition);
            return points.Length != 0 && points[^1].DistanceTo(gate) < 0.01f;
        }
        return Clear(from, direction) && Clear(to, -direction);
    }

    internal float Floor(float x)
    {
        int i = Direct ? 0 : Mathf.FloorToInt(x / Pitch);
        int j = Direct ? KitchenSlot : i + 1;
        float t = Mathf.InverseLerp(i * Pitch + GateX, j * Pitch - GateX, x);
        float blend = Mathf.SmoothStep(FlatPart, 1 - FlatPart, t);
        return Mathf.Lerp(Centre(Place(i)).Y, Centre(Place(j)).Y, blend);
    }

    internal string PoseAt(Vector3 front)
    {
        if (Direct) return "";
        float x = Mathf.PosMod(Origin.X + front.X, Lap);
        float at = x % Pitch;
        if (at < 4.7f || at > 12.35f) return "";
        return Place((int)(x / Pitch)) switch
        {
            Location.Bedroom => "StepStair",
            Location.Studio => front.Z >= 0 ? "SlideLeaf" : "StepStair",
            _ => ""
        };
    }

    // Only the feet follow the individual treads. The body and camera follow
    // the continuous profile to avoid a vertical jolt at every riser.
    internal float Support(Vector3 point)
    {
        float x = Origin.X + point.X;
        if (PoseAt(point) == "StepStair")
            x = (Mathf.Floor(x * 3) + 0.5f) / 3;
        return Floor(x) - Origin.Y;
    }

    // Include the local entry and exit paths so a toy or a shrub cannot be cut through.
    internal Vector3[] Leg(Vector3 front, int to, int direction)
    {
        var result = new List<Vector3>(40);
        var destination = Place(to);
        int step = Direct ? KitchenSlot : 1;
        var start = Place(to - direction * step);
        float endX = to * Pitch;
        float startX = endX - direction * Pitch * step;
        var span = Path(start, destination);
        // Reversing on the leaf or on the stairs keeps the same support
        // until the pet can step onto the landing.
        if (start is Location.Pots or Location.Studio && destination is Location.Pots or Location.Studio &&
            Mathf.Abs(front.Z) > 0.08f && Mathf.Abs(front.X - startX) is > 5.2f and < 10.8f &&
            Mathf.Sign(front.Z) != direction)
            for (int i = 0; i < span.Length; i++) span[i].Z *= -1;
        float shift = startX + direction * GateX - span[0].X;
        int first = start == Location.Meadow ? 5 : 0;
        int last = span.Length - 1 - (destination == Location.Meadow ? 5 : 0);
        var gate = span[first] + Vector3.Right * shift;
        if ((gate.X - front.X) * direction > 0)
            Walk(start, startX, front, gate - new Vector3(startX, Centre(start).Y, 0));
        for (int i = first + 1; i <= last; i++)
        {
            var next = span[i] + Vector3.Right * shift;
            if ((next.X - front.X) * direction > 0.001f) result.Add(next);
        }
        var entry = result.Count == 0 ? front : result[^1];
        Walk(destination, endX, entry, new Vector3(direction * 0.78f, 0, 0.45f));
        return result.ToArray();

        void Walk(Location place, float centre, Vector3 at, Vector3 goal)
        {
            var view = Resolve(place);
            var area = view.Area;
            var origin = new Vector3(centre, Centre(place).Y, 0);
            var points = area.Route(area.ToGlobal(at - origin), area.ToGlobal(goal), view.Ball?.GlobalPosition, passage: true);
            foreach (var point in points)
            {
                var world = origin + area.ToLocal(point);
                result.Add(world with { Y = Floor(world.X) });
            }
        }
    }

    internal float BankX => Pitch * (Count - 1.5f);
    private Node3D? _shifted;

    internal void Settle(Location location, bool spring = false)
    {
        Direct = false;
        Frame(spring ? BankX : Centre(location).X);
        // Keep the side's local play surface at the origin while the background
        // follows the camera. The bank does not create a separate inventory.
        if (spring)
        {
            var active = Resolve(location);
            _shifted = active.GetNode<Node3D>("Scenery");
            _shifted.Position = active.Position;
            active.Position = Vector3.Zero;
        }
        Residency.Activate(location);
    }

    internal void Frame(float x)
    {
        if (_shifted != null)
        {
            _shifted.Position = Vector3.Zero;
            _shifted = null;
        }
        Origin = new(x, Floor(x), 0);
        // Keep the framing continuous through the ring seam and on reversed swipes.
        float slot = Mathf.PosMod(x,Lap)/Pitch - (HasGrove ? 1 : 0);
        InteriorBlend = Mathf.SmoothStep(.25f,.9f,slot)*(1-Mathf.SmoothStep(3.1f,3.75f,slot));
        float Offset(float at) => Mathf.PosMod(at - x + Lap / 2, Lap) - Lap / 2;
        _shortcut.Visible = Direct;
        _shortcut.Position = -Origin;
        float recess = Direct ? Mathf.SmoothStep(0, 7, Mathf.Min(x, Pitch * KitchenSlot - x)) * 8 : 0;
        for (int i = 0; i < Count; i++)
        {
            var site = Place(i);
            var view = Resolve(site);
            var centre = Centre(site);
            float dx = Offset(centre.X);
            view.Position = new(dx, centre.Y - Origin.Y, site is Location.Bedroom or Location.Grove ? -recess : 0);
            Residency.Position(site,Mathf.Abs(dx));
            float bridge = Offset(centre.X + Pitch / 2);
            _links[i].Position = new(bridge - centre.X - Pitch / 2, -Origin.Y, i < KitchenSlot ? -recess : 0);
            _links[i].Visible = Mathf.Abs(bridge) < 20;
        }
        _air.GlobalPosition = Vector3.Down * Origin.Y;
        _air.SetGroundOrigin(x, Lap);
        float bank = Offset(BankX);
        _spring.Position = new(bank, -Origin.Y, -3.05f);
        _spring.Visible = Mathf.Abs(_spring.Position.X) < 18;
        // Lower the near foliage on the side we are crossing, then restore it.
        float meadow = Offset(0);
        foreach (var (node, side, height) in _wings)
        {
            float reach = Mathf.Max(0, -meadow * Mathf.Sign(side));
            node.Position = node.Position with { Y = height - 7 * Mathf.SmoothStep(0, 4.5f, reach) };
        }
    }
}
