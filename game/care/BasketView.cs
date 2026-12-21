using Godot;
using Pets.Rules;
using System.Collections.Generic;

namespace Pets;

public partial class BasketView : Node3D
{
    // A fourth apple can be previewed while three apples, the ball and cup are outside.
    private const int LooseProps = 5;
    private const float RefillSeconds = 3;
    private const float RestHeight = 0.19f;
    private Basket _basket = new();
    private readonly Dictionary<int, Node3D> _fruit = [];
    private readonly Vector3[] _seats = new Vector3[3];
    private readonly double[] _delay = new double[3];
    private readonly int[] _ticket = new int[3];
    private readonly FruitGlow _glow = new();
    private readonly Node3D[] _body = new Node3D[6];
    private PlayArea.Obstacle[] _avoid = [];
    private PlayArea _area = null!;
    private MeadowCamera _camera = null!;
    private CupView _cup = null!;
    private Node3D? _ball;
    private Vector3 _home, _drop;
    private int _chosen;
    private bool _dragging;
    private bool _preview;

    [Export] public PackedScene AppleScene { get; set; } = null!;
    internal event System.Action? StockChanged;
    internal bool Serving { get; private set; }
    internal Node3D Chosen => _fruit[_chosen];
    internal bool Exists(int id) => _fruit.ContainsKey(id);
    internal Vector3? ApplePosition
    {
        get
        {
            foreach (var apple in _fruit.Values)
                return apple.GlobalPosition;
            return null;
        }
    }

    internal bool Choosing => _chosen != 0;
    internal Target Selected => Choosing ? TargetFor(_fruit[_chosen]) : default;
    internal bool Dragging => _dragging;
    private readonly List<MeshInstance3D>[] _contents = [[], [], []];
    private float _fade;

    internal IEnumerable<Node3D> Outside
    {
        get
        {
            foreach (var apple in _basket.Outside)
                yield return _fruit[apple.Id];
        }
    }

    internal void FadeContents(float fade)
    {
        _fade = fade;
        foreach (var parts in _contents)
            foreach (var part in parts)
                part.Transparency = fade;
    }

    public override void _Ready()
    {
        var meadow = GetParent<LocationView>();
        _camera = meadow.Stage.Camera;
        _cup = meadow.GetNode<CupView>("Cup");
        _ball = meadow.Ball;
        _area = meadow.GetNode<PlayArea>("PlayArea");
        var prop = _area.GetNode<CollisionShape3D>("Obstacles/Basket");
        GlobalPosition = prop.GlobalPosition - Vector3.Up * (((CylinderShape3D)prop.Shape).Height / 2);
        var pet = meadow.Stage.Pet;
        for (int i = 0; i < _body.Length; i++)
            _body[i] = (Node3D)pet.FindChild(i == 0 ? "Head" : $"Body{i:00}", true, false);
        _avoid = _area.PlacementBuffer(_body.Length + LooseProps);
        GetNode<MeshInstance3D>("Glow").Mesh = _glow.Mesh;
        for (int i = 0; i < _seats.Length; i++)
        {
            _seats[i] = GetNode<Node3D>($"Willow/Seat{i}").GlobalPosition;
            Fill(i, false);
        }
    }

    internal BasketSnapshot Capture()
    {
        AppleSeat Seat(int slot) => _basket.At(slot) is Apple fruit
            ? new(fruit.Remaining, 0) : new(0, _delay[slot]);

        GrassApple? Loose(int index)
        {
            if (index >= _basket.Outside.Count) return null;
            var fruit = _basket.Outside[index];
            var position = _fruit[fruit.Id].GlobalPosition;
            if (fruit.Id == _chosen)
            {
                if (Serving) position = Landing(position + Vector3.Back * 0.67f);
                else position = Dragging ? _drop : _home;
            }
            return new(fruit.Remaining, new(position.X, position.Z));
        }

        return new(Seat(0), Seat(1), Seat(2), Loose(0), Loose(1), Loose(2));
    }

    internal MeadowChoice Choice
    {
        get
        {
            if (!Choosing || Dragging || Serving) return MeadowChoice.None;
            if (_basket.Selected is int slot) return MeadowChoice.Seat1 + slot;
            for (int i = 0; i < _basket.Outside.Count; i++)
                if (_basket.Outside[i].Id == _chosen) return MeadowChoice.Loose1 + i;
            return MeadowChoice.None;
        }
    }

