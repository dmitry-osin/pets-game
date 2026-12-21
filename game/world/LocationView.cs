using Godot;

namespace Pets;

// A location supplies a floor. A care station, scenery and play partners are optional.
public partial class LocationView : Node3D
{
    internal WorldStage Stage => GetParent() as WorldStage ?? GetParent().GetParent<WorldStage>();
    internal PlayArea Area { get; private set; } = null!;
    internal FeedingView? Food { get; private set; }
    internal BallBody? Ball { get; private protected set; }
    internal Visitors? Guests { get; private protected set; }
    internal Foliage? Plants { get; private protected set; }

    public override void _Ready()
    {
        Area = GetNode<PlayArea>("PlayArea");
        Food = GetNodeOrNull<FeedingView>("Feeding");
    }
}
