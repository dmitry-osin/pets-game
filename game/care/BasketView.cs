using Godot;
using Pets.Rules;
using System.Collections.Generic;

namespace Pets;

public partial class BasketView : Node3D
{
    private const int LooseProps = 16;
    private const float RestHeight = 0.19f;
    private readonly Dictionary<int, Node3D> _fruit = [];
    private readonly Dictionary<int, System.Guid> _loose = [];
    private readonly int[] _seats = new int[3];
    private readonly Tween?[] _roll = new Tween?[3];
    private int _nextId;
    private Location _place;
    private Pantry Stock => GetParent<LocationView>().Stage.Stock;
    private Node3D _willow = null!;
    private readonly Vector3[] _anchors = new Vector3[3];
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
    internal bool IsBowl(Target hit) => _willow.Visible && hit.Id == _willow.GetInstanceId();
    internal bool HasLooseSelection => _loose.ContainsKey(_chosen);
    internal void SelectFromPile(FruitKind kind)
    {
        if (kind != FruitKind.Apple || !_willow.Visible) return;
        foreach (int seat in _seats)
            if (seat != 0) { Choose(seat); return; }
    }

    internal bool ReturnSelection()
    {
        if (!_willow.Visible || !HasLooseSelection || Serving) return false;
        if (!Stock.Return(_loose[_chosen])) return false;
        RemoveApple(_chosen);
        _chosen = 0;
        _preview = _dragging = false;
        _glow.Mesh.ClearSurfaces();
        GetParent<LocationView>().Stage.SyncBaskets(this);
        Refresh(GetParent<LocationView>().Stage.KitchenSeen, sparkle: true);
        StockChanged?.Invoke();
        return true;
    }
    internal Target Selected => Choosing ? TargetFor(_fruit[_chosen]) : default;
    internal bool Dragging => _dragging;
    private readonly List<MeshInstance3D>[] _contents = [[], [], []];
    private float _fade;
    private Tween? _settling;

