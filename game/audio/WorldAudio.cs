using Godot;
using Pets.Rules;
using System.Collections.Generic;

namespace Pets;

// One continuous mix per live world, including the dioramas that freeze its simulation.
public partial class WorldAudio : Node
{
    private WorldStage _world = null!;
    private Voice _voice = null!;
    private sealed class Layer(AudioStreamPlayer3D player)
    {
        internal readonly AudioStreamPlayer3D Player = player;
        internal float Gain;
    }

    private readonly Dictionary<string,Layer> _loops = new();
    private readonly Dictionary<string,AudioStreamWav> _clips = new();
    private readonly Dictionary<string,double> _next = new();
    private readonly Layer[] _actions = new Layer[5];
    private readonly RandomNumberGenerator _random = new();
    private AudioStreamPlayer3D _bird = null!;
    private Layer _ui = null!;
    private MixLevels _mix;
    private double _time, _birdsAt;
    private float _fade, _step, _duck = 1;
    private int _turn, _take;
    private bool _silent;
    public string Context => _mix.Mode.ToString();
    internal DayPhase? TitlePhase { get; set; }
    internal bool Live => _mix.Mode is WorldMode.Location or WorldMode.Care or WorldMode.Observation
        or WorldMode.Close or WorldMode.Basket or WorldMode.Easel or WorldMode.Spring;
    private float _dawn;
    private bool _dawnSong;
    internal bool Narrating { get; set; }
    internal float Detail => _mix.Background*_duck;
    internal float Outdoors => _mix.Place==Location.Meadow ? Detail*TravelGain : 0;
    internal float Insects => _mix.Insects;
    internal float Leaves => _mix.Leaves;
    internal float Birds => _mix.Birds;
    private float TravelGain => _world.Travel.InTransit ? .18f : 1;

    public override void _Ready()
    {
        _world = GetParent<WorldStage>();
        _voice = _world.Pet.GetNode<Voice>("Voice");
        _random.Randomize();
        _birdsAt = 1.8;
        _fade = 0;
        if (_loops.Count>0) return;
        Loop("Bugs","../ambient/insects");
        Loop("Grove","meadow/grove");
        Loop("Crickets","meadow/crickets");
        Loop("Bedroom","bedroom/room");
        Loop("Kitchen","kitchen/room");
        Loop("Studio","studio/room");
        Loop("Foliage","pots/foliage");
        Loop("Crown","orchard/crown");
        Loop("Night","bedroom/night");
        Loop("Breath","bedroom/breath","Effects");
        Loop("Falls","spring/falls","Ambience",true);
        Loop("Brook","spring/brook","Ambience",true);
        Loop("Tap","kitchen/tap","Effects",true);
        Loop("Pour","kitchen/pour","Effects",true);
        foreach (var key in new[] {
            "meadow/birds0","meadow/birds1","bedroom/bed","bedroom/quilt","kitchen/cup","kitchen/basket",
            "studio/wood","studio/jar","studio/brush","studio/sponge","pots/soil","pots/leaf","pots/grow",
            "pots/bloom","orchard/branch","orchard/fall","orchard/tumble","spring/splash","spring/frog",
            "spring/dart","spring/bubble","ui/page","ui/twinkle","ui/touch" })
            _clips.Add(key,Clip(key));
        _bird = Player("Bird","Ambience",true);
        _ui = new(Player("Paper","Effects",false));
        for (int i=0;i<_actions.Length;i++) _actions[i] = new(Player($"Action{i}","Effects",true));
    }

    private static AudioStreamWav Clip(string path) => GD.Load<AudioStreamWav>($"res://audio/world/{path}.wav");

    private AudioStreamPlayer3D Player(string name,string bus,bool spatial)
    {
        var player = new AudioStreamPlayer3D
        {
            Name = name, Bus = bus, VolumeLinear = 0,
            PanningStrength = spatial ? 2 : 0,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled
        };
        AddChild(player);
        return player;
    }

