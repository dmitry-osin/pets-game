using Godot;
using Pets.Rules;

namespace Pets;

// All views sample the same sun. The clock stays in WorldSession, including during travel.
public partial class DayLight : Node
{
    [Signal] public delegate void EveningStartedEventHandler();

    private DirectionalLight3D _sun = null!, _bounce = null!;
    private Atmosphere _air = null!;
    private Foliage _plants = null!;
    private Visitors _visitors = null!;
    private Node3D _cottage = null!;
    private StandardMaterial3D _glass = null!, _sky = null!;
    private readonly OmniLight3D[] _lamps = new OmniLight3D[3];
    private readonly OmniLight3D[] _warm = new OmniLight3D[3];
    private const float RoomEnergy = .57f;
    private const float WindowEnergy = 1.65f * .68f;
    private static readonly Color MorningSun = new Color("ffe3bf").Lerp(new("ffd698"),.5f);
    private static readonly Color NoonSun = new Color("fffaf0").Lerp(new("ffedc8"),.5f);
    private static readonly Color DuskSun = new("ffac75");
    private static readonly Color DuskBounce = new("d1cfff");
    private static readonly Color DayBounce = new Color("e5edff").Lerp(DuskBounce,.5f);
    private readonly OmniLight3D _fill = new()
    {
        Name = "EveningFill", Visible = false, LightColor = new("ffe6be"),
        LightSpecular = 0, LightEnergy = 0, OmniRange = 4.7f
    };
    private static readonly Vector3 FillOffset = new(-.75f,1.75f,1.45f);
    private Node3D _pet = null!;
    private readonly DaySurfaces _surfaces = new();
    private Fireflies _flies = null!;
    private DayPhase? _phase;
    private float _invitation;
    private Sky? _last;

    private readonly record struct Sky(float Day, float Dusk, float Lamps, float Bloom)
    {
        public static Sky At(double seconds)
        {
            float t = (float)seconds;
            return new(Mathf.SmoothStep(60, 180, t), Mathf.SmoothStep(495, 600, t),
                Mathf.SmoothStep(600, 604, t), Mathf.SmoothStep(0, 95, t));
        }

        public float Mix(float morning, float noon, float evening) =>
            Mathf.Lerp(Mathf.Lerp(morning, noon, Day), evening, Dusk);

        public Color Tint(Color morning, Color noon, Color evening) =>
            morning.Lerp(noon, Day).Lerp(evening, Dusk);
    }

    public override void _Ready()
    {
        var world = GetParent<WorldStage>();
        _pet = world.Pet;
        AddChild(_fill);
        ProcessPriority = 100;
        SetProcess(false);
        _flies = world.Fireflies;
        var meadow = world.GetNode<Meadow>("Meadow");
        _sun = meadow.GetNode<DirectionalLight3D>("Sun");
        _bounce = meadow.GetNode<DirectionalLight3D>("Bounce");
        _air = meadow.GetNode<Atmosphere>("Atmosphere");
        _plants = meadow.Plants!;
        _plants.ShareBlooms(world.Layout);
        _visitors = meadow.Guests!;
        _cottage = meadow.GetNode<Node3D>("House/Cottage");
        _glass = Pane(_cottage.GetNode<MeshInstance3D>("Front/Front_glass"));
        for (int i = 0; i < _lamps.Length; i++)
        {
            var room = (Location)i;
            var set = world.Layout.Resolve(room).GetNode<Node3D>("Scenery");
            _warm[i] = set.GetNode<OmniLight3D>("WarmLight");
            _warm[i].LightSpecular = .2f;
            var pane = set.GetNode<MeshInstance3D>($"{room}Set/{room}Set_sky");
            _sky ??= Pane(pane);
            pane.MaterialOverride = _sky;
            _lamps[i] = new OmniLight3D
            {
                Name = "RoomLamp", Position = new(0, 3.43f, -3.43f), OmniRange = 5.4f,
                LightColor = new("ffbc61"), LightSpecular = .28f, Visible = false
            };
            set.AddChild(_lamps[i]);
        }
    }

