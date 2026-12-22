using Godot;
using Pets.Rules;

namespace Pets;

// The map and the garden share this small, read-only rendering of one pot.
public partial class PotView : Node3D
{
    private PlantView _plant = null!;
    private MeshInstance3D _halo = null!;
    private StandardMaterial3D _earth = null!;
    private Color _dry;
    private PotState _state;

    public override void _Ready()
    {
        var clay = MapScenery.Model(this,"garden/pots",Vector3.Zero,1);
        clay.GetNode<Node3D>("Leaves").Hide();
        clay.GetNode<Node3D>("Flower").Hide();
        var soil = clay.GetNode<MeshInstance3D>("Soil");
        _earth = (StandardMaterial3D)soil.GetActiveMaterial(0).Duplicate();
        soil.SetSurfaceOverrideMaterial(0,_earth);
        _dry = _earth.AlbedoColor;
        _halo = SpringView.Ring(this,.875f,"c0ff64");
        _halo.Position = Vector3.Up*.83f;
        _plant = GD.Load<PackedScene>("res://garden/Plant.tscn").Instantiate<PlantView>();
        AddChild(_plant);
    }

    internal void Highlight(bool active) => _halo.Visible = active;

    internal void Render(PotState state, WaterResult water = WaterResult.None, double remaining = 0, int pickedSlot = -1)
    {
        if (_state == state && water == WaterResult.None) return;
        _state = state;
        _plant.Present(state,water,pickedSlot);
        Animate(remaining,0);
    }

    internal bool Animating => _plant.Animating;
    internal void Sow() => _plant.Sow();

    internal void Animate(double remaining,double seconds)
    {
        float t = 1 - (float)(remaining / Pot.Duration);
        float wet = Mathf.SmoothStep(0,.1f,t)*(1-Mathf.SmoothStep(.53f,1,t));
        _earth.AlbedoColor = _dry.Darkened(.44f*wet);
        _earth.Roughness = Mathf.Lerp(.32f,.11f,wet);
        _plant.Sample(t,(float)seconds);
    }

    internal Vector3 Watch(float t, LeafGaze gaze) => _plant.Watch(t,gaze);
    internal void StopWatching() => _plant.StopWatching();
    internal Vector3? RipePoint(int slot) => _plant.RipePoint(slot);
    internal int FruitAt(Camera3D camera, Vector2 at, ref float best) => _plant.FruitAt(camera,at,ref best);
    internal void SendHarvest(Node3D basket) => _plant.SendHarvest(basket);
}
