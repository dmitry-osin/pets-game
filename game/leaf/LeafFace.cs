using Godot;
using System.Collections.Generic;

namespace Pets;

public partial class LeafFace : Node
{
    // One expression may span several meshes, including the highlights on both eyes.
    private sealed class Shape(string name)
    {
        private readonly List<(MeshInstance3D Mesh, int Index)> _parts = [];
        private float _weight;

        public void Bind(MeshInstance3D part)
        {
            int index = part.FindBlendShapeByName(name);
            if (index >= 0)
                _parts.Add((part, index));
        }

        public void Set(float value)
        {
            if (_weight == value)
                return;
            _weight = value;
            foreach (var (mesh, index) in _parts)
                mesh.SetBlendShapeValue(index, value);
        }
    }

    private readonly Shape _right = new("LookRight");
    private readonly Shape _left = new("LookLeft");
    private readonly Shape _up = new("LookUp");
    private readonly Shape _down = new("LookDown");
    private readonly Shape _lids = new("Blink");
    private readonly Shape _brows = new("Lift");
    private readonly Shape _smile = new("Smile");
    private readonly Shape _surprise = new("Surprise");
    private Node3D _nose = null!;
    private Vector3 _rest;
    private float _blinkIn = 2.4f;
    private float _surprised = 1;
    private float _happy = 2;
    private float _sniff = 1;

    internal Vector2 Look { get; set; }
    internal float Interest { get; set; }
    internal float Sniff { get; private set; }

    public override void _Ready()
    {
        var model = GetNode("../Model");
        _nose = (Node3D)model.FindChild("ButtonNose", true, false);
        _rest = _nose.Position;
        Shape[] shapes = [_right, _left, _up, _down, _lids, _brows, _smile, _surprise];
        foreach (MeshInstance3D part in model.FindChildren("*", "MeshInstance3D", true, false))
            foreach (var shape in shapes)
                shape.Bind(part);
    }

    public void React(string cue)
    {
        switch (cue)
        {
            case "Blink": _blinkIn = 0; break;
            case "Surprise": _surprised = 0; break;
            case "Smile": _happy = 0; break;
            case "Sniff": _sniff = 0; break;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _blinkIn -= dt;
        if (_blinkIn < -0.22f)
            _blinkIn = (float)GD.RandRange(2.6, 4.8);

        float closed = Pulse(-_blinkIn, 0.09f, 0.13f);
        _lids.Set(closed);
        // Keep lateral fixation while the lids lower. Only the vertical
        // offset must collapse with the height of the iris.
        var gaze = new Vector2(Look.X, Look.Y * (1 - closed));
        _right.Set(Mathf.Max(gaze.X, 0));
        _left.Set(Mathf.Max(-gaze.X, 0));
        _up.Set(Mathf.Max(gaze.Y, 0));
        _down.Set(Mathf.Max(-gaze.Y, 0));

        float surprise = Pulse(_surprised += dt, 0.18f, 0.33f);
        float smile = Pulse(_happy += dt, 0.24f, 0.88f);
        _surprise.Set(surprise);
        _smile.Set(smile * (1 - surprise));
        _brows.Set(Mathf.Max(surprise, Interest * 0.52f));
        _sniff += dt;
        Sniff = Pulse(_sniff, 0.11f, 0.15f) + Pulse(_sniff - 0.28f, 0.11f, 0.18f);
        _nose.Position = _rest + new Vector3(0, -0.016f, 0.012f) * Sniff;
    }

    private static float Pulse(float time, float peak, float decay) =>
        Mathf.SmoothStep(0, peak, time) * (1 - Mathf.SmoothStep(peak, peak + decay, time));
}