    // Keep the fill in world space so turning or rolling never swings the light.
    public override void _Process(double delta) => _fill.GlobalPosition = _pet.GlobalPosition + FillOffset;

    internal void BindSurfaces(WorldStage world) => _surfaces.Bind(world);

    public override void _ExitTree() => _surfaces.Unbind();

    private static StandardMaterial3D Pane(MeshInstance3D pane)
    {
        var local = (StandardMaterial3D)pane.GetActiveMaterial(0).Duplicate();
        local.EmissionEnabled = true;
        pane.MaterialOverride = local;
        return local;
    }

    internal void Apply(double activeSeconds, WorldMode mode)
    {
        if (mode == WorldMode.Replay) activeSeconds = 0;
        var phase = WorldClock.PhaseAt(activeSeconds);
        _flies.SetEvening(phase == DayPhase.Evening && mode is not (WorldMode.Start or WorldMode.Replay));
        bool crossed = _phase.HasValue && _phase != phase && phase == DayPhase.Evening;
        if (_phase != phase)
        {
            if (_phase == null || phase != DayPhase.Day)
                foreach (var lamp in _lamps) lamp.Visible = phase == DayPhase.Evening;
            _phase = phase;
        }

        var sky = Sky.At(activeSeconds);
        if (_last?.Day != sky.Day || _last?.Dusk != sky.Dusk)
        {
            SetLighting(sky,0,0);
            _visitors.VisitInterval = sky.Mix(1,.72f,1.85f);
        }
        if (_last?.Day != sky.Day || _last?.Dusk != sky.Dusk || _last?.Bloom != sky.Bloom)
            _plants.SetLight(1 - sky.Day, .45f * (1 - sky.Bloom) + .78f * sky.Dusk);
        bool fade = _last?.Lamps != sky.Lamps;
        _last = sky;
        if (fade)
        {
            _glass.Emission = new Color(1,.46f,.09f) * (1.17f * sky.Lamps);
            foreach (var lamp in _lamps) lamp.LightEnergy = RoomEnergy * sky.Lamps;
        }
        if (fade || mode == WorldMode.Start) UpdateWindows();
        if (crossed) EmitSignal(SignalName.EveningStarted);
    }

    private void SetLighting(Sky sky, float shade, float warmth)
    {
        _sun.RotationDegrees = new(sky.Mix(-42.5f,-60.5f,-20),sky.Mix(-62,-28,54),0);
        _sun.LightEnergy = sky.Mix(.64f,.655f,.315f) * (1 - .78f*shade);
        _sun.LightSpecular = Mathf.Lerp(.375f,.27f,sky.Dusk);
        // Fixed-radius filtering avoids speckled penumbrae on overlapping leaves and antennae.
        _sun.LightAngularDistance = 0;
        _sun.ShadowBlur = Mathf.Lerp(2f,2.4f,sky.Dusk);
        _sun.LightColor = sky.Tint(MorningSun,NoonSun,DuskSun)
            .Lerp(new(.57f,.69f,1),shade).Lerp(new(1,.64f,.38f),warmth);
        _bounce.LightColor = DayBounce.Lerp(DuskBounce,sky.Dusk);
        _bounce.LightEnergy = sky.Mix(.105f,.095f,.06f) * (1 - .61f*shade);
        foreach (var lamp in _warm) lamp.LightEnergy = Mathf.Lerp(.275f,.23f,sky.Dusk);
        _fill.LightEnergy = .26f * sky.Dusk * (1 - shade);
        _fill.Visible = _fill.LightEnergy > 0;
        SetProcess(_fill.Visible);
        if (_fill.Visible) _fill.GlobalPosition = _pet.GlobalPosition + FillOffset;
        _surfaces.SetDusk(sky.Dusk);
        _sky.AlbedoColor = sky.Tint(new(.54f,.85f,1),new(.46f,.83f,1),new(1,.61f,.57f))
            .Lerp(new(.08f,.12f,.41f),shade).Lerp(new(1,.72f,.55f),warmth);
        _sky.Emission = _sky.AlbedoColor * (.13f + .18f * sky.Dusk);
        _air.SetLight(sky.Day,sky.Dusk,shade,warmth);
    }

