using Godot;
using Pets.Rules;

namespace Pets;

public partial class Main : Node3D
{
    public override void _Ready()
    {
        // A directly mounted meadow stays playable. The launched scene owns the introduction.
        if (GetTree().CurrentScene == this)
            GetNode<GreetingDirector>("Meadow/Greeting").Begin();

        var start = SessionStart.New();
        GD.Print($"PETS_READY day={start.Day} stage={start.Stage} mood={start.Mood}");
    }
}
