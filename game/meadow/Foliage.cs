using Godot;
using System.Collections.Generic;

namespace Pets;

public partial class Foliage : Node3D
{
    [Export] public PackedScene GrassModel { get; set; } = null!;
    [Export] public PackedScene BushModel { get; set; } = null!;
    [Export] public PackedScene HedgeModel { get; set; } = null!;
    [Export] public PackedScene RosetteModel { get; set; } = null!;
    [Export] public Shader Wind { get; set; } = null!;

    private static readonly StringName Seconds = "seconds", Shake = "shake", DewLoss = "dew_loss";
    private readonly List<Plant> _plants = [];
    private readonly List<ShaderMaterial> _materials = [];
    private ShaderMaterial _flowers = null!;
    private readonly List<(Node3D Petal, Transform3D Open, Vector3 Axis)> _petals = [];
    private float _fold = -1;
    private static readonly StringName Moisture = "moisture", Fold = "fold";
    private readonly List<Node3D> _feet = [];
    private GrassPatch _grass = null!;
    private BallBody _ball = null!;
    private CpuParticles3D _drops = null!;
    private MeadowAudio _sound = null!;
    private LeafTravel _travel = null!;
    private int _raised;
    private Plant _bush = null!;
    private bool _greeting;
    private float _time;

    private sealed class Plant(Node3D root, MeshInstance3D mesh, bool flower)
    {
        public readonly Node3D Root = root;
        public readonly MeshInstance3D Mesh = mesh;
        public readonly bool Flower = flower;
        private readonly Vector3 _rest = mesh.Rotation;
        public readonly Vector2 Center = new(root.GlobalPosition.X, root.GlobalPosition.Z);
        public float Amplitude, Age = 1;
        public bool Contact, ShakingDew;
        private bool _touching;

        public void Nudge(float strength)
        {
            Age = 0;
            Amplitude = strength;
        }

        public void Update(float delta, MeadowAudio sound)
        {
            if (Contact && !_touching && Age > 0.22f)
            {
                Nudge(Flower ? 0.26f : 0.095f);
                sound.PlayAt("brush", Root.GlobalPosition);
            }
            _touching = Contact;
            Contact = false;
            if (Age >= 1)
                return;

            Age = Mathf.Min(Age + delta, 1);
            float decay = (1 - Age) * (1 - Age);
            // Rotate the flower itself so the pick ray follows the moving petals.
            float angle = Amplitude * decay * Mathf.Sin(Age * (Flower ? 19 : 32));
            if (Flower || Root == Mesh)
                Mesh.Rotation = _rest + Vector3.Forward * angle;
            else
                Mesh.SetInstanceShaderParameter(Shake, angle);
            if (ShakingDew)
            {
                Mesh.SetInstanceShaderParameter(DewLoss, Age < 0.8f ? 1f : 0f);
                ShakingDew = Age < 1;
            }
        }
    }

    private ShaderMaterial Material(string? flag = null)
    {
        var material = new ShaderMaterial { Shader = Wind };
        if (flag != null)
            material.SetShaderParameter(flag, true);
        _materials.Add(material);
        return material;
    }

    private static Mesh ModelMesh(PackedScene source)
    {
        var model = source.Instantiate();
        var mesh = ((MeshInstance3D)model.FindChild("*", true, false)).Mesh;
        model.Free();
        return mesh;
    }

    public override void _Ready()
    {
        var meadow = GetParent<LocationView>();
        _ball = meadow.GetNode<BallBody>("Ball");
        _drops = GetNode<CpuParticles3D>("Drops");
        _sound = meadow.Stage.Audio;
        _travel = meadow.Stage.Pet.GetNode<LeafTravel>("Travel");
        foreach (Node3D foot in meadow.Stage.Pet.FindChildren("Foot*", "MeshInstance3D", true, false))
            _feet.Add(foot);

        var patch = GetNode<MultiMeshInstance3D>("Blades");
        _grass = new GrassPatch(patch, ModelMesh(GrassModel));
        patch.MaterialOverride = Material("lawn");
        var leaves = Material("canopy");
        foreach (MeshInstance3D tree in meadow.GetNode("Scenery").FindChildren("MorningTree", "MeshInstance3D", true, false))
            tree.MaterialOverride = leaves;

        _flowers = Material("flower");
        foreach (Node3D flower in GetNode("Flowers").GetChildren())
            Register(flower, flower.GetChild<MeshInstance3D>(0), true, _flowers);
        RegisterBlossoms(meadow);
        var breeze = Material();
        var bush = meadow.GetNode<Node3D>("PlayArea/Obstacles/Bush");
        var crown = bush.GetNode<MeshInstance3D>("Crown");
        crown.Mesh = ModelMesh(BushModel);
        _bush = Register(bush, crown, false, breeze);
        foreach (Node3D shrub in GetNode("Shrubs").GetChildren())
            Register(shrub, shrub.GetChild<MeshInstance3D>(0), false, breeze);
        SetHedges(meadow.GetNode("Background"), bush);
    }