    // Called on a newly mounted meadow. Reuse its three initial apple models.
    internal void Restore(BasketSnapshot state, MeadowChoice choice)
    {
        _basket = Basket.Restore(state);
        AppleSeat[] seats = [state.First, state.Second, state.Third];
        for (int slot = 0; slot < seats.Length; slot++)
        {
            _contents[slot].Clear();
            if (_basket.At(slot) != null)
            {
                Fill(slot, false);
                continue;
            }
            int id = slot + 1;
            var model = _fruit[id];
            _fruit.Remove(id);
            RemoveChild(model);
            model.QueueFree();
            _ticket[slot] = _basket.Generation(slot);
            _delay[slot] = seats[slot].RefillSeconds;
        }

        GrassApple?[] loose = [state.Oldest, state.Next, state.Last];
        for (int i = 0; i < _basket.Outside.Count; i++)
        {
            var position = loose[i]!.Value.Position;
            GetModel(_basket.Outside[i]).GlobalPosition = new(position.X, RestHeight, position.Z);
        }
        if (choice is >= MeadowChoice.Seat1 and <= MeadowChoice.Seat3)
            Choose(_basket.At(choice - MeadowChoice.Seat1)!.Id);
        if (choice is >= MeadowChoice.Loose1 and <= MeadowChoice.Loose3)
            Choose(_basket.Outside[choice - MeadowChoice.Loose1].Id);
    }

    private Node3D GetModel(Apple apple)
    {
        if (!_fruit.TryGetValue(apple.Id, out var model))
        {
            model = AppleScene.Instantiate<Node3D>();
            model.Name = $"Apple{apple.Id}";
            _fruit.Add(apple.Id, model);
            AddChild(model);
        }
        SetPortions(model, apple.Remaining);
        return model;
    }

    private void Fill(int slot, bool burst)
    {
        var model = GetModel(_basket.At(slot)!);
        model.GlobalPosition = _seats[slot];
        foreach (MeshInstance3D part in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            _contents[slot].Add(part);
            part.Transparency = _fade;
        }
        if (burst)
        {
            _glow.Burst(slot, model.Position);
            GetParent<LocationView>().Stage.Audio.PlayAt("refill", model.GlobalPosition);
        }
    }

    private static void SetPortions(Node3D model, int remaining)
    {
        int bites = Basket.Portions - remaining;
        model.GetNode<Node3D>("Whole").Visible = bites == 0;
        for (int i = 1; i < Basket.Portions; i++)
            model.GetNode<Node3D>($"Bite{i}").Visible = bites == i;
    }

    internal void Serve()
    {
        bool extracted = Extract();
        _basket.ProtectedId = _chosen;
        Serving = true;
        _preview = false;
        if (extracted) StockChanged?.Invoke();
    }

    internal void StopServing(Vector3 beside)
    {
        Serving = false;
        _basket.ProtectedId = null;
        _drop = Landing(beside);
        _home = _drop + Vector3.Up * RestHeight;
    }

    internal int Bite(Target item)
    {
        if (!Serving || item != Selected)
            throw new System.InvalidOperationException("The offered apple changed before contact.");

        int remaining = _basket.Bite(_chosen);
        if (remaining > 0)
            SetPortions(Chosen, remaining);
        else
        {
            Chosen.QueueFree();
            _fruit.Remove(_chosen);
            _chosen = 0;
            Serving = _dragging = _preview = false;
        }
        return remaining;
    }

    private static Target TargetFor(Node3D apple) => new(TargetKind.Object, apple.GetInstanceId());

    // A stable picking radius also covers missing bites. Pick the nearest centre
    // on screen when the margins of two neighbouring apples overlap.
    internal Target Pick(Vector2 point)
    {
        float nearest = 0.26f;
        Target result = default;
        foreach (var (id, model) in _fruit)
        {
            float depth = -_camera.ToLocal(model.GlobalPosition).Z;
            float offset = _camera.ProjectPosition(point, depth).DistanceTo(model.GlobalPosition);
            if (id == _chosen && offset <= 0.26f)
                return Selected;
            if (offset > nearest)
                continue;
            nearest = offset;
            result = TargetFor(model);
        }
        return result;
    }

    internal int Identify(Target target)
    {
        if (target.Kind == TargetKind.Object)
            foreach (var (id, model) in _fruit)
                if (model.GetInstanceId() == target.Id)
                    return id;
        return 0;
    }

    internal void Click(int id)
    {
        if (id == _chosen)
            Cancel();
        else
            Choose(id);
    }

