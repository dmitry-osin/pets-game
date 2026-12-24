using System;
using Godot;
using Pets.Rules;

namespace Pets;

public partial class SoundPanel : Control
{
    private static readonly Channel[] Channels = Enum.GetValues<Channel>();
    private static readonly Channel[] Sources = [Channel.Leaf, Channel.Effects, Channel.Ambience];
    private readonly AudioStream[] _clips = new AudioStream[4];
    private SettingsStore _store = null!;
    private AudioStreamPlayer _preview = null!;
    private Label _notice = null!;
    private BaseButton _reset = null!, _screen = null!;
    private DisplayPanel _display = null!;
    private double _wait;
    private string _sample="";
    private static readonly string[] Mix=["Master","Leaf","Speech","Ambience","Effects","Music"];
    private bool Expanded=>_store.Data.Events!=null;
    private bool _savePending;

    public override void _Ready()
    {
        _preview = GetNode<AudioStreamPlayer>("Preview");
        _clips[(int)Channel.Leaf] = GD.Load<AudioStream>("res://audio/voice/hello_1.wav");
        _clips[(int)Channel.Effects] = GD.Load<AudioStream>("res://audio/effects/spark.wav");
        _clips[(int)Channel.Ambience] = GD.Load<AudioStream>("res://audio/ambient/song.wav");
        _notice = GetNode<Label>("Notice");
        _reset = GetNode<BaseButton>("Reset");
        _screen = GetNode<BaseButton>("Screen");
        _display = GetNode<DisplayPanel>("Display");
        _screen.Pressed += () =>
        {
            Interrupt();
            ShowDisplay(true);
        };
        _reset.Pressed += () => Change(AudioLevels.Defaults, Expanded ? EventLevels.Defaults : null,"Master");
        foreach (var channel in Channels)
        {
            var row = GetNode(channel.ToString());
            // Keep the shared row intact. Editable child overrides reset control offsets on export.
            row.GetNode<Label>("Title").Text = channel switch
            {
                Channel.Master => "Общая громкость",
                Channel.Leaf => "Голос Листочка",
                Channel.Effects => "Игровые звуки",
                Channel.Ambience => "Окружающий мир",
                _ => throw new ArgumentOutOfRangeException(nameof(channel))
            };
            var slider = row.GetNode<HSlider>("Slider");
            var mute = row.GetNode<BaseButton>("Mute");
            slider.ValueChanged += _ => Edit(channel.ToString(), slider, mute);
            mute.Toggled += _ => Edit(channel.ToString(), slider, mute);
        }
        foreach(var name in new[]{"Speech","Music"})
        {
            var row=GetNode(name);
            row.GetNode<Label>("Title").Text=name=="Speech" ? "Рассказчица" : "Музыка";
            var slider=row.GetNode<HSlider>("Slider");
            var mute=row.GetNode<BaseButton>("Mute");
            slider.ValueChanged+=_=>Edit(name,slider,mute);
            mute.Toggled+=_=>Edit(name,slider,mute);
        }
        foreach(var mode in Enum.GetValues<NarrationMode>())
            GetNode<Button>("Modes/"+mode).Pressed+=()=>Change(_store.Data.Audio,_store.Data.Events! with { Mode=mode },"");
        VisibilityChanged += PageChanged;
        SetProcess(false);
    }

    internal void Bind(SettingsStore store, Windows.DisplayController display)
    {
        _store = store;
        _display.Bind(display, ShowNotice);
        if(Expanded)
        {
            GetNode<Control>("Modes").Show();
            for(int i=0;i<Mix.Length;i++)
            {
                var row=GetNode<Control>(Mix[i]);
                row.Show();
                row.Position=new(69,105+i*49);
                row.Size=new(690,49);
                foreach(var child in row.GetChildren())
                {
                    if(child is not Control c) continue;
                    if(c is Label label)
                    {
                        label.AddThemeFontSizeOverride("font_size",22);
                        label.Size=new(label.Size.X,49);
                    }
                    else
                    {
                        c.Scale=Vector2.One*.69f;
                        if(c is HSlider) c.Size=new(375,c.Size.Y);
                    }
                    c.Position=new(c is TextureButton ? 20 : c.Position.X,(49-c.Size.Y*c.Scale.Y)/2);
                }
            }
        }
        Refresh();
    }

    private void Edit(string channel,HSlider slider,BaseButton mute)
    {
        var mix=_store.Data;
        Volume value=new((int)slider.Value,mute.ButtonPressed);
        if(channel=="Speech") Change(mix.Audio,mix.Events! with { Speech=value },channel);
        else if(channel=="Music") Change(mix.Audio,mix.Events! with { Music=value },channel);
        else Change(mix.Audio.With(Enum.Parse<Channel>(channel),value),mix.Events,channel);
    }

