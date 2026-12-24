using Godot;
using Pets.Rules;

namespace Pets;

public partial class NestView
{
    private Narrator _narrator=null!;
    private MagicMusic _score=null!;
    private string _musicKey="",_hint="",_missed="",_suggested="";
    private float _idleHint,_sinceMiss;
    private int _missCount;
    private readonly System.Collections.Generic.Dictionary<(string,InputMethod),int> _skipped=[];
    private LifePhase _lastPhase;
    private bool _toMeadow;
    private bool _aided,_meeting,_flew,_atSpring;
    private bool Audible=>_session.State.Audio.Master.Gain>0;
    private bool Reading=>_books!=null && _books.Mode!=0;
    private bool Hidden=>!Reading && (_world.Map.Opened || _world.Album.Opened || _world.Easel.Opened ||
        _world.House.Opened || _world.Travel.InTransit || _memory?.Modal==true ||
        Life.Visitors?.Garden==true && _change?.Garden.Editing!=true);

    private void BindAudio()
    {
        _narrator=new(this);
        _score=new(this);
        _world.Learned=Learn;
        _world.MissedLesson=Miss;
        _atSpring=_world.Travel.AtSpring;
        _lastPhase=Life.Phase;
    }

    private void UnbindAudio()
    {
        _world.Learned=null;
        _world.MissedLesson=null;
        _world.Soundscape.Narrating=false;
    }

    public override void _ExitTree()
    {
        _score?.Close();
        _narrator?.Close();
    }

    private void StopEvents()
    {
        _world.Soundscape.Narrating=false;
        _narrator.Cancel();
        Window("");
        _score.Tick("",false,false,false,0);
    }

    internal void ApplyEventAudio(SettingsData settings)
    {
        if(settings.Events is not {} events) return;
        if(settings.Audio.Master.Gain==0 || events.Speech.Gain==0) _narrator.Cancel();
        else _narrator.ChangeMode(events.Mode);
        if(settings.Audio.Master.Gain==0 || events.Music.Gain==0)
        {
            Music=false;
            _score.Tick(_musicKey,false,false,false,0);
        }
        _world.Soundscape.Narrating=_narrator.Speaking;
    }

    private SpeechContext Context(string key)
    {
        var story=Reading && _books.Generation>0 ? Life.Story with { Generation=_books.Generation } : Life.Story;
        // The last word of the growth line belongs to the same morning.
        var phase=Life.Phase==LifePhase.Waking && key is "N09" or "N10" or "N11" ? LifePhase.Living : Life.Phase;
        long scene=(int)phase*1000+(int)_world.Travel.Current*100+(_world.Travel.AtSpring ? 50 : 0)
            +(Reading ? _books.Mode : 0);
        return new(story,scene,key.StartsWith('H') ? _hint : key);
    }

    private bool Speak(string key,bool difficulty=false,Mastery skill=default)
    {
        if(key=="") { _narrator.Cancel(); return false; }
        if(!Audible || Life.Speech.Gain==0 || Hidden || key=="N23" && _meeting) return false;
        if(!key.StartsWith('H')) skill=Life.Guidance.Get(key,key=="N03" ? InputMethod.Drag : InputMethod.Click);
        if(!_narrator.Offer(key,Context(key),Life.Narration,difficulty,skill)) return false;
        if(key=="N23") _meeting=true;
        EmitSignal(SignalName.Cue,key);
        return true;
    }

    private void Window(string key)
    {
        _musicKey=key;
        Music=key.Length>0 && Audible && Life.Music.Gain>0;
        if(Music) EmitSignal(SignalName.Cue,key);
    }

    private void UpdateSound(float dt)
    {
        bool hold=_ui.Confirming || _saves.Blocked;
        TrackProgress();
        if(!Reading) _meeting=false;
        bool hidden=Hidden;
        if(!hold) Guide(dt,hidden || Reading);
        string key=CurrentCue;
        if(!Audible || Life.Speech.Gain==0 || hidden || key=="N13" && !_change.Previewing ||
            key=="N03" && Steps>0 || key=="N23" && (!Reading || _books.Action!=0))
            _narrator.Cancel();
        else if(_narrator.Tick(dt,Context(key),Life.Narration,hold))
        {
            if(key=="N23") _books.HoldGreeting(_narrator.Duration);
            if(NarrationPolicy.Help(key)) _suggested=key;
            if(key=="H09") _session.RememberHelp(Life.Guidance with { SleepDay=_session.State.Pet.Day });
        }
        var phase=MusicWindow.At(Life.Phase,_magic);
        if(phase=="M02" && _elapsed>0 && _musicKey!="M02") Window(phase);
        if(_musicKey!=phase || hidden || Reading) _musicKey="";
        Music=_musicKey!="" && Audible && Life.Music.Gain>0;
        _world.Soundscape.Narrating=_narrator.Speaking;
        _score.Tick(_musicKey,Music,hold,_narrator.Speaking,dt);
    }

