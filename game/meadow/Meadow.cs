using Godot;

namespace Pets;

public partial class Meadow : Node3D
{
    private PointerRouter _pointer = null!;
    private LeafTravel _travel = null!;

    public override void _Ready()
    {
        var area = GetNode<PlayArea>("PlayArea");
        var leaf = GetNode<Node3D>("Target");
        GetNode<MeadowCamera>("Camera").Follow(leaf, area.HalfSize);
        _travel = leaf.GetNode<LeafTravel>("Travel");
        _travel.Bind(area, GetNode<BallBody>("Ball"), GetNode<Destination>("Destination"));
        _pointer = GetNode<PointerRouter>("PointerRouter");
        _pointer.GroundClicked += _travel.GoTo;
        var food = GetNode<FeedingView>("Feeding");
        leaf.GetNode<LeafBall>("BallPlay").Bind(GetNode<BallBody>("Ball"), _pointer, food);
        var activity = leaf.GetNode<LeafActivity>("Activity");
        activity.Bind(_pointer, food, GetNode<Visitors>("Visitors"));
        GetNode<HintView>("Wish/View").Bind(this, activity, _pointer, food);
    }

    public override void _ExitTree()
    {
        _pointer.GroundClicked -= _travel.GoTo;
        RequestReady();
    }
}
