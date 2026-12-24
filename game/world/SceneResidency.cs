using Godot;
using Pets.Rules;
using System.Collections.Generic;

namespace Pets;

// All floors share one world. Keep the authored floors, inventory and
// rig resident. Only the decorative branches change detail along the rail.
internal sealed class SceneResidency
{
    private readonly VisitGeneration _request = new();
    private readonly List<(GeometryInstance3D Mesh, float Bias)>[] _trim;
    private readonly bool[] _full;
    private readonly Node3D[] _meadow;
    private readonly WorldLayout _layout;
    private Location _destination;
    internal long Ticket => _request.Current;

    internal SceneResidency(WorldLayout layout)
    {
        _layout = layout;
        _trim = new List<(GeometryInstance3D,float)>[layout.Count];
        _full = new bool[layout.Count];
        var meadow = layout.Resolve(Location.Meadow);
        // The meadow also owns the sun and atmosphere used by every room.
        _meadow = [meadow.GetNode<Node3D>("House"),meadow.GetNode<Node3D>("Background"),
            meadow.GetNode<Node3D>("Scenery"),meadow.GetNode<Node3D>("Foliage"),meadow.GetNode<Node3D>("Corners")];
        for (int i=0; i<_trim.Length; i++)
        {
            _full[i] = true;
            _trim[i] = [];
            var scenery = layout.Resolve((Location)i).GetNode<Node3D>("Scenery");
            foreach (Node child in scenery.GetChildren())
            {
                if (!child.IsInGroup("distance_detail") && i!=(int)Location.Meadow) continue;
                foreach (GeometryInstance3D mesh in child.FindChildren("*","GeometryInstance3D",true,false))
                    _trim[i].Add((mesh,mesh.LodBias));
            }
        }
    }

    internal void Prepare(Location target, long trip)
    {
        _request.Request(trip);
        _destination = target;
        Detail(target,true);
    }

    internal bool Accept(Location target, long trip)
    {
        if (!_request.Accepts(trip) || target!=_destination) return false;
        _request.Clear();
        return true;
    }

    internal void Position(Location place, float distance)
    {
        // Keep both neighbours ready for reversals. Restore full detail before
        // reaching the gate, including legs crossed in a single long swipe.
        bool visible = distance < 23;
        if (place != Location.Meadow) _layout.Resolve(place).Visible = visible;
        else if (_meadow[0].Visible != visible)
            foreach (var group in _meadow) group.Visible = visible;
        Detail(place,distance < 12 || Ticket != 0 && place == _destination);
    }

    private void Detail(Location place, bool full)
    {
        int i = (int)place;
        if (_full[i]==full) return;
        _full[i] = full;
        foreach (var (mesh,bias) in _trim[i]) mesh.LodBias = full ? bias : bias*.55f;
    }

    internal void Activate(Location place)
    {
        for (int i=0; i<_layout.Count; i++)
            _layout.Resolve((Location)i).ProcessMode = i==(int)place
                ? Node.ProcessModeEnum.Inherit : Node.ProcessModeEnum.Disabled;
    }

    // Bound the offscreen buffers even on ultrawide displays. Screen input
    // stays in viewport coordinates and the drawing sheet keeps its own size.
    internal static Vector2I OverviewSize(Vector2 extent, ShadowLevel quality)
    {
        float height = quality switch { ShadowLevel.Low => 800, ShadowLevel.Medium => 1200, _ => 1600 };
        float fit = Mathf.Min(height/extent.Y,Mathf.Sqrt(1.6f*height*height/(extent.X*extent.Y)));
        return (Vector2I)(extent*Mathf.Min(1,fit));
    }
}