    private void Choose(int id)
    {
        Cancel();
        _chosen = id;
        _home = _fruit[id].GlobalPosition;
        for (int i = 0; i < _seats.Length; i++)
            if (_basket.At(i)?.Id == id)
                _basket.Select(i);
        _fruit[id].GlobalPosition = _home + Vector3.Up * 0.10f;
    }

    private bool Extract()
    {
        if (_basket.Selected is not int slot)
            return false;
        _basket.Take();
        _contents[slot].Clear();
        if (_basket.At(slot) != null)
            Fill(slot, true);
        else
        {
            _ticket[slot] = _basket.Generation(slot);
            _delay[slot] = RefillSeconds;
        }
        return true;
    }

    internal void Drag(int id, Vector2 point)
    {
        bool extracted = false;
        if (!_dragging)
        {
            if (_chosen != id)
                Choose(id);
            extracted = Extract();
            _dragging = true;
        }
        _glow.Pet = null;
        _preview = true;
        Chosen.GlobalPosition = Hand(point, false, out _drop);
        if (extracted) StockChanged?.Invoke();
    }

    internal Vector3 Hand(Vector2 point, bool cup, out Vector3 drop)
    {
        // Carry in front of the scenery. Near the bottom of the viewport
        // shorten the ray so that the fruit never passes through the ground.
        var screen = point.Clamp(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        var ray = _camera.ProjectRayNormal(screen);
        var origin = _camera.ProjectRayOrigin(screen);
        var floor = new Plane(Vector3.Up, _area.GlobalPosition.Y);
        var aim = floor.IntersectsRay(origin, ray) ?? origin + ray * 30;
        drop = Landing(aim, cup);
        var lift = new Plane(Vector3.Up, _area.GlobalPosition.Y + 0.52f);
        var hand = lift.IntersectsRay(origin, ray);
        float depth = hand.HasValue ? Mathf.Min(9.4f, -_camera.ToLocal(hand.Value).Z) : 9.4f;
        return _camera.ProjectPosition(screen, depth);
    }

    internal void Preview(Vector3? floor, Vector3? pet)
    {
        if (Serving)
            return;
        _glow.Pet = pet;
        _preview = floor.HasValue || pet != null;
        if (floor.HasValue)
            _drop = Landing(floor.Value);
    }

    internal Vector3 Landing(Vector3 point, bool cup = false)
    {
        int n = 0;
        void Exclude(Vector3 world, float radius)
        {
            var p = _area.ToLocal(world);
            _avoid[n++] = new(new(p.X, p.Z), radius);
        }
        if (_ball != null) Exclude(_ball.GlobalPosition, 0.43f);
        for (int i = 0; i < _body.Length; i++)
            Exclude(_body[i].GlobalPosition, i == 0 ? 0.53f : 0.36f);
        for (int i = 0; i < _basket.Outside.Count; i++)
        {
            int id = _basket.Outside[i].Id;
            if (cup || id != _chosen)
                Exclude(_fruit[id].GlobalPosition, 0.25f);
        }
        if (cup)
            Exclude(_body[1].GlobalPosition, 0.70f);
        else
            Exclude(_cup.Rest, CupView.Radius);
        while (n < _body.Length + LooseProps)
            _avoid[n++] = _avoid[0];
        return _area.NearestFree(point, cup ? CupView.Radius : 0.24f, _avoid);
    }

    internal void Place(Vector3 point)
    {
        bool extracted = Extract();
        _home = Landing(point) + Vector3.Up * RestHeight;
        Cancel();
        if (extracted) StockChanged?.Invoke();
    }

    internal void Release() => Cancel();

    internal void Cancel(bool retain = false)
    {
        if (!Choosing)
            return;
        if (_dragging)
            _home = _drop + Vector3.Up * RestHeight;
        _dragging = _preview = false;
        _fruit[_chosen].GlobalPosition = _home + Vector3.Up * (retain ? 0.10f : 0);
        if (retain)
            return;
        _basket.Cancel();
        _chosen = 0;
    }

    internal bool Advance(double seconds)
    {
        bool refilled = false;
        for (int i = 0; i < _seats.Length; i++)
        {
            if (_delay[i] <= 0)
                continue;
            _delay[i] -= seconds;
            if (_delay[i] <= 0 && _basket.Refill(i, _ticket[i]))
            {
                Fill(i, true);
                refilled = true;
            }
        }
        return refilled;
    }

    public override void _Process(double delta)
    {
        _glow.Draw((float)delta, Choosing && !Serving ? _fruit[_chosen].Position : null, _glow.Goal(this, _preview, _drop),
            _camera.GlobalBasis, _camera.View.Close || _camera.Transitioning);
    }
}
