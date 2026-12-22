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
            var pane = set.GetNode<MeshInstance3D>($"{room}Set/{room}Set_sky");
            _sky ??= Pane(pane);
            pane.MaterialOverride = _sky;
            _lamps[i] = new OmniLight3D
            {
                Name = "RoomLamp", Position = new(0, 3.43f, -3.43f), OmniRange = 5.4f,
                LightColor = new("ffbc61"), Visible = false
            };
            set.AddChild(_lamps[i]);
        }
    }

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
            foreach (var lamp in _lamps) lamp.LightEnergy = 1.12f * sky.Lamps;
            UpdateWindows();
        }
        if (crossed) EmitSignal(SignalName.EveningStarted);
    }

    private void SetLighting(Sky sky, float shade, float warmth)
    {
        _sun.RotationDegrees = new(sky.Mix(-46,-69,-24),sky.Mix(-62,-18,54),0);
        _sun.LightEnergy = sky.Mix(.83f,.92f,.84f) * (1 - .78f*shade);
        _sun.LightColor = sky.Tint(new(1,.875f,.634f),new(1,.976f,.93f),new(1,.645f,.425f))
            .Lerp(new(.57f,.69f,1),shade).Lerp(new(1,.64f,.38f),warmth);
        _bounce.LightColor = sky.Tint(new(1,.96f,.78f),Colors.White,new(.96f,.87f,1));
        _bounce.LightEnergy = sky.Mix(.19f,.17f,.27f) * (1 - .61f*shade);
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
        foreach (var lamp in _lamps) lamp.LightEnergy = 1.12f * sky.Lamps * (1 - .94f*shade)*previous;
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

    internal void UpdateWindows() =>
        WorldPreview.Windows(_cottage, 1.65f * (_last?.Lamps ?? 0) + _invitation);

    internal void Project(SubViewport view, bool cutaway)
    {
        var sun = view.GetNode<DirectionalLight3D>("Sun");
        sun.Rotation = _sun.Rotation;
        sun.LightColor = _sun.LightColor;
        sun.LightEnergy = _sun.LightEnergy;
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
        if (cutaway) env.BackgroundColor = air.BackgroundColor;
        var cottage = view.GetNode<Node3D>("House");
        if (cutaway)
        {
            // The glass must keep the same dissolving edge as the rest of the facade.
            var glass = cottage.GetNode<MeshInstance3D>("Front/Front_glass");
            ((ShaderMaterial)glass.GetActiveMaterial(0)).SetShaderParameter("glow", _glass.Emission);
        }
        WorldPreview.Windows(cottage, 1.65f * (_last?.Lamps ?? 0), inside:true);
        var glow = cottage.GetNodeOrNull<Node3D>("WindowLight");
        for (int i = 0; i < _lamps.Length; i++)
        {
            var room = (Location)i;
            cottage.GetNode<MeshInstance3D>($"Interior/{room}Set/{room}Set_sky").MaterialOverride = _sky;
            if (glow != null) glow.GetChild<OmniLight3D>(i).Visible = _lamps[i].Visible;
        }
    }
}