    internal IEnumerable<Node3D> Outside
    {
        get
        {
            foreach (int id in _loose.Keys) yield return _fruit[id];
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
        _place = System.Enum.Parse<Location>(meadow.Name.ToString());
        _willow = GetNode<Node3D>("Willow");
        if (_place is Location.Meadow or Location.Pots or Location.Orchard)
        {
            var prop = _area.GetNode<CollisionShape3D>("Obstacles/Basket");
            Position = prop.Position with { Y = 0 };
        }
        else if (_place == Location.Kitchen) Position = meadow.ToLocal(meadow.GetNode<Node3D>("Furniture/PantryTable/BasketSeat").GlobalPosition);
        var pet = meadow.Stage.Pet;
        for (int i = 0; i < _body.Length; i++)
            _body[i] = (Node3D)pet.FindChild(i == 0 ? "Head" : $"Body{i:00}", true, false);
        _avoid = _area.PlacementBuffer(_body.Length + LooseProps);
        GetNode<MeshInstance3D>("Glow").Mesh = _glow.Mesh;
        for (int i = 0; i < _seats.Length; i++)
            _anchors[i] = GetNode<Node3D>($"Willow/Seat{i}").Position;
        Refresh(false);
    }

    internal MeadowChoice Choice
    {
        get
        {
            if (!Choosing || Serving) return MeadowChoice.None;
            int seat = System.Array.IndexOf(_seats, _chosen);
            if (seat >= 0)
            {
                int occupied = 0;
                for (int i = 0; i < seat; i++) if (_seats[i] != 0) occupied++;
                return MeadowChoice.Seat1 + occupied;
            }
            int index = 0;
            foreach (var apple in Stock.Outside)
            {
                if (apple.Place != _place) continue;
                if (_loose[_chosen] == apple.Id) return MeadowChoice.Loose1 + index;
                index++;
            }
            return MeadowChoice.None;
        }
    }

    internal void Refresh(bool home, bool sparkle = false)
    {
        bool show = PileView.AvailableAt(_place, home);
        _willow.Visible = show;
        int available = show ? (int)System.Numerics.BigInteger.Min(3, Stock.Count(FruitKind.Apple)) : 0;
        for (int i = 0; i < 3; i++)
        {
            if (i >= available && _seats[i] != 0)
            {
                RemoveApple(_seats[i]);
                _seats[i] = 0;
                _contents[i].Clear();
            }
            if (i < available && _seats[i] == 0) Fill(i);
            if (sparkle && _seats[i] != 0)
            {
                _glow.Burst(i, _anchors[i]);
                SettleInSeat(i, true);
            }
        }
    }

    internal void Restore(bool home)
    {
        Refresh(home);
        foreach (var apple in Stock.Outside)
        {
            if (apple.Place != _place || apple.Position is not { } p) continue;
            _nextId = System.Math.Max(_nextId, 3);
            int id = Create(apple.Remaining, new Vector3(p.X, RestHeight, p.Z) - Position);
            _loose.Add(id, apple.Id);
        }
    }

    internal void Reconcile()
    {
        foreach (var (id, guid) in _loose)
        {
            bool local = false;
            foreach (var fruit in Stock.Outside)
                if (fruit.Id == guid && fruit.Place == _place) { local = true; break; }
            if (!local) RemoveApple(id);
        }
    }

    internal void Receive(LooseFruit fruit, Vector3 beside)
    {
        var rest = Landing(beside) + Vector3.Up * RestHeight;
        foreach (var (existing, guid) in _loose)
        {
            if (guid != fruit.Id) continue;
            _fruit[existing].GlobalPosition = rest;
            Choose(existing);
            return;
        }
        _nextId = System.Math.Max(_nextId, 3);
        int id = Create(fruit.Remaining, ToLocal(rest));
        _loose.Add(id, fruit.Id);
        Choose(id);
    }

    internal void RestoreChoice(MeadowChoice choice)
    {
        if (choice >= MeadowChoice.Loose1)
        {
            int index = 0;
            foreach (var apple in Stock.Outside)
            {
                if (apple.Place != _place || choice != MeadowChoice.Loose1 + index++) continue;
                foreach (var (id, guid) in _loose)
                    if (guid == apple.Id) { Choose(id); return; }
            }
        }
        if (choice is >= MeadowChoice.Seat1 and <= MeadowChoice.Seat3)
            Choose(_seats[choice - MeadowChoice.Seat1]);
    }

    private int Create(int remaining, Vector3 position)
    {
        var model = AppleScene.Instantiate<Node3D>();
        int id = ++_nextId;
        model.Name = $"Apple{id}";
        _fruit.Add(id, model);
        AddChild(model);
        model.Position = position;
        SetPortions(model, remaining);
        return id;
    }

    private void RemoveApple(int id)
    {
        var model = _fruit[id];
        _fruit.Remove(id);
        _loose.Remove(id);
        RemoveChild(model);
        model.QueueFree();
    }

    private void Fill(int slot)
    {
        int id = _seats[slot] = Create(FruitCatalog.Get(FruitKind.Apple).Bites, _anchors[slot]);
        foreach (MeshInstance3D part in _fruit[id].FindChildren("*", "MeshInstance3D", true, false))
        {
            _contents[slot].Add(part);
            part.Transparency = _fade;
        }
    }

    private void SettleInSeat(int slot, bool added)
    {
        var fruit = _fruit[_seats[slot]];
        _roll[slot]?.Kill();
        var tween = _roll[slot] = fruit.CreateTween();
        var rest = _anchors[slot];
        var offset = added ? Vector3.Up * .17f : Vector3.Right * (slot == 0 ? .045f : -.045f);
        tween.TweenProperty(fruit, "position", rest + offset, .11).SetTrans(Tween.TransitionType.Sine);
        tween.TweenProperty(fruit, "position", rest, .25).SetTrans(Tween.TransitionType.Bounce);
    }

    private static void SetPortions(Node3D model, int remaining)
    {
        int bites = FruitCatalog.Get(FruitKind.Apple).Bites - remaining;
        model.GetNode<Node3D>("Whole").Visible = bites == 0;
        for (int i = 1; i < FruitCatalog.Get(FruitKind.Apple).Bites; i++)
            model.GetNode<Node3D>($"Bite{i}").Visible = bites == i;
    }

    internal void Serve()
    {
        bool extracted = Extract();
        Stock.Protect(_loose[_chosen], FruitUse.AtMouth);
        Serving = true;
        _preview = false;
        if (extracted) StockChanged?.Invoke();
    }

    internal void StopServing(Vector3 beside)
    {
        Serving = false;
        Stock.Protect(_loose[_chosen], FruitUse.Selected);
        _drop = Landing(beside);
        _home = _drop + Vector3.Up * RestHeight;
    }

    internal int Bite(Target item)
    {
        if (!Serving || item != Selected)
            throw new System.InvalidOperationException("The offered apple changed before contact.");

        int remaining = Stock.Bite(_loose[_chosen]);
        if (remaining > 0)
            SetPortions(Chosen, remaining);
        else
        {
            RemoveApple(_chosen);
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
        if (_settling?.IsValid() == true)
        {
            _settling.CustomStep(1);
            _settling.Kill();
        }
        Cancel();
        _chosen = id;
        int slot = System.Array.IndexOf(_seats, id);
        if (slot >= 0) _roll[slot]?.Kill();
        _home = slot < 0 ? _fruit[id].GlobalPosition : ToGlobal(_anchors[slot]);
        if (_loose.TryGetValue(id, out var guid)) Stock.Protect(guid, FruitUse.Selected);
        else Stock.Reserve(FruitKind.Apple);
        _fruit[id].GlobalPosition = _home + Vector3.Up * 0.10f;
    }

    private bool Extract()
    {
        int slot = System.Array.IndexOf(_seats, _chosen);
        if (slot < 0) return false;
        var id = Stock.Take(FruitKind.Apple, _place);
        _loose.Add(_chosen, id);
        _seats[slot] = 0;
        _contents[slot].Clear();
        // A full location may have returned another apple during this very withdrawal.
        int seated = 0;
        foreach (int seat in _seats) if (seat != 0) seated++;
        if (Stock.Count(FruitKind.Apple) > seated) Fill(slot);
        for (int i = 0; i < _seats.Length; i++)
            if (_seats[i] != 0) SettleInSeat(i, false);
        Reconcile();
        GetParent<LocationView>().Stage.SyncBaskets(this);
        return true;
    }

    internal void Drag(int id, Vector2 point, bool park = false)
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
        _preview = !park;
        Chosen.GlobalPosition = Hand(point, false, out _drop, park);
        if (extracted) StockChanged?.Invoke();
    }

    internal Vector3 Hand(Vector2 point, bool cup, out Vector3 drop, bool park = false)
    {
        // Carry in front of the scenery. Near the bottom of the viewport
        // shorten the ray so that the fruit never passes through the ground.
        var screen = point.Clamp(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        var ray = _camera.ProjectRayNormal(screen);
        var origin = _camera.ProjectRayOrigin(screen);
        var floor = new Plane(Vector3.Up, _area.GlobalPosition.Y);
        var aim = floor.IntersectsRay(origin, ray) ?? origin + ray * 30;
        // A suspended drag is saved beside the pet. A deliberate drop uses the floor under the cursor.
        drop = Landing(park ? GetParent<LocationView>().Stage.Pet.GlobalPosition + new Vector3(1, 0, .6f) : aim, cup);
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
        foreach (int id in _loose.Keys)
        {
            if (cup || id != _chosen)
                Exclude(_fruit[id].GlobalPosition, 0.25f);
        }
        if (cup)
            Exclude(_body[1].GlobalPosition, 0.70f);
        else if (_cup.Visible)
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

    internal void Release(bool gently = false)
    {
        if (!gently) { Cancel(); return; }
        var model = Chosen;
        var start = model.Position;
        Cancel();
        var end = model.Position;
        model.Position = start;
        _settling = model.CreateTween();
        _settling.TweenProperty(model, "position", end, .24).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    internal void Cancel(bool retain = false)
    {
        if (!Choosing)
            return;
        if (_dragging)
            _home = _drop + Vector3.Up * RestHeight;
        _dragging = _preview = false;
        _glow.Mesh.ClearSurfaces();
        _fruit[_chosen].GlobalPosition = _home + Vector3.Up * (retain ? 0.10f : 0);
        if (retain)
            return;
        if (_loose.TryGetValue(_chosen, out var id))
            Stock.Settle(id, _place, new(_home.X, _home.Z));
        else Stock.CancelReservation();
        _chosen = 0;
    }

    internal PantrySnapshot Capture()
    {
        var state = Stock.Capture() with { Reserved = null };
        if (!_loose.TryGetValue(_chosen, out var selected)) return state;
        var point = Serving ? Landing(Chosen.GlobalPosition + Vector3.Back * 0.67f) : Dragging ? _drop : _home;
        for (int i = 0; i < state.Outside.Length; i++)
        {
            var apple = state.Outside[i];
            if (apple.Id != selected) continue;
            var saved = apple with { Position = new(point.X, point.Z), Use = FruitUse.Free };
            return state with { Outside = state.Outside.SetItem(i, saved) };
        }
        return state;
    }

    public override void _Process(double delta)
    {
        _glow.Draw((float)delta, Choosing && !Serving ? _fruit[_chosen].Position : null, _glow.Goal(this, _preview, _drop),
            _camera.GlobalBasis, _camera.View.Close || _camera.Transitioning);
    }
}
