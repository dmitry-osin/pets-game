using Godot;
using Pets.Rules;

namespace Pets;

public partial class Main : Node3D
{
    [Export] public SoundPanel Sound { get; set; } = null!;
    private readonly SettingsStore _settings = new();
    private Windows.DisplayController _display = null!;

    public override void _EnterTree() => _settings.Load();

    public override void _ExitTree() => _settings.Save();

    public void RestartMeeting()
    {
        var old = GetNode<Meadow>("Meadow");
        var fresh = GD.Load<PackedScene>(old.SceneFilePath).Instantiate<Meadow>();
        RemoveChild(old);
        old.QueueFree();
        AddChild(fresh);
        MoveChild(fresh, 0);
        _display.Bind(fresh);
        GetNode<HandView>("Hand").Bind(fresh);
        fresh.GetNode<GreetingDirector>("Greeting").Begin();
    }

    public override void _Ready()
    {
        _display = new(GetWindow(), _settings);
        var meadow = GetNode<Meadow>("Meadow");
        _display.Bind(meadow);
        Sound.Bind(_settings, _display);
        // A directly mounted meadow stays playable. The launched scene owns the introduction.
        if (GetTree().CurrentScene == this)
        {
            meadow.GetNode<GreetingDirector>("Greeting").Begin();
            CloseForeground.PrepareFirstFrame(meadow);
        }

        var start = SessionStart.New();
        GD.Print($"PETS_READY day={start.Day} stage={start.Stage} mood={start.Mood}");
    }
}