    private void TrackProgress()
    {
        var phase=Life.Phase;
        if(phase!=_lastPhase)
        {
            string key=(_lastPhase,phase) switch
            {
                (LifePhase.Living,LifePhase.Cocoon)=>"N13",
                (LifePhase.WaitShell,LifePhase.Reveal)=>"N15",
                (LifePhase.WaitFlight,LifePhase.Orbit)=>"N17",
                (LifePhase.Boxes,LifePhase.Gift)=>"N18",
                (LifePhase.Seed,LifePhase.PersonalFlower)=>"N19",
                _=>""
            };
            if(key!="") Learn(key,InputMethod.Click);
            _lastPhase=phase;
        }
        if(_ui.Morning) _toMeadow=true;
        if(_toMeadow && !_world.Travel.InTransit && _world.Travel.Current==Location.Meadow)
        {
            _toMeadow=false;
            Learn("N22",InputMethod.Click);
        }
    }

    private void Learn(string key,InputMethod method)
    {
        bool guided=key==_suggested;
        if(guided) _suggested="";
        _session.RememberHelp(Life.Guidance.Learn(key,method,guided));
        if(_missed==key) _missCount=0;
        if(CurrentCue==key) _narrator.Cancel();
    }

    private void Miss(string key)
    {
        if(_missed!=key || _sinceMiss>12) _missCount=0;
        _missed=key;
        _sinceMiss=_idleHint=0;
        _missCount++;
        if(_missCount==3) _aided=false;
    }

    private void Guide(float dt,bool hidden)
    {
        _sinceMiss+=dt;
        if(hidden || _sinceMiss>12) _missCount=0;
        bool difficulty=false;
        InputMethod method=InputMethod.Click;
        string next=hidden ? "" : HelpTarget(out method,out difficulty);
        if(next!=_hint)
        {
            _hint=next;
            if(_suggested.StartsWith('H')) _suggested="";
            _aided=false;
            _idleHint=0;
        }
        if(next=="") return;
        difficulty|=_missed==next && _missCount>=3;
        if(next is "H05" or "H10" or "H12" or "H13") method=Life.Guidance.Recent(next,method);
        var skill=next switch
        {
            "H02"=>_world.Skills.State.Get(HelpAction.Feed,method),
            "H03"=>_world.Skills.State.Get(HelpAction.Drink,method),
            "H08"=>_world.Skills.State.Get(HelpAction.Roll,InputMethod.Click),
            _=>Life.Guidance.Get(next,method)
        };
        _idleHint+=dt;
        if(_aided || _idleHint<NarrationPolicy.IdleDelay(next,skill,difficulty)) return;
        if(next=="H09" && Life.Guidance.SleepDay==_session.State.Pet.Day) return;
        if(!NarrationPolicy.Allows(next,Life.Narration,difficulty,skill))
        {
            if(!difficulty) return;
            _aided=true;
            return;
        }
        if(!difficulty && NarrationPolicy.TimedHint(next))
        {
            var offer=(next,method);
            _skipped.TryGetValue(offer,out int seen);
            if(seen<skill.Count)
            {
                _skipped[offer]=seen+1;
                _aided=true;
                return;
            }
            // A reminder may already be partly over on re-entry.
            double left=_world.Prompts.State.Until-_world.ActiveSeconds;
            if(EventClips.Load(next) is not {} line ||
                left<line.GetLength()+NarrationPolicy.CueDelay(next,skill)+.1)
            {
                _aided=true;
                return;
            }
            if(!Speak(next,false,skill)) return;
            _skipped[offer]=0;
        }
        else if(!Speak(next,difficulty,skill)) return;
        _aided=true;
    }

    private string HelpTarget(out InputMethod method,out bool difficulty)
    {
        difficulty=false;
        method=InputMethod.Click;
        if(Life.Phase==LifePhase.Nest && _missed=="H01" && _missCount>=3)
        {
            method=InputMethod.Drag;
            return "H01";
        }
        if(_change.Garden.Editing && _change.Garden.HasSelection) return _change.Garden.Replacing ? "H13" : "H12";
        if(Life.Phase==LifePhase.FreeFlight)
        {
            if(!_flew && _change.Steered) { _flew=true; Learn("H11",InputMethod.Drag); }
            method=InputMethod.Drag;
            return _flew || _change.Seconds<2 ? "" : "H11";
        }
        if(Life.Phase!=LifePhase.Living || _change.Previewing || _world.Pointer.CapturedId!=0 ||
            _world.Travel.Moving || _world.Active.Food?.Serving==true || _world.Bed.State.Covered) return "";
        if(_world.Travel.AtSpring)
        {
            if(!_atSpring) Learn("H04",InputMethod.Click);
            _atSpring=true;
            var can=_world.Spring.Can;
            if(!can.Visible || can.Portions==WaterFill.Capacity || can.Docked && _world.Spring.Running) return "";
            return can.Docked ? "H06" : "H05";
        }
        _atSpring=false;
        if(_world.Bed.State.InBed && _world.Bed.Need==null && !_world.Bed.Table.Tray.IsOpen &&
            _missed=="H10" && _missCount>0)
        {
            method=InputMethod.Drag;
            return "H10";
        }
        if(_missCount>=3 && _missed=="H07") { method=InputMethod.Drag; return "H07"; }
        return _world.Hints.SpokenHint(out method,out difficulty);
    }
}
