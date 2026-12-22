using Godot;
using System.Collections.Generic;

namespace Pets;

public partial class MeadowAudio : Node
{
    // One spatial emitter per cue bounds polyphony, even under rapid input.
    private sealed class Source(AudioStreamPlayer3D player, float gap)
    {
        public readonly AudioStreamPlayer3D Player = player;
        public readonly float Gap = gap;
        public readonly float Trim = player.VolumeLinear;
        public float Gain = player.VolumeLinear;
        public double Next;
        public int Take;
    }

    private readonly Dictionary<string, Source> _sources = new();
    private readonly RandomNumberGenerator _random = new();
    private BallBody? _ball;
    private Node3D? _bee;
    private bool _outdoors;
    private WorldAudio _landscape = null!;
    private Source _roll = null!, _buzz = null!;
    private static readonly string[] Beds = ["wind", "leaves", "insects"];
    private double _time, _songAt = 3.8;
    private float _fade;
    private bool _silent;

    public override void _Ready()
    {
        if (_sources.Count == 0) Configure();
        _fade = 0;
        _silent = true;
        _roll.Gain = _buzz.Gain = 0;
    }

    internal void Bind(LocationView place)
    {
        _landscape = place.Stage.Soundscape;
        _ball = place.Ball;
        _bee = place.Guests?.GetNode<Node3D>("Bee");
        _outdoors = place is Meadow;
        _songAt = _time + 3.8;
        if (place.Plants is { } plants)
            Register("rustle", plants.GetNode<AudioStreamPlayer3D>("Rustle"), .29f);
        if (place.Guests is { } guests)
            Register("chirp", guests.GetNode<AudioStreamPlayer3D>("Chirp"), .5f);
    }

    internal void Unbind()
    {
        foreach (var source in _sources.Values)
        {
            source.Player.Stop();
            source.Player.VolumeLinear = source.Trim;
            source.Next = _time;
        }
        _roll.Gain = _buzz.Gain = _fade = 0;
        _silent = true;
        _outdoors = false;
        _ball = null;
        _bee = null;
        _sources.Remove("rustle");
        _sources.Remove("chirp");
    }

    internal void BeginGreeting() => _songAt = _time + 0.4;

    internal void EndGreeting()
    {
        _songAt = _time + 3.8;
        foreach (string cue in new[] { "song", "rustle", "brush" })
        {
            _sources[cue].Player.Stop();
            _sources[cue].Next = _time;
        }
    }

    private void Configure()
    {
        _random.Randomize();

        foreach (string cue in new[] { "antenna", "crunch", "chew", "sip", "slosh", "fill",
                                      "land", "spark", "refill", "dew" })
            Add(cue, "Effects", cue == "slosh" ? .55f : .22f);
        Add("brush", "Effects", .36f);
        Add("paw", "Effects", .16f);
        Add("bounce", "Effects", .12f);
        Add("impact", "Effects", .12f);
        Add("flutter", "Ambience", .46f);
        Add("wings", "Ambience", .36f);
        Add("song", "Ambience", 3);
        _roll = Add("roll", "Effects", 0);
        _buzz = Add("bee", "Ambience", 0);
        Bed("wind", new(-4.3f, 3.1f, -3));
        Bed("leaves", new(4.5f, 2.8f, -2));
        Bed("insects", new(-2.8f, .4f, 1.5f));
    }

    private Source Register(string cue, AudioStreamPlayer3D player, float gap)
    {
        player.ProcessMode = ProcessModeEnum.Always;
        player.PanningStrength = 2.25f;
        var source = new Source(player, gap);
        _sources.Add(cue, source);
        return source;
    }

    private Source Add(string cue, string bus, float gap)
    {
        string folder = bus == "Effects" ? "effects" : "ambient";
        var player = new AudioStreamPlayer3D
        {
            Name = cue,
            Stream = GD.Load<AudioStreamWav>($"res://audio/{folder}/{cue}.wav"),
            Bus = bus,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled
        };
        AddChild(player);
        return Register(cue, player, gap);
    }

