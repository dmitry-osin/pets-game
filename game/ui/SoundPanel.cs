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
    private Channel _sample;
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
        _reset.Pressed += () => Change(AudioLevels.Defaults, Channel.Master);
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
            slider.ValueChanged += _ => Edit(channel, slider, mute);
            mute.Toggled += _ => Edit(channel, slider, mute);
        }
        VisibilityChanged += PageChanged;
        SetProcess(false);
    }

    internal void Bind(SettingsStore store, Windows.DisplayController display)
    {
        _store = store;
        _display.Bind(display, ShowNotice);
        Refresh();
    }

    private void Edit(Channel channel, HSlider slider, BaseButton mute)
    {
        var levels = _store.Data.Audio.With(channel, new((int)slider.Value, mute.ButtonPressed));
        Change(levels, channel);
    }

    private void Change(AudioLevels levels, Channel channel)
    {
        _store.SetAudio(levels);
        Refresh();
        _preview.Stop();
        _sample = channel;
        _wait = 0.1;
        _savePending = true;
        SetProcess(true);
    }

    private void Refresh()
    {
        foreach (var channel in Channels)
        {
            var row = GetNode(channel.ToString());
            var level = _store.Data.Audio[channel];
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
        foreach (var source in Sources)
        {
            if (_sample != Channel.Master && _sample != source) continue;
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
            if (_display.Visible) ShowDisplay(false);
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
        foreach (var channel in Channels)
        {
            var row = GetNode(channel.ToString());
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
        if (!_preview.HasStreamPlayback()) return;
        _preview.Stop();
        AudioShutdown.WaitForMix();
    }
}
