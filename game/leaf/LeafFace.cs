using Godot;
using Pets.Rules;
using System.Collections.Generic;

namespace Pets;

public partial class LeafFace : Node
{
    // One expression may span several meshes, including the highlights on both eyes.
    internal sealed class Shape(string name, bool? leftEye = null)
    {
        private readonly List<(MeshInstance3D Mesh, int Index)> _parts = [];
        private float _weight;

        public void Bind(MeshInstance3D part)
        {
            // Catchlights have a numeric suffix after the eye side.
            if (leftEye.HasValue && !part.Name.ToString().StartsWith("Coat") && ((string)part.Name).TrimEnd('0', '1').EndsWith('L') != leftEye.Value)
                return;
            int index = part.FindBlendShapeByName(name);
            if (index >= 0)
            {
                _parts.Add((part, index));
                Apply(part, index);
            }
        }

        public void Set(float value)
        {
            if (_weight == value)
                return;
            _weight = value;
            foreach (var (mesh, index) in _parts)
                Apply(mesh, index);
        }

        private void Apply(MeshInstance3D mesh, int index)
        {
            mesh.SetBlendShapeValue(index, _weight);
            if (name == "Blink" && mesh.MaterialOverride is ShaderMaterial coat)
                coat.SetShaderParameter("blink", _weight);
        }
    }

    private readonly Shape _leftOut = new("LookRight", true);
    private readonly Shape _leftIn = new("LookLeft", true);
    private readonly Shape _rightIn = new("LookRight", false);
    private readonly Shape _rightOut = new("LookLeft", false);
    private readonly Shape _up = new("LookUp");
    private readonly Shape _down = new("LookDown");
    private readonly Shape _lids = new("Blink");
    private readonly Shape _brows = new("Lift");
    private readonly Shape _smile = new("Smile");
    private readonly Shape _surprise = new("Surprise");
    private readonly Shape _open = new("Nibble");
    private readonly Shape _chew = new("Chew");
    private readonly Shape _puff = new("Puff");
    private readonly Shape _lick = new("Lick");
    private readonly Shape _sip = new("Sip");
    internal float Nibble, Chew, Puff, Lick, Sip;
    private Node3D _nose = null!;
    private Vector3 _rest;
    private float _blinkIn = 2.4f;
    private float _surprised = 1;
    private float _happy = 2;
    private float _sniff = 1;
    private float _tasteAge = 2;
    private Flavor _flavor;
    internal float TartShake { get; private set; }

    internal void Taste(Flavor flavor)
    {
        _flavor = flavor;
        _tasteAge = 0;
        React("Smile");
        if (flavor == Flavor.Sweet) Voice.PlayCue("purr");
        if (flavor == Flavor.Sour) Voice.PlayCue("snuffle");
    }
    internal Voice Voice { get; private set; } = null!;

    internal float Repose;
    internal float Yawn, SlowBlink;
    private float _restLids, _yawn;
    internal float Contentment, Laugh, Squint, Wrinkle;
    internal Vector2 TipLook;
    internal float Converge;
    internal Vector2 Look { get; set; }
    internal float Interest { get; set; }
    internal float Sniff { get; private set; }

    public override void _Ready()
    {
        Voice = GetNode<Voice>("../Voice");
        var model = GetNode("../Model");
        _nose = (Node3D)model.FindChild("ButtonNose", true, false);
        _rest = _nose.Position;
        Shape[] shapes = [_leftOut, _leftIn, _rightIn, _rightOut, _up, _down, _lids, _brows, _smile, _surprise, _open, _chew, _puff, _lick, _sip];
        foreach (MeshInstance3D part in model.FindChildren("*", "MeshInstance3D", true, false))
            foreach (var shape in shapes)
                shape.Bind(part);
    }

    internal void BindAge(MeshInstance3D mesh)
    {
        Shape[] shapes = [_leftOut, _leftIn, _up, _down, _lids, _brows, _smile, _surprise, _open, _chew, _puff, _lick, _sip];
        foreach (var shape in shapes) shape.Bind(mesh);
    }

    internal void EndGreeting()
    {
        _happy = 2;
        _blinkIn = 2.4f;
        Look = Vector2.Zero;
        Interest = 0;
        Voice.EndGreeting();
        _Process(0);
    }

