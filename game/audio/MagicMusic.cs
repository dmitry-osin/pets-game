using Godot;

namespace Pets;

// Each phase opens once. A muted, missing or finished clip cannot restart mid-scene.
internal sealed class MagicMusic
{
    private readonly AudioStreamPlayer _player=new() { Name="MagicMusic", Bus="Music" };
    private string _window="";
    private float _gain;
    internal MagicMusic(Node parent)=>parent.AddChild(_player);

    internal void Tick(string key,bool audible,bool hold,bool speech,float dt)
    {
        // Fade an interrupted scene before the next spoken instruction.
        if(key=="" && _window!="" && _player.Playing && dt>0)
        {
            _player.StreamPaused=hold;
            if(hold) return;
            _gain=Mathf.MoveToward(_gain,0,dt*6);
            _player.VolumeLinear=_gain;
            if(_gain>0) return;
        }
        if(key!=_window)
        {
            _window=key;
            _player.Stop();
            _player.VolumeLinear=_gain=0;
            if(key.Length>0 && audible && EventClips.Load(key) is {} stream)
            {
                _player.Stream=stream;
                _player.Play();
            }
        }
        if(!audible) { _player.Stop(); return; }
        _player.StreamPaused=hold;
        if(hold || !_player.Playing) return;
        _gain=Mathf.MoveToward(_gain,speech ? .46f : .85f,dt*(speech ? 4 : 2));
        _player.VolumeLinear=_gain;
    }

    internal void Close()=>AudioShutdown.Stop(_player);
}
