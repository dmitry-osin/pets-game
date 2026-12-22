using Godot;

namespace Pets;

public partial class Atmosphere : Node3D
{
    private static readonly StringName Drift = "drift";
    private Node3D _clouds = null!;
    private MeshInstance3D _grass = null!;
    private WorldEnvironment _world = null!;
    private StandardMaterial3D _cotton = null!;
    private Godot.Environment? _localAir;
    internal Godot.Environment Environment => _localAir ?? _world.Environment;
    private double _time;

    public override void _Ready()
    {
        _clouds = GetNode<Node3D>("Clouds");
        _grass = GetNode<MeshInstance3D>("Grass");
        _world = GetNode<WorldEnvironment>("../WorldEnvironment");
        _cotton = (StandardMaterial3D)_clouds.GetChild<MeshInstance3D>(0).GetActiveMaterial(0).Duplicate();
        foreach (MeshInstance3D cloud in _clouds.GetChildren()) cloud.MaterialOverride = _cotton;
    }

    internal void SetLight(float day, float dusk, float shade = 0, float warmth = 0)
    {
        // Never tint the shared sunrise used by a fresh greeting or replay.
        if (_localAir == null)
        {
            if (day == 0 && shade == 0) return;
            _localAir = (Godot.Environment)_world.Environment.Duplicate();
            _world.Environment = _localAir;
        }
        var air = _localAir;
        air.BackgroundColor = new Color(.28f,.69f,.98f).Lerp(new(.23f,.69f,1), day).Lerp(new(1,.54f,.52f), dusk);
        air.AmbientLightColor = new Color(.96f,.945f,1).Lerp(new(.91f,.96f,1), day).Lerp(new(.89f,.81f,1), dusk);
        air.AmbientLightEnergy = Mathf.Lerp(.42f,.38f, day) + .05f*dusk;
        air.FogLightColor = new Color(.86f,.94f,1).Lerp(new(1,.62f,.56f), dusk);
        air.FogDensity = Mathf.Lerp(.66f,.19f,day) + .32f*dusk;
        _cotton.AlbedoColor = new Color(1,.98f,.87f).Lerp(Colors.White,day).Lerp(new(1,.63f,.71f),dusk);
        _cotton.Emission = new Color(.82f,.86f,.95f).Lerp(new(1,.35f,.48f),dusk);
        if (shade <= 0) return;
        air.BackgroundColor = air.BackgroundColor.Lerp(new(.06f,.085f,.27f),shade)
            .Lerp(new(1,.66f,.49f),warmth);
        air.AmbientLightColor = air.AmbientLightColor.Lerp(new(.63f,.72f,1),shade);
        air.AmbientLightEnergy *= 1 - .49f*shade;
        air.FogLightColor = air.FogLightColor.Lerp(new(.16f,.21f,.51f),shade);
        _cotton.Emission *= 1 - .94f*shade;
        _cotton.AlbedoColor = _cotton.AlbedoColor.Lerp(new(.28f,.33f,.62f),shade);
    }

    public override void _Process(double delta)
    {
        // Keep both motions on the meadow clock so a pause freezes the light too.
        _time += delta;
        _clouds.Position = Vector3.Right * (float)(1.6 * System.Math.Sin(_time * 0.055));
        _grass.SetInstanceShaderParameter(Drift, (float)(0.12 * System.Math.Sin(_time * 0.61)));
    }
}