    internal void DeferBlink(float seconds)
    {
        // Let an active blink finish, and keep explicit splash reactions immediate.
        if (_blinkIn > 0) _blinkIn = Mathf.Max(_blinkIn, seconds);
    }

    public void React(string cue)
    {
        switch (cue)
        {
            case "Blink": _blinkIn = 0; break;
            case "Surprise": _surprised = 0; break;
            case "Smile": _happy = 0; break;
            case "Sniff":
                _sniff = 0;
                Voice.PlayCue("sniff");
                break;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        // Release the expression over a few frames without delaying gaze or touch.
        _restLids = Mathf.MoveToward(_restLids, Mathf.Max(Repose * .78f, SlowBlink), 8 * dt);
        _yawn = Mathf.MoveToward(_yawn, Yawn, 8 * dt);
        if (_restLids == 0 || _blinkIn <= 0) _blinkIn -= dt;
        if (_blinkIn < -0.22f)
            _blinkIn = (float)GD.RandRange(2.6, 4.8);

        _tasteAge += dt;
        float savor = Pulse(_tasteAge, .24f, .66f);
        float wrinkle = Mathf.Max(Wrinkle, _flavor == Flavor.Sour ? savor : 0);
        TartShake = _flavor == Flavor.Sour ? .14f * savor * Mathf.Sin(30 * _tasteAge) : 0;
        float lick = Mathf.Max(Lick, _flavor == Flavor.Juicy ? Pulse(_tasteAge - .36f, .2f, .31f) : 0);
        float closed = Mathf.Max(Pulse(-_blinkIn, 0.09f, 0.13f), _flavor == Flavor.Sweet ? savor : 0);
        closed = Mathf.Max(closed, Mathf.Max(Squint, Contentment));
        closed = Mathf.Max(closed, _restLids);
        _lids.Set(closed);
        // Keep lateral fixation while the lids lower. Only the vertical
        // offset must collapse with the height of the iris.
        var gaze = Look.Lerp(TipLook, Mathf.Abs(TipLook.Y)) * (1 - wrinkle);
        gaze.Y *= 1 - closed;
        float left = Mathf.Lerp(gaze.X - wrinkle, -1, Converge);
        float right = Mathf.Lerp(gaze.X + wrinkle, 1, Converge);
        _leftOut.Set(Mathf.Max(left, 0));
        _leftIn.Set(Mathf.Max(-left, 0));
        _rightIn.Set(Mathf.Max(right, 0));
        _rightOut.Set(Mathf.Max(-right, 0));
        _up.Set(Mathf.Max(gaze.Y, 0));
        _down.Set(Mathf.Max(-gaze.Y, 0));

        float surprise = Pulse(_surprised += dt, 0.18f, 0.33f);
        float smile = Pulse(_happy += dt, 0.24f, 0.88f);
        smile = Mathf.Max(smile, Mathf.Max(Repose * 0.7f, Mathf.Max(Contentment, Laugh)));
        surprise *= 1 - smile;
        float chew = Chew * (1 - lick) * (1 - .66f * savor);
        float free = Mathf.Max(0, 1 - Nibble - chew - lick - Sip);
        surprise = Mathf.Max(surprise, _yawn);
        _surprise.Set(surprise * free);
        _smile.Set(smile * (1 - surprise) * free);
        _open.Set(Nibble);
        _chew.Set(chew);
        _puff.Set(Puff);
        _lick.Set(lick);
        _sip.Set(Sip);
        _brows.Set(Mathf.Max(surprise, Mathf.Max(Interest * 0.52f, Laugh * 0.7f)));
        _sniff += dt;
        Sniff = Pulse(_sniff, 0.11f, 0.15f) + Pulse(_sniff - 0.28f, 0.11f, 0.18f);
        _nose.Position = _rest + new Vector3(0, -0.016f, 0.012f) * Sniff
            + new Vector3(0, 0.012f, 0.026f) * wrinkle;
    }

    private static float Pulse(float time, float peak, float decay) =>
        Mathf.SmoothStep(0, peak, time) * (1 - Mathf.SmoothStep(peak, peak + decay, time));
}