    private void Loop(string name,string path,string bus="Ambience",bool spatial=false)
    {
        var player = Player(name,bus,spatial);
        player.Stream = Clip(path);
        _loops.Add(name,new(player));
    }

    // Only the two water layers share this emitter location. Both banks use the same pair.
    internal void Apply(MixLevels levels)
    {
        _mix = levels;
        var place = levels.Place;
        bool night = levels.Mode==WorldMode.Night;
        float dawn = night ? Mathf.SmoothStep(4,6,(float)_world.Bed.Director.Seconds) : 0;
        _dawn = dawn;
        float outside = levels.Background*_duck;
        float local = outside*TravelGain;
        bool house = levels.Mode==WorldMode.Cutaway;
        float room = house ? .28f : 0;
        Shape("Bugs",place==Location.Meadow ? 0 : outside*levels.Insects*.58f);
        Shape("Grove",outside*(levels.Leaves*.68f+dawn*.45f));
        Shape("Crickets",outside*levels.Crickets*(1-dawn));
        Shape("Bedroom",place==Location.Bedroom && !night ? local : room);
        Shape("Kitchen",place==Location.Kitchen ? local : room);
        Shape("Studio",place==Location.Studio ? local : room);
        Shape("Foliage",place==Location.Pots ? local*levels.Leaves : 0);
        Shape("Crown",place==Location.Orchard ? local*levels.Leaves : 0);
        Shape("Night",night ? (1-dawn)*outside : 0);
        Shape("Breath",levels.Breath*(1-dawn)*_duck);
        var spring = _world.Spring.GlobalPosition+Vector3.Up;
        var sink = _world.KitchenFood.Cup.Sink!;
        bool running = Live && place==Location.Kitchen && sink.Running && !_world.Travel.InTransit;
        Shape("Tap",running ? (sink.Docked ? .48f : .89f)*_duck : 0,sink.Spout);
        Shape("Pour",running && sink.Docked ? _duck : 0,sink.Spout);
        float river = levels.Waterfall;
        if (_world.Travel.Moving && levels.Mode==WorldMode.Location)
            river = Mathf.Max(river*TravelGain,.68f*(1-Mathf.SmoothStep(1,10,Mathf.Abs(spring.X-_world.Camera.GlobalPosition.X))));
        Shape("Falls",river*outside,spring);
        Shape("Brook",river*outside,spring+Vector3.Right*.75f);
    }

    private void Shape(string key,float target,Vector3? point=null)
    {
        var layer = _loops[key];
        var player = layer.Player;
        if (target==0 && !player.Playing) return;
        float rate = key is "Pour" or "Tap" or "Breath" ? 5 : 1;
        float gain = layer.Gain = Mathf.MoveToward(layer.Gain,target,_step*rate);
        if (gain<=.0001f && target==0)
        {
            player.Stop();
            player.VolumeLinear = 0;
            return;
        }
        player.VolumeLinear = gain*_fade;
        if (point.HasValue) player.GlobalPosition = point.Value;
        if (!player.Playing) player.Play();
    }

    internal void PlayAt(string cue,Vector3 point)
    {
        bool drawing = cue is "studio/brush" or "studio/sponge";
        string channel = drawing ? "studio/stroke" : cue;
        if (GetTree().Paused || !_clips.TryGetValue(cue,out var clip) || _time<_next.GetValueOrDefault(channel)) return;
        // Leave a quiet gap after each scrape, even when switching tools mid-stroke.
        _next[channel] = _time + (drawing ? clip.GetLength() / .965 + .18 : .105);
        // Keep a dedicated UI channel and replace incidental fruit contacts before player actions.
        bool incidental = cue is "orchard/fall" or "orchard/tumble";
        var action = cue.StartsWith("ui/",System.StringComparison.Ordinal) ? _ui :
            incidental ? _actions[cue=="orchard/fall" ? 3 : 4] : _actions[_turn++%3];
        var player = action.Player;
        player.Stream = clip;
        player.GlobalPosition = point;
        player.PitchScale = _random.RandfRange(.965f,1.035f);
        action.Gain = (drawing ? .25f : incidental ? .68f : 1)*Distance(point);
        player.VolumeLinear = action.Gain*_duck*_fade;
        player.Play();
    }

