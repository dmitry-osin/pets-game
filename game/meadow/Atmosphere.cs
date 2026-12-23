using Godot;

namespace Pets;

public partial class Atmosphere : Node3D
{
    private static readonly StringName Drift = "drift";
    private static readonly StringName Rail = "rail";
    private Node3D _clouds = null!;
    private MeshInstance3D _grass = null!;
    private WorldEnvironment _world = null!;
    private Godot.Environment _morning = null!;
    private StandardMaterial3D _cotton = null!;
    private Godot.Environment? _localAir;
    internal Godot.Environment Environment => _localAir ?? _world.Environment;
    private double _time;

    public override void _Ready()
    {
        _clouds = GetNode<Node3D>("Clouds");
        _grass = GetNode<MeshInstance3D>("Grass");
        _world = GetNode<WorldEnvironment>("../WorldEnvironment");
        _morning = _world.Environment;
        _cotton = (StandardMaterial3D)_clouds.GetChild<MeshInstance3D>(0).GetActiveMaterial(0).Duplicate();
        foreach (MeshInstance3D cloud in _clouds.GetChildren()) cloud.MaterialOverride = _cotton;
    }

    internal void SetGroundOrigin(float x, float lap) =>
        _grass.SetInstanceShaderParameter(Rail, new Vector2(x, lap));

    internal void SetLight(float day, float dusk, float shade = 0, float warmth = 0)
    {
        // Never tint the shared sunrise used by a fresh greeting or replay.
        if (_localAir == null)
        {
            if (day == 0 && dusk == 0 && shade == 0) return;
            _world.Environment = _localAir = (Godot.Environment)_morning.Duplicate();
        }
        var air = _localAir;
        air.BackgroundColor = _morning.BackgroundColor.Lerp(NoonSky, day).Lerp(DuskSky, dusk);
        air.AmbientLightColor = _morning.AmbientLightColor.Lerp(NoonAir, day).Lerp(DuskAir, dusk);
        air.AmbientLightEnergy = Mathf.Lerp(Mathf.Lerp(_morning.AmbientLightEnergy,.38f,day),.355f,dusk);
        air.FogLightColor = _morning.FogLightColor.Lerp(NoonFog, day).Lerp(DuskFog, dusk);
        air.FogDepthBegin = Mathf.Lerp(_morning.FogDepthBegin,14,dusk);
        air.FogDensity = Mathf.Lerp(Mathf.Lerp(_morning.FogDensity,.255f,day),.58f,dusk);
        air.AdjustmentSaturation = Mathf.Lerp(_morning.AdjustmentSaturation,.93f,dusk);
        air.TonemapExposure = Mathf.Lerp(_morning.TonemapExposure,.97f,dusk);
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

    // Lighting D uses the midpoint of the two daytime palettes and the full dusk palette.
    private static readonly Color NoonSky = new Color(.23f,.69f,1).Lerp(new("6ac6f3"),.5f);
    private static readonly Color DuskSky = new("db87b4");
    private static readonly Color NoonAir = new Color("e7f2ff").Lerp(new("bddaff"),.5f);
    private static readonly Color DuskAir = new("a7a5ff");
    private static readonly Color NoonFog = new Color(.86f,.94f,1).Lerp(new("d7eaff"),.5f);
    private static readonly Color DuskFog = new("ecacc2");

    public override void _Process(double delta)
    {
        // Keep both motions on the meadow clock so a pause freezes the light too.
        _time += delta;
        _clouds.Position = Vector3.Right * (float)(1.6 * System.Math.Sin(_time * 0.055));
        _grass.SetInstanceShaderParameter(Drift, (float)(0.12 * System.Math.Sin(_time * 0.61)));
    }
}
