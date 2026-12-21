using Godot;
using Pets.Rules;

namespace Pets;

public partial class Main : Node3D
{
    [Export] public SoundPanel Sound { get; set; } = null!;
    [Export] public HandView Hand { get; set; } = null!;
    private readonly SettingsStore _settings = new();
    private WorldSession _session = null!;

    public override void _EnterTree() => _settings.Load();

    public override void _ExitTree()
    {
        _settings.Save();
        _session?.Finish();
    }

    public void RestartMeeting() => _session.RestartMeeting();

    public override void _Ready()
    {
        var display = new Windows.DisplayController(GetWindow(), _settings);
        _session = new WorldSession(Hand, display);
        var meadow = GetNode<Meadow>("Meadow");
        _session.Attach(meadow);
        Sound.Bind(_settings, display);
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
