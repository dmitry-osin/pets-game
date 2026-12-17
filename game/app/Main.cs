using Godot;
using Pets.Rules;

namespace Pets;

public partial class Main : Node3D
{
    public override void _Ready()
    {
        var start = SessionStart.New();
        GD.Print($"PETS_READY day={start.Day} stage={start.Stage} mood={start.Mood}");
    }
}