    private void Bed(string cue, Vector3 point)
    {
        var source = Add(cue, "Ambience", 0);
        source.Gain = 0;
        var player = source.Player;
        player.GlobalPosition = GetParent<Node3D>().ToGlobal(point);
        player.VolumeLinear = 0;
    }

    public void PlayAt(string cue, Vector3 point) => PlayAt(cue, point, 1);

    internal void PlayAt(string cue, Vector3 point, float strength)
    {
        if (GetTree().Paused) return;
        if (!_sources.TryGetValue(cue, out var source))
        {
            _landscape.PlayAt(cue,point);
            return;
        }
        if (source.Gap == 0 || _time < source.Next)
            return;

        source.Next = _time + source.Gap;
        var player = source.Player;
        player.GlobalPosition = point;
        player.PitchScale = (source.Take++ % 2 == 0 ? .965f : 1.035f) * _random.RandfRange(.985f, 1.015f);
        source.Gain = source.Trim * strength * _random.RandfRange(.88f, 1);
        player.VolumeLinear = source.Gain * _fade;
        player.Play();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool paused = GetTree().Paused;
        FadeWorld(paused, dt);
        if (paused) return;

        _time += delta;
        if (_bee != null) Follow(_buzz, _bee, _bee.Visible && _landscape.Live ? _landscape.Outdoors : 0, 1, dt);
        if (_ball != null) FollowBall(_ball, dt);
        if (!_outdoors) return;
        float gain = _landscape.Outdoors;
        Blend("wind", gain*.76f, dt);
        Blend("leaves", gain*_landscape.Leaves, dt);
        Blend("insects", gain*_landscape.Insects, dt);
        if (_time < _songAt || _landscape.Birds==0 || gain<.14f) return;
        _songAt = _time + _random.RandfRange(6.7f, 12.5f)/Mathf.Max(.42f,_landscape.Birds);
        float side = _random.Randf() < .5f ? -1 : 1;
        PlayAt("song", new(side * 5, 3, -3),gain*_landscape.Birds);
    }

    private void Blend(string cue, float target, float dt)
    {
        var source = _sources[cue];
        source.Gain = Mathf.MoveToward(source.Gain, target, dt*2);
        source.Player.VolumeLinear = source.Gain*_fade;
    }

    private void FollowBall(BallBody ball, float dt)
    {
        float speed = ball.Velocity.Length();
        bool rolling = _landscape.Live && !ball.IsHeld && ball.Velocity.Y == 0 &&
            ball.GlobalPosition.Y <= ball.Radius + .04f;
        float amount = rolling ? Mathf.Clamp(speed / 3, 0, 1) : 0;
        Follow(_roll, ball, amount, .72f + .46f * amount, dt);
    }

    private void Follow(Source source, Node3D actor, float target, float pitch, float dt)
    {
        if (target == 0 && source.Gain == 0) return;
        var player = source.Player;
        source.Gain = Mathf.MoveToward(source.Gain, target, dt * 6);
        player.GlobalPosition = actor.GlobalPosition;
        player.PitchScale = pitch;
        player.VolumeLinear = source.Gain * _fade;
        if (source.Gain == 0) player.Stop();
        else if (!player.Playing) player.Play();
    }

    private void FadeWorld(bool paused, float dt)
    {
        float target = paused ? 0 : 1;
        if (_fade == target && _silent == paused) return;
        if (_silent && !paused && _outdoors)
        {
            foreach (string cue in Beds)
            {
                var player = _sources[cue].Player;
                if (!player.HasStreamPlayback()) player.Play();
            }
        }
        _fade = Mathf.MoveToward(_fade, target, dt * 5);
        // Keep the same playback positions. Bus volumes belong to user settings.
        foreach (var source in _sources.Values)
        {
            source.Player.VolumeLinear = source.Gain * _fade;
            if (_silent != (_fade == 0) && source.Player.HasStreamPlayback())
                source.Player.StreamPaused = _fade == 0;
        }
        _silent = _fade == 0;
    }

    public override void _ExitTree()
    {
        bool active = false;
        foreach (var source in _sources.Values)
        {
            active |= source.Player.HasStreamPlayback();
            source.Player.Stop();
        }
        Unbind();
        if (active) AudioShutdown.WaitForMix();
        RequestReady();
    }
}