    internal void Moonlight(double seconds, float shade, float dawn)
    {
        // Fade from the saved sun angle to morning under the moon, even after re-entry.
        var sky = Sky.At(seconds);
        float previous = 1 - Mathf.SmoothStep(0,.7f,dawn);
        SetLighting(sky with { Day = sky.Day*previous, Dusk = sky.Dusk*previous },
            shade, 3.2f*dawn*(1-dawn));
        foreach (var lamp in _lamps) lamp.LightEnergy = RoomEnergy * sky.Lamps * (1 - .94f*shade)*previous;
    }

    internal void Sunrise()
    {
        _last = null;
        Apply(0,WorldMode.Location);
    }

    internal void Invite(float strength)
    {
        _invitation = strength;
        UpdateWindows();
    }

    internal void UpdateWindows()
    {
        if (_cottage.GetNode<Node3D>("Interior").Visible)
            ProjectInterior(_cottage);
        else
            WorldPreview.Windows(_cottage, WindowEnergy * (_last?.Lamps ?? 0) + _invitation);
    }

    internal void Project(SubViewport view, bool cutaway)
    {
        var sun = view.GetNode<DirectionalLight3D>("Sun");
        sun.Rotation = _sun.Rotation;
        sun.LightColor = _sun.LightColor;
        sun.LightEnergy = _sun.LightEnergy;
        sun.LightSpecular = _sun.LightSpecular;
        sun.LightAngularDistance = _sun.LightAngularDistance;
        sun.ShadowBlur = _sun.ShadowBlur;
        sun.ShadowOpacity = _sun.ShadowOpacity;
        var rim = view.GetNode<DirectionalLight3D>(cutaway ? "Rim" : "Fill");
        rim.LightColor = _bounce.LightColor;
        rim.LightEnergy = (cutaway ? 1f : .68f) * (1 - .5f * (_last?.Dusk ?? 0));
        var camera = view.GetNode<Camera3D>("Camera");
        if (camera.Environment.ResourcePath.Length != 0)
            camera.Environment = (Godot.Environment)camera.Environment.Duplicate();
        var env = camera.Environment;
        var air = _air.Environment;
        env.AmbientLightColor = air.AmbientLightColor;
        env.AmbientLightEnergy = air.AmbientLightEnergy + .09f;
        env.TonemapExposure = air.TonemapExposure;
        env.AdjustmentEnabled = true;
        env.AdjustmentSaturation = air.AdjustmentSaturation;
        if (cutaway) env.BackgroundColor = air.BackgroundColor;
        var cottage = view.GetNode<Node3D>("House");
        if (cutaway)
        {
            // The glass must keep the same dissolving edge as the rest of the facade.
            var glass = cottage.GetNode<MeshInstance3D>("Front/Front_glass");
            ((ShaderMaterial)glass.GetActiveMaterial(0)).SetShaderParameter("glow", _glass.Emission);
        }
        ProjectInterior(cottage);
    }

    private void ProjectInterior(Node3D cottage)
    {
        WorldPreview.Windows(cottage, WindowEnergy * (_last?.Lamps ?? 0) * cottage.Scale.X, inside:true);
        var glow = cottage.GetNodeOrNull<Node3D>("WindowLight");
        for (int i = 0; i < _lamps.Length; i++)
        {
            var room = (Location)i;
            cottage.GetNode<MeshInstance3D>($"Interior/{room}Set/{room}Set_sky").MaterialOverride = _sky;
            if (glow != null) glow.GetChild<OmniLight3D>(i).Visible = _lamps[i].Visible;
        }
    }
}
