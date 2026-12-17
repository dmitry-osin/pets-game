using Godot;

namespace Pets;

public partial class Meadow : Node3D
{
    public override void _Ready()
    {
        var area = GetNode<PlayArea>("PlayArea");
        GetNode<MeadowCamera>("Camera").Follow(GetNode<Node3D>("Target"), area.HalfSize);
    }
}
