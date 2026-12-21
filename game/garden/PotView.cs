using Godot;
using Pets.Rules;

namespace Pets;

// The map and the garden share this small, read-only rendering of one pot.
public partial class PotView : Node3D
{
    private Node3D _leaves = null!, _flower = null!, _soil = null!;
    private MeshInstance3D _halo = null!;
    private readonly Node3D?[] _slots = new Node3D?[5];
    private PotState _state;
    private static readonly Vector3[] Seats =
    [
        new(-.46f,1.58f,.52f), new(.46f,1.58f,.52f), new(0,2.1f,.42f),
        new(-.62f,2.18f,.18f), new(.62f,2.18f,.18f)
    ];

    public override void _Ready()
    {
        var clay = MapScenery.Model(this,"garden/pots",Vector3.Zero,1);
        _soil = clay.GetNode<Node3D>("Soil");
        _leaves = clay.GetNode<Node3D>("Leaves");
        _flower = clay.GetNode<Node3D>("Flower");
        _flower.Hide();
        _halo = SpringView.Ring(this,.875f,"c0ff64");
        _halo.Position = Vector3.Up*.83f;
        _leaves.Hide();
    }

    internal void Highlight(bool active) => _halo.Visible = active;

    internal void Render(PotState state)
    {
        if (_state == state) return;
        for (int i=0; i<_slots.Length; i++)
        {
            if (_slots[i] is { } old)
            {
                old.Hide();
                old.QueueFree();
                _slots[i] = null;
            }
        }
        _state = state;
        _leaves.Visible = state.Kind.HasValue;
        if (state.Kind is not { } kind) return;
        for (int i=0; i<state.Slots.Length; i++)
        {
            var stage = state.Slots[i];
            if (stage is not (GrowthStage.Ripe or GrowthStage.Flower)) continue;
            Node3D slot = stage == GrowthStage.Ripe ? FruitLibrary.Create(kind) : (Node3D)_flower.Duplicate();
            slot.Name = "Slot" + i;
            AddChild(slot);
            slot.Position = Seat(i);
            slot.Show();
            if (slot is FruitView fruit)
                slot.Scale = Vector3.One * Mathf.Clamp(.245f / fruit.RestHeight,.52f,1.25f);
            _slots[i] = slot;
        }
        Animate(0);
    }

    private Vector3 Seat(int i) => _state.Slots.Length switch
    {
        1 => new(0,1.86f,.56f),
        4 when i>=2 => new(i==2 ? -.38f : .38f,2.14f,.38f),
        _ => Seats[i]
    };

    internal void Animate(double remaining)
    {
        if (!_leaves.Visible) return;
        float t = 1 - (float)(remaining / Pot.Duration);
        float size = _state.Slots[0] switch { GrowthStage.Sprout => .29f, GrowthStage.Young => .59f, _ => 1 };
        float pulse = Mathf.Sin(t*Mathf.Pi);
        _soil.Scale = new(1,1+.12f*pulse,1);
        _leaves.Scale = Vector3.One * size * (1 + .07f*pulse);
        _leaves.Rotation = new(0,0,.06f*pulse*Mathf.Sin(10*t));
    }

    internal int FruitAt(Camera3D camera, Vector2 at)
    {
        float nearest = GetViewport().GetVisibleRect().Size.Y*.036f;
        int found = -1;
        for (int i=0; i<_slots.Length; i++)
        {
            if (_slots[i] is not FruitView fruit) continue;
            float distance = camera.UnprojectPosition(fruit.GlobalPosition).DistanceTo(at);
            if (distance >= nearest) continue;
            found = i;
            nearest = distance;
        }
        return found;
    }

    internal void SendHarvest(Node3D basket)
    {
        foreach (var slot in _slots)
        {
            if (slot is not FruitView fruit) continue;
            var copy = FruitLibrary.Create(fruit.Kind);
            AddChild(copy);
            copy.Transform = fruit.Transform;
            var start = copy.Position;
            var scale = copy.Scale;
            var end = ToLocal(basket.GlobalPosition + Vector3.Up*.65f);
            var fly = copy.CreateTween();
            fly.TweenMethod(Callable.From<float>(t => {
                copy.Position = start.Lerp(end,t) + Vector3.Up*(4*t*(1-t));
                copy.Scale = scale*(1-.82f*t*t);
            }),0f,1f,.73);
            fly.TweenCallback(Callable.From(copy.QueueFree));
        }
    }
}
