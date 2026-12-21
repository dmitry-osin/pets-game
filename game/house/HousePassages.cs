using Godot;
using Pets.Rules;
using System.Collections.Generic;

namespace Pets;

// Use a fixed target for each opening. The glow must never enlarge its own hit area.
internal sealed class HousePassages
{
    internal sealed record Door(Location Room, string Name, Node3D Anchor, Vector2 Half, OmniLight3D Light);
    private readonly List<Door> _doors = [];
    private WorldStage _world = null!;
    private Door? _hover;
    internal string Hovered => _hover?.Name ?? "";

    internal void Bind(WorldStage world)
    {
        _world = world;
        Add(Location.Meadow, "House", new(1.95f,1.41f));
        Add(Location.Bedroom, "Stairs");
        Add(Location.Kitchen, "Stairs");
        Add(Location.Kitchen, "Arch");
        Add(Location.Kitchen, "Exit", new(0.87f,1.04f));
        Add(Location.Studio, "Arch");
        Add(Location.Studio, "Veranda");
        Add(Location.Pots, "Steps", new(0.94f,1.3f));
    }

    private void Add(Location place, string name, Vector2? half = null)
    {
        var anchor = _world.Layout.Resolve(place).GetNode<Marker3D>(name + "Passage");
        var glow = new OmniLight3D
        {
            Name = "Glow", Position = Vector3.Back*0.86f, LightColor = new("ffe88a"),
            OmniRange = 3.2f, LightEnergy = 0, Visible = false
        };
        anchor.AddChild(glow);
        _doors.Add(new(place, name, anchor, half ?? new Vector2(0.91f,1.72f), glow));
    }

    internal Door? Find(ulong id)
    {
        foreach (var door in _doors)
            if (door.Anchor.GetInstanceId() == id) return door;
        return null;
    }

    internal Vector2 Position(string id)
    {
        foreach (var door in _doors)
            if (door.Room == _world.Travel.Current && door.Name == id)
                return _world.Camera.UnprojectPosition(door.Anchor.GlobalPosition);
        return new(-1,-1);
    }

    internal Target? Pick(Vector2 at)
    {
        var camera = _world.Camera;
        foreach (var door in _doors)
        {
            if (_world.Travel.Current != door.Room || _world.Active != door.Anchor.GetParent()) continue;
            var center = door.Anchor.GlobalPosition;
            var half = new Vector3(door.Half.X,door.Half.Y,0);
            var extent = (camera.UnprojectPosition(center+half) - camera.UnprojectPosition(center-half)).Abs()/2;
            if (new Rect2(camera.UnprojectPosition(center)-extent, extent*2).HasPoint(at))
                return new Target(TargetKind.Decoration, door.Anchor.GetInstanceId());
        }
        return null;
    }

    internal void Hover(Vector2 at)
    {
        _hover = Available && _world.Pointer.Preview(at) is { Kind: TargetKind.Decoration } hit ? Find(hit.Id) : null;
    }

    private bool Available => _world.Pointer.CanProcess() && _world.Pointer.CanChooseDestination &&
        !_world.Travel.InTransit && _world.Pointer.CapturedId == 0;

    internal void Clear()
    {
        _hover = null;
        foreach (var door in _doors)
        {
            door.Light.LightEnergy = 0;
            door.Light.Hide();
        }
    }

    internal void Update(float dt)
    {
        if (_hover != null && !Available) _hover = null;
        foreach (var door in _doors)
        {
            var light = door.Light;
            if (door != _hover && !light.Visible) continue;
            light.LightEnergy = Mathf.MoveToward(light.LightEnergy, door == _hover ? 2.8f : 0, dt*15);
            light.Visible = light.LightEnergy > 0;
        }
    }
}
