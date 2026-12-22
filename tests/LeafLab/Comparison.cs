using Godot;
using System;

namespace LeafLab;

public partial class Comparison : Node3D
{
    private static readonly string[] Clips = [
        "Idle", "Explore", "Crawl", "Chase", "Settle", "GreetingPeek", "GreetingCrawl", "GreetingWave",
        "Nuzzle", "Giggle", "Carry", "BallNose", "BallHead", "BallPaws", "BallCheer", "BallClimb",
        "BallPeek", "BallPop", "StepStair", "SlideLeaf", "CurlUp", "Nest", "StretchYawn", "WakeStretch", "Roll"
    ];
    private static readonly string[] Shapes = [
        "", "Blink", "LookLeft", "LookRight", "LookUp", "LookDown", "Lift",
        "Smile", "Surprise", "Nibble", "Chew", "Puff", "Lick", "Sip"
    ];
    private ModelPreview _reference = null!, _candidate = null!;
    private HSlider _timeline = null!;
    private Button _pause = null!;
    private string _expression = "";
    private bool _paused, _close;
    private float _phase;

    public override void _Ready()
    {
        _reference = new(this, ModelPreview.Load("leaf_reference.glb"), -1.65f);
        _candidate = new(this, ModelPreview.Load("../../game/leaf/leaf.glb"), 1.65f);
        var clips = GetNode<OptionButton>("Controls/Clips");
        var shapes = GetNode<OptionButton>("Controls/Shapes");
        _timeline = GetNode<HSlider>("Controls/Timeline");
        _pause = GetNode<Button>("Controls/Pause");
        foreach (string clip in Clips) clips.AddItem(clip);
        foreach (string shape in Shapes) shapes.AddItem(shape == "" ? "Авто" : shape);
        clips.ItemSelected += SelectClip;
        shapes.ItemSelected += index => { _expression = Shapes[index]; Apply(); };
        _timeline.ValueChanged += value => { SetPaused(true); Seek((float)value); };
        _pause.Pressed += () => SetPaused(!_paused);
        GetNode<Button>("Controls/Repeat").Pressed += () => { Seek(0); SetPaused(false); };
        GetNode<Button>("Controls/Close").Toggled += close =>
        {
            _close = close;
            GetNode<MeshInstance3D>("Floor").Visible = !close;
            Apply();
        };
        SelectClip(0);
    }

    private void SelectClip(long index)
    {
        string clip = Clips[index];
        _reference.Start(clip);
        _candidate.Start(clip);
        if (Math.Abs(_reference.Duration - _candidate.Duration) > .001)
            throw new InvalidOperationException($"Clip duration mismatch for {clip}");
        Seek(0);
        SetPaused(false);
    }

    private void SetPaused(bool paused)
    {
        _paused = paused;
        _pause.Text = paused ? "Продолжить" : "Пауза";
    }

    private void Seek(float value, double delta = 0)
    {
        _phase = value;
        _timeline.SetValueNoSignal(value);
        Apply(delta);
    }

    private void Apply(double delta = 0)
    {
        _reference.Sample(_phase, _expression, _close, delta);
        _candidate.Sample(_phase, _expression, _close, delta);
    }

    public override void _Process(double delta)
    {
        if (!_paused) Seek((_phase + (float)(delta / _reference.Duration)) % 1f, delta);
    }
}
