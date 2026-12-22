using System.Collections.Generic;
using Godot;

namespace Pets;

public partial class Voice : AudioStreamPlayer
{
    // One speaker. Reactions that lose their moment are never queued.
    private readonly Dictionary<string, Pool> _cues = new();
    private double _cooldown;
    private int _bus;
    internal bool Speaking => Playing && !AudioServer.IsBusMute(_bus);

    private sealed class Pool(AudioStream[] streams, int start)
    {
        private int _next = start;
        public AudioStream Take()
        {
            var stream = streams[_next];
            _next = (_next + 1) % streams.Length;
            return stream;
        }
    }

    public override void _Ready()
    {
        // The album can invite a reaction while movement in the world is suspended.
        ProcessMode = ProcessModeEnum.Pausable;
        _bus = AudioServer.GetBusIndex("Leaf");
        Add("hello", 2);
        Add("question", 2);
        Add("surprise", 2);
        Add("sniff", 2);
        Add("snuffle", 2);
        Add("purr", 2);
        Add("laugh", 3);
        Add("sneeze", 2);
        Add("invite", 2);
        Add("apple", 2);
        Add("exhale", 2);
        SetProcess(false);
    }

    private void Add(string cue, int count)
    {
        var streams = new AudioStream[count];
        for (int i = 0; i < count; ++i)
            streams[i] = GD.Load<AudioStream>($"res://audio/voice/{cue}_{i + 1}.wav");
        // Greetings only happen once per meeting. Keep gameplay randomness untouched.
        int first = cue == "hello" ? System.Random.Shared.Next(count) : 0;
        _cues.Add(cue, new(streams, first));
    }

    public void PlayCue(string cue)
    {
        if (!CanProcess() || Playing || _cooldown > 0 || !_cues.TryGetValue(cue, out var pool))
            return;

        Stream = pool.Take();
        _cooldown = Stream.GetLength() + 0.16;
        SetProcess(true);
        Play();
    }

    internal void GreetMorning()
    {
        // A pre-sleep reaction can still own the audio channel on an accelerated frame clock.
        EndGreeting();
        PlayCue("hello");
    }

    internal void EndGreeting()
    {
        Stop();
        _cooldown = 0;
        SetProcess(false);
    }

    public override void _Process(double delta)
    {
        _cooldown -= delta;
        if (_cooldown <= 0) SetProcess(false);
    }

    public override void _ExitTree()
    {
        _cooldown = 0;
        AudioShutdown.Stop(this);
    }
}
