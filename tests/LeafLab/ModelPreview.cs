using Godot;
using System;
using System.Collections.Generic;
using Pets;

namespace LeafLab;

internal sealed class ModelPreview
{
    private readonly Skeleton3D _rig;
    private readonly AnimationPlayer _player;
    private readonly Dictionary<string, string> _names = new();
    private readonly List<(MeshInstance3D Mesh, int Index, string Shape)> _expressions = new();
    private readonly TouchPose _touch = new();
    private readonly BallPose _ball = new();
    private readonly MeshInstance3D _prop;
    private readonly Node3D _model;
    private readonly Vector3 _home;
    private string _clip = "";

    internal double Duration { get; private set; }

    internal static Node3D Load(string relativePath)
    {
        using var document = new GltfDocument();
        using var state = new GltfState();
        string file = System.IO.Path.GetFullPath(relativePath, ProjectSettings.GlobalizePath("res://"));
        var result = document.AppendFromFile(file, state);
        if (result != Error.Ok)
            throw new InvalidOperationException($"Cannot load {relativePath} ({result})");
        // Sample the same raw keys on both sides, including rest tracks on clip changes.
        return (Node3D)document.GenerateScene(state, 30, false, false);
    }

    internal ModelPreview(Node3D stage, Node3D model, float x)
    {
        _model = model;
        _home = new Vector3(x, 0, 0);
        model.Position = _home;
        stage.AddChild(model);
        _player = (AnimationPlayer)model.FindChild("AnimationPlayer", true, false);
        foreach (var name in _player.GetAnimationList())
            _names.Add(name.Replace("-loop", ""), name);
        _rig = (Skeleton3D)model.FindChild("Skeleton3D", true, false);
        _rig.ModifierCallbackModeProcess = Skeleton3D.ModifierCallbackModeProcessEnum.Manual;
        _rig.AddChild(_touch);
        _rig.AddChild(_ball);
        foreach (MeshInstance3D part in model.FindChildren("*", "MeshInstance3D", true, false))
            for (int i = 0; i < part.GetBlendShapeCount(); i++)
                _expressions.Add((part, i, ((ArrayMesh)part.Mesh).GetBlendShapeName(i)));
        _prop = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = .43f, Height = .86f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("df5540"), Roughness = .46f },
            Visible = false
        };
        model.AddChild(_prop);
    }

    internal void Start(string clip)
    {
        _clip = clip;
        var key = _names[clip == "Roll" ? "Idle" : clip];
        _player.Play(key);
        _player.Pause();
        Duration = clip == "Roll" ? 4 : _player.GetAnimation(key).Length;
        _prop.Visible = clip.StartsWith("Ball", StringComparison.Ordinal);
        _prop.Position = clip switch
        {
            "BallHead" => new(-.67f, 1.91f, .43f),
            "BallClimb" => new(-1.01f, .43f, .62f),
            "BallPop" => new(-1.23f, .60f, .65f),
            "BallPaws" => new(-1.22f, .43f, .58f),
            "BallCheer" or "BallPeek" => new(-1.19f, .43f, .64f),
            _ => new(-1.27f, .72f, .89f)
        };
    }

    internal void Sample(float phase, string expression, bool close, double delta)
    {
        var lift = _clip == "Carry" ? .32f : 0f;
        _model.Position = _home + Vector3.Up * lift;
        _model.Scale = Vector3.One * (close ? 1.52f : 1);
        _player.Seek(phase * _player.CurrentAnimationLength, true);
        // Greeting clips cross the stage. Follow them within each half of the viewport.
        if (close || _clip is "GreetingPeek" or "GreetingCrawl")
        {
            int bone = _rig.FindBone(close ? "Skull" : "Body03");
            var center = _rig.ToGlobal(_rig.GetBoneGlobalPose(bone).Origin);
            _model.Position += Vector3.Right * (_home.X - center.X);
            if (close) _model.Position += Vector3.Up * (.81f - center.Y);
        }
        float pulse = Mathf.Pow(Mathf.Sin(Mathf.Pi * phase), 2);
        _touch.Roll = _clip == "Roll" ? Mathf.SmoothStep(0, .74f, pulse) : 0;
        if (_clip is "BallPaws" or "BallNose" or "BallHead" or "BallClimb" or "BallPop")
            _ball.Reach(_clip, _prop.GlobalPosition, pulse);
        else
            _ball.Release();
        _rig.Advance(delta);
        foreach (var (mesh, i, shape) in _expressions)
        {
            float value = expression == "" ? AutoExpression(shape, phase, pulse) : shape == expression ? 1 : 0;
            mesh.SetBlendShapeValue(i, value);
        }
    }

    private float AutoExpression(string shape, float phase, float pulse) => shape switch
    {
        "Blink" when _clip is "CurlUp" or "Nest" => _clip == "Nest" ? 1 : Mathf.SmoothStep(.15f,.8f,phase),
        "Blink" when _clip == "WakeStretch" => 1 - Mathf.SmoothStep(.1f, .65f, phase),
        "Blink" => Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(phase - .75f) * 16),
        "Surprise" when _clip == "StretchYawn" => pulse,
        "Smile" when _clip is "Giggle" or "GreetingWave" or "BallCheer" or "Nuzzle" => pulse,
        "Lift" when _clip is "GreetingPeek" or "BallPeek" => pulse,
        _ => 0
    };
}