    // Replace the editor previews, keeping the scene's pick targets and petal hinges.
    private void RegisterBlossoms(Node meadow)
    {
        var model = RosetteModel.Instantiate();
        var pollen = model.GetNode<MeshInstance3D>("Pollen").Mesh;
        foreach (MeshInstance3D bloom in GetTree().GetNodesInGroup("blossoms"))
        {
            if (!meadow.IsAncestorOf(bloom)) continue;
            bloom.Mesh = pollen;
            _plants.Add(new(bloom, bloom, true));
            foreach (MeshInstance3D petal in bloom.GetChildren())
            {
                petal.Mesh = model.GetNode<MeshInstance3D>(petal.Name.ToString()).Mesh;
                _petals.Add((petal, petal.Transform, petal.Basis.X.Normalized()));
            }
        }
        model.Free();
    }

    private void SetHedges(Node background, Node bush)
    {
        var hedge = ModelMesh(HedgeModel);
        foreach (var side in new[] { "Left", "Right" })
        {
            var flank = bush.GetNode<MeshInstance3D>(side);
            flank.Mesh = hedge;
            flank.MaterialOverride = null;
        }
        foreach (var node in background.GetChildren())
        {
            if (node is not MeshInstance3D part) continue;
            bool interactive = part.IsInGroup("hedge");
            if (!interactive && !part.IsInGroup("distant_hedge")) continue;
            part.Mesh = hedge;
            if (interactive) _plants.Add(new(part, part, false));
        }
    }

    private Plant Register(Node3D root, MeshInstance3D mesh, bool flower, ShaderMaterial material)
    {
        mesh.MaterialOverride = material;
        var plant = new Plant(root, mesh, flower);
        _plants.Add(plant);
        return plant;
    }

    internal void ShareBlooms(Node scenery)
    {
        foreach (MeshInstance3D bloom in scenery.FindChildren("MorningFlower", "MeshInstance3D", true, false))
            bloom.MaterialOverride = _flowers;
    }

    internal void SetLight(float moisture, float fold)
    {
        foreach (var material in _materials) material.SetShaderParameter(Moisture, moisture);
        if (_fold == fold) return;
        _fold = fold;
        _flowers.SetShaderParameter(Fold, fold);
        // Rosette petals pivot at the pollen disc. Don't disturb the parent's contact motion.
        foreach (var (petal, rest, axis) in _petals)
        {
            var hinge = new Basis(axis, fold);
            var pivot = new Vector3(0, 0, rest.Origin.Z);
            petal.Transform = new(hinge * rest.Basis, pivot + hinge * (rest.Origin - pivot));
        }
    }

    internal void BeginGreeting() => _greeting = true;

    internal void StirBush() => Click(_bush.Root.GetInstanceId());

    internal void EndGreeting()
    {
        _greeting = false;
        _bush.Age = 1;
        _bush.Mesh.SetInstanceShaderParameter(Shake, 0f);
    }

    internal void RegisterTargets(WorldPicker picker)
    {
        foreach (var plant in _plants)
            picker.Add(plant.Root, Rules.TargetKind.Decoration, 0.035f);
    }

    internal bool OwnsFlower(ulong id)
    {
        foreach (var plant in _plants)
            if (plant.Flower && plant.Root.GetInstanceId()==id) return true;
        return false;
    }

    internal void Brush(ulong id)
    {
        foreach (var plant in _plants)
            if (plant.Root.GetInstanceId() == id)
                plant.Contact = true;
    }

    internal void Click(ulong id)
    {
        foreach (var plant in _plants)
        {
            if (plant.Root.GetInstanceId() != id)
                continue;

            plant.Nudge(plant.Flower ? 0.49f : 0.18f);
            if (plant.Flower)
            {
                plant.ShakingDew = plant.Root != plant.Mesh;
                _drops.GlobalPosition = plant.ShakingDew
                    ? plant.Root.ToGlobal(Vector3.Up * 0.44f)
                    : plant.Root.GlobalPosition;
                _drops.Restart();
                _sound.PlayAt("dew", _drops.GlobalPosition);
            }
            else
            {
                _sound.PlayAt("rustle", plant.Root.GlobalPosition);
            }
            return;
        }
    }

    public void Touch(Vector3 point, float radius)
    {
        var center = new Vector2(point.X, point.Z);
        _grass.Bend(center, radius, _time);
        foreach (var plant in _plants)
        {
            float reach = radius + (plant.Flower ? 0.21f : 0.72f);
            if (center.DistanceSquaredTo(plant.Center) < reach * reach)
                plant.Contact = true;
        }
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        foreach (var material in _materials)
            material.SetShaderParameter(Seconds, _time);

        if (_greeting)
        {
            // The staged emergence starts below ground. Only the scripted bush should react.
            _bush.Update((float)delta, _sound);
            return;
        }

        for (int i = 0; i < _feet.Count; i++)
        {
            var point = _feet[i].GlobalPosition;
            // Hysteresis separates a planted foot from small idle movements.
            int bit = 1 << i;
            if (point.Y > .14f) _raised |= bit;
            if (point.Y <= .117f && (_raised & bit) != 0)
            {
                _raised &= ~bit;
                if (_travel.Walking) _sound.PlayAt("paw", point);
            }
            if (point.Y <= 0.21f)
                Touch(point, 0.29f);
        }
        if (!_ball.IsHeld && _ball.GlobalPosition.Y <= _ball.Radius + 0.065f)
            Touch(_ball.GlobalPosition, _ball.Radius);
        foreach (var plant in _plants)
            plant.Update((float)delta, _sound);
    }
}