    private void Change(AudioLevels levels,EventLevels? events,string channel)
    {
        _store.SetAudio(levels,events);
        Refresh();
        _preview.Stop();
        _sample = channel;
        _wait = 0.1;
        _savePending = true;
        SetProcess(true);
    }

    private void Refresh()
    {
        var mix=_store.Data;
        if(mix.Events is {} events)
            foreach(var mode in Enum.GetValues<NarrationMode>())
                GetNode<Button>("Modes/"+mode).SetPressedNoSignal(events.Mode==mode);
        foreach (var channel in Mix)
        {
            var row = GetNode(channel);
            var level=channel switch
            {
                "Speech"=>mix.Events?.Speech,
                "Music"=>mix.Events?.Music,
                _=>mix.Audio[Enum.Parse<Channel>(channel)]
            };
            if(level==null) continue;
            var slider = row.GetNode<HSlider>("Slider");
            slider.SetValueNoSignal(level.Percent);
            slider.Modulate = level.Muted ? new Color(0.7f, 0.7f, 0.7f) : Colors.White;
            row.GetNode<BaseButton>("Mute").SetPressedNoSignal(level.Muted);
            row.GetNode<Label>("Value").Text = $"{level.Percent}%";
        }
        ShowNotice();
    }

    // Coalesce a drag into one example and one local write after the last movement.
    public override void _Process(double delta)
    {
        _wait -= delta;
        if (_wait > 0) return;
        SetProcess(false);
        Flush();
        if (!IsVisibleInTree()) return;
        var mix = _store.Data.Audio;
        if(_sample is "Speech" or "Music")
        {
            bool speech=_sample=="Speech";
            if(mix.Master.Gain==0 || (speech ? _store.Data.Events!.Speech : _store.Data.Events!.Music).Gain==0) return;
            if(EventClips.Load(speech ? "N06" : "M02") is not {} clip) return;
            _preview.Bus=_sample;
            _preview.Stream=clip;
            _preview.Play();
            return;
        }
        foreach (var source in Sources)
        {
            if (_sample != "Master" && _sample != source.ToString()) continue;
            if (mix.Effective(source) == 0) continue;
            _preview.Bus = source.ToString();
            _preview.Stream = _clips[(int)source];
            _preview.Play();
            break;
        }
    }

    private void Flush()
    {
        if (!_savePending) return;
        _savePending = false;
        _store.Save();
        ShowNotice();
    }

    private void ShowNotice()
    {
        _notice.Text = _store.Notice;
        _notice.Visible = _notice.Text.Length > 0;
    }

    private void ShowDisplay(bool open)
    {
        foreach (var channel in Channels) GetNode<Control>(channel.ToString()).Visible = !open;
        foreach(var item in new[]{"Speech","Music","Modes"}) GetNode<Control>(item).Visible=Expanded && !open;
        GetNode<Control>("Note").Visible = _reset.Visible = _screen.Visible = !open;
        GetNode<Label>("Title").Text = open ? "Экран" : "Звук";
        _display.Visible = open;
        if (open) _display.Open();
        ShowNotice();
    }

    internal bool Back()
    {
        if (!_display.Visible) return false;
        if (!_display.Back()) ShowDisplay(false);
        return true;
    }

    private void PageChanged()
    {
        if (!IsVisibleInTree())
        {
            Interrupt();
        }
        else if (_store != null) ShowNotice();
    }

    internal void Interrupt()
    {
        SetProcess(false);
        Flush();
        _preview.Stop();
        _display.Interrupt();
        _screen.Disabled = true;
        _screen.Disabled = false;
        _reset.Disabled = true;
        _reset.Disabled = false;
        foreach(var mode in Enum.GetValues<NarrationMode>())
        {
            var choice=GetNode<Button>("Modes/"+mode);
            choice.Disabled=true;
            choice.Disabled=false;
        }
        foreach (var channel in Mix)
        {
            var row = GetNode(channel);
            // Godot otherwise keeps dragging when release occurs outside the window.
            var slider = row.GetNode<HSlider>("Slider");
            slider.Editable = false;
            slider.Editable = true;
            var button = row.GetNode<BaseButton>("Mute");
            button.Disabled = true;
            button.Disabled = false;
        }
    }

    public override void _ExitTree()
    {
        VisibilityChanged -= PageChanged;
        AudioShutdown.Stop(_preview);
    }
}