    private float Distance(Vector3 point)
    {
        float distance = point.DistanceTo(_world.Camera.GlobalPosition);
        return Mathf.Lerp(1,.24f,Mathf.SmoothStep(9,25,distance));
    }

    internal void Interface(string cue) => PlayAt(cue,_world.Camera.GlobalPosition-_world.Camera.GlobalBasis.Z*4);

    private void BirdsAround()
    {
        // The wake animation contributes the nearby reply at six seconds.
        if (_mix.Mode!=WorldMode.Night) _dawnSong = false;
        else if (!_dawnSong && _dawn>.2f && _dawn<.85f)
        {
            _dawnSong = true;
            _birdsAt = _time+6;
            BirdCall();
            return;
        }
        if (_time<_birdsAt || _world.Travel.InTransit || _mix.Birds<=0 || _mix.Place==Location.Meadow) return;
        _birdsAt = _time+_random.RandfRange(5.5f,10.5f)/Mathf.Max(.35f,_mix.Birds);
        BirdCall();
    }

    private void BirdCall()
    {
        _bird.Stream = _clips[_take++%2==0 ? "meadow/birds0" : "meadow/birds1"];
        _bird.GlobalPosition = _world.Camera.GlobalPosition+new Vector3(_random.RandfRange(-6,6),0,-9);
        _bird.PitchScale = _random.RandfRange(.9f,1.08f);
        _bird.Play();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool paused = GetTree().Paused;
        _step = dt*1.65f;
        _fade = Mathf.MoveToward(_fade,paused ? 0 : 1,dt*5);
        if (_silent && !paused) Freeze(false);
        if (!paused)
        {
            _time += delta;
            _duck = Mathf.MoveToward(_duck,Narrating ? .42f : _voice.Speaking ? .58f : 1,dt*3);
            var mode = TitlePhase.HasValue ? WorldMode.Start : _world.CurrentMode;
            if (mode==WorldMode.Location && _world.Active.Food?.Serving==true) mode = WorldMode.Care;
            Apply(SoundContext.Mix(_world.Travel.Current,TitlePhase ?? WorldClock.PhaseAt(_world.ActiveSeconds),mode));
            BirdsAround();
        }
        else
        {
            _mix = SoundContext.Mix(_world.Travel.Current,DayPhase.Morning,WorldMode.Pause);
            if (_silent) return;
            foreach (var layer in _loops.Values) layer.Player.VolumeLinear = layer.Gain*_fade;
        }
        foreach (var action in _actions) action.Player.VolumeLinear = action.Gain*_fade*_duck;
        _ui.Player.VolumeLinear = _ui.Gain*_fade*_duck;
        _bird.VolumeLinear = Mathf.Max(_mix.Birds,_dawn*.6f)*Detail*TravelGain*_fade;
        if (paused && _fade==0) Freeze(true);
    }

    private void Freeze(bool paused)
    {
        _silent = paused;
        foreach (var layer in _loops.Values) Freeze(layer.Player,paused);
        foreach (var action in _actions) Freeze(action.Player,paused);
        Freeze(_bird,paused);
        Freeze(_ui.Player,paused);
    }

    private static void Freeze(AudioStreamPlayer3D player,bool paused)
    {
        if (player.HasStreamPlayback()) player.StreamPaused = paused;
    }

    public override void _ExitTree()
    {
        bool active = false;
        foreach (var player in GetChildren())
        {
            if (player is not AudioStreamPlayer3D sound) continue;
            active |= sound.HasStreamPlayback();
            sound.Stop();
        }
        if (active) AudioShutdown.WaitForMix();
        RequestReady();
    }
}
