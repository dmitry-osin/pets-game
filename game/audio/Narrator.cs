using Godot;
using Pets.Rules;

namespace Pets;

internal static class EventClips
{
    internal static AudioStream? Load(string key)
    {
        string folder=key.StartsWith('M') ? "music" : "narration";
        foreach(string extension in new[]{"wav","ogg"})
        {
            string path=$"res://audio/{folder}/{key}.{extension}";
            if(ResourceLoader.HasCached(path) || ResourceLoader.Exists(path))
                return GD.Load<AudioStream>(path);
        }
        // Unrecorded cues are silent and never hold up play.
        return null;
    }
}

internal sealed class Narrator
{
    private readonly AudioStreamPlayer _player=new() { Name="Narrator",Bus="Speech" };
    private readonly NarrationPolicy _policy=new();
    private SpeechContext _context;
    private float _delay;
    private bool _queued,_difficult;
    private Mastery _skill;
    public string Current { get; private set; }="";
    public bool Speaking=>_player.Playing && _player.VolumeLinear>.01f;
    internal float Duration=>(float)_player.Stream.GetLength();

    internal Narrator(Node parent)=>parent.AddChild(_player);

    internal bool Offer(string key,SpeechContext context,NarrationMode mode,bool difficult,Mastery skill)
    {
        if(Current!="" && (_context.Story!=context.Story || _context.Scene!=context.Scene)) Cancel();
        if(NarrationPolicy.Help(key) && (_queued || _player.Playing) && !NarrationPolicy.Help(Current)) return false;
        if(!_policy.Offer(key,context,mode,difficult,skill)) return false;
        Current=key;
        _context=context;
        _difficult=difficult;
        _skill=skill;
        _queued=true;
        _delay=NarrationPolicy.CueDelay(key,skill);
        return true;
    }

    internal void Cancel()
    {
        Current="";
        _policy.Cancel();
        _queued=false;
        _player.Stop();
    }

    internal void ChangeMode(NarrationMode mode)
    {
        if(Current!="" && !NarrationPolicy.Allows(Current,mode,_difficult,_skill)) Cancel();
    }

    internal bool Tick(float dt,SpeechContext context,NarrationMode mode,bool hold)
    {
        if(Current.Length==0) return false;
        if(_context!=context || !NarrationPolicy.Allows(Current,mode,_difficult,_skill)) { Cancel(); return false; }
        _player.StreamPaused=hold;
        if(hold || !_queued) return false;
        _player.VolumeLinear=Mathf.MoveToward(_player.VolumeLinear,0,dt*20);
        _delay-=dt;
        if(_delay>0) return false;
        _queued=false;
        _player.Stop();
        if(_policy.Take(context,mode) is not {} key || EventClips.Load(key) is not {} stream) return false;
        _player.Stream=stream;
        _player.VolumeLinear=1;
        _player.Play();
        return true;
    }

    internal void Close()=>AudioShutdown.Stop(_player);
}
