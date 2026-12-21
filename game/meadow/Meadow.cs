using Godot;

namespace Pets;

public partial class Meadow : LocationView
{
    public override void _EnterTree()
    {
        Ball = GetNode<BallBody>("Ball");
        Guests = GetNode<Visitors>("Visitors");
        Plants = GetNode<Foliage>("Foliage");
    }

    internal void PrepareTitle()
    {
        Guests!.ProcessMode = ProcessModeEnum.Disabled;
        foreach (string path in new[] { "Basket", "Cup", "Ball", "BallShadow", "Visitors" })
            GetNode<Node3D>(path).Hide();
    }
}
