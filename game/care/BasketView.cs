using Godot;
using Pets.Rules;
using System.Collections.Generic;
using System.Linq;

namespace Pets;

public partial class BasketView : Node3D
{
    private const int LooseProps = 16;
    private readonly Dictionary<int, FruitView> _fruit = [];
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

    internal event System.Action? StockChanged;
    internal bool Serving { get; private set; }
    public FruitView Chosen => _fruit[_chosen];
    internal bool Exists(int id) => _fruit.ContainsKey(id);
    internal FruitView? Treat
    {
        get
        {
            foreach (var fruit in _fruit.Values)
                if (fruit.Flight == null) return fruit;
            return null;
        }
    }
    internal Vector3? Locate(HelpStep step)
    {
        if (step.Action==FoodAction.Loose)
        {
            foreach (var (key,id) in _loose)
                if (id==step.Id && _fruit.TryGetValue(key,out var item) && item.Flight==null) return item.GlobalPosition;
        }
        else
            foreach (int seat in _seats)
                if (_fruit.TryGetValue(seat,out var item) && item.Kind==step.Kind) return item.GlobalPosition;
        return null;
    }
    internal Vector3? ApplePosition => Treat?.GlobalPosition;

    internal bool Choosing => _chosen != 0;
    internal bool IsBowl(Target hit) => _willow.Visible && hit.Id == _willow.GetInstanceId();
    internal bool HasLooseSelection => _loose.ContainsKey(_chosen);
    internal void SelectFromPile(FruitKind kind)
    {
        if (!_willow.Visible || Stock.Count(kind).IsZero) return;
        foreach (int seat in _seats)
            if (seat != 0 && _fruit[seat].Kind == kind) { Choose(seat); return; }
        // A pile from the expanded view temporarily occupies the front seat.
        ClearSeat(0);
        Fill(0, kind);
        Choose(_seats[0]);
    }

    internal bool ReturnSelection()
    {
        if (!_willow.Visible || !HasLooseSelection || Serving) return false;
        if (!Stock.Return(_loose[_chosen])) return false;
        RemoveFruit(_chosen);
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
        SetPhysicsProcess(false);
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
            if (!Choosing || Serving || _chosen == _sample) return MeadowChoice.None;
            int seat = System.Array.IndexOf(_seats, _chosen);
            if (seat >= 0)
            {
                if (Chosen.Kind != FruitKind.Apple) return FruitSelection.For(Chosen.Kind);
                int occupied = 0;
                for (int i = 0; i < seat; i++) if (_seats[i] != 0 && _fruit[_seats[i]].Kind == FruitKind.Apple) occupied++;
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
        var world = GetParent<LocationView>().Stage;
        bool show = _tray?.Tray.IsOpen == true || PileView.AvailableAt(_place, home) &&
            !(world.Travel.State.Target.Spring && world.Travel.Target == _place);
        _willow.Visible = show;
        var seats = show ? FruitLibrary.Seats(Stock) : new FruitKind?[3];
        // An expanded-pile selection can occupy a seat outside the normal top three.
        int held = Choosing ? System.Array.IndexOf(_seats,_chosen) : -1;
        if (show && held>=0 && seats[held]!=Chosen.Kind)
        {
            int match = System.Array.IndexOf(seats,(FruitKind?)Chosen.Kind);
            if (match>=0) seats[match] = seats[held];
            seats[held] = Chosen.Kind;
        }
        for (int i = 0; i < 3; i++)
        {
            if (_seats[i] != 0 && _fruit[_seats[i]].Kind != seats[i]) ClearSeat(i);
            if (_seats[i] == 0 && seats[i] is { } kind) Fill(i, kind);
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
            int id = Create(apple.Kind, apple.Remaining, apple.Peeled, new Vector3(p.X, 0, p.Z) - Position);
            _fruit[id].Position += Vector3.Up * _fruit[id].RestHeight;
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
            if (!local) RemoveFruit(id);
        }
    }

    internal FruitView Drop(System.Guid guid, Vector3 start, float size, int index)
    {
        var item = Stock.Outside.First(f=>f.Id==guid);
        _nextId = System.Math.Max(_nextId,3);
        int id = Create(item.Kind,item.Remaining,item.Peeled,ToLocal(start));
        _loose.Add(id,guid);
        _fruit[id].Scale = Vector3.One*size;
        bool pear = item.Kind==FruitKind.Pear;
        // Let pears roll to either side of the picnic basket. Apples fan out
        // farther down the grass, leaving space around the watering can.
        var aim = pear
            ? new Vector3(start.X<3.4f ? 1.24f+.33f*(index%2) : 3.94f,0,-.22f+.46f*(index%3))
            : new Vector3(start.X*.74f+.54f,0,1.8f+.17f*(index%3));
        Launch(id,aim,false);
        return _fruit[id];
    }

    internal void HoldFlight(int id, bool held)
    {
        if (_fruit.TryGetValue(id,out var fruit) && fruit.Flight is { } flight) flight.Held = held;
    }

    internal void Nudge(FruitView fruit, Vector3 direction)
    {
        foreach (var (id,guid) in _loose)
        {
            if (_fruit[id]!=fruit || id==_chosen || fruit.Flight!=null) continue;
            if (!Stock.Outside.Any(f=>f.Id==guid && f.Use==FruitUse.Free)) return;
            var aim = fruit.GlobalPosition + direction*(fruit.Kind==FruitKind.Pear ? .55f : .94f);
            Launch(id,aim,true);
            StockChanged?.Invoke();
            return;
        }
    }

    private void Launch(int id, Vector3 aim, bool nudge)
    {
        var fruit = _fruit[id];
        var end = Landing(aim,exclude:id)+Vector3.Up*fruit.RestHeight;
        Stock.Settle(_loose[id],_place,new(end.X,end.Z));
        Stock.Protect(_loose[id],FruitUse.InAction);
        fruit.Flight = new(fruit.GlobalPosition,end,nudge,fruit.Scale.X);
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        var stage = GetParent<LocationView>().Stage;
        if (stage.Map.Opened || stage.House.Opened || stage.PantryPanel.Visible) return;
        bool moving = false;
        foreach (var id in _loose.Keys)
        {
            var fruit = _fruit[id];
            if (fruit.Flight is not { } flight) continue;
            if (flight.Step(fruit,(float)delta,stage.Audio)) SettleFlight(id);
            else moving = true;
        }
        if (!moving) SetPhysicsProcess(false);
    }

    internal void SettleFlights()
    {
        foreach (int id in _loose.Keys) SettleFlight(id);
        SetPhysicsProcess(false);
    }

    private void SettleFlight(int id)
    {
        var fruit = _fruit[id];
        if (fruit.Flight is not { } flight) return;
        fruit.Flight = null;
        fruit.GlobalBasis = Basis.Identity;
        fruit.GlobalPosition = flight.End;
        Stock.Settle(_loose[id],_place);
    }

    internal void Receive(LooseFruit fruit, Vector3 beside)
    {
        var rest = Landing(beside);
        foreach (var (existing, guid) in _loose)
        {
            if (guid != fruit.Id) continue;
            _fruit[existing].GlobalPosition = rest + Vector3.Up * _fruit[existing].RestHeight;
            Choose(existing);
            return;
        }
        _nextId = System.Math.Max(_nextId, 3);
        int id = Create(fruit.Kind, fruit.Remaining, fruit.Peeled, ToLocal(rest));
        _fruit[id].Position += Vector3.Up * _fruit[id].RestHeight;
        _loose.Add(id, fruit.Id);
        Choose(id);
    }

    internal void RestoreChoice(MeadowChoice choice)
    {
        if (FruitSelection.Loose(choice))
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
        {
            int index = choice - MeadowChoice.Seat1;
            foreach (int id in _seats)
                if (id != 0 && _fruit[id].Kind == FruitKind.Apple && index-- == 0) { Choose(id); return; }
            SelectFromPile(FruitKind.Apple);
        }
        else if (choice >= MeadowChoice.Strawberry) SelectFromPile(FruitSelection.Kind(choice));
    }

    private int Create(FruitKind kind, int remaining, bool peeled, Vector3 position)
    {
        var model = FruitLibrary.Create(kind, remaining, peeled);
        int id = ++_nextId;
        model.Name = $"{kind}{id}";
        _fruit.Add(id, model);
        AddChild(model);
        model.Position = position;
        return id;
    }

    private void RemoveFruit(int id)
    {
        var model = _fruit[id];
        _fruit.Remove(id);
        _loose.Remove(id);
        RemoveChild(model);
        model.QueueFree();
    }

    private void ClearSeat(int slot)
    {
        if (_seats[slot] != 0) RemoveFruit(_seats[slot]);
        _seats[slot] = 0;
        _contents[slot].Clear();
    }

    private void Fill(int slot, FruitKind kind)
    {
        int id = _seats[slot] = Create(kind, FruitCatalog.Get(kind).Bites, false, _anchors[slot]);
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

    internal void Peel()
    {
        if (Chosen.Peeled || !FruitCatalog.Get(Chosen.Kind).NeedsPeeling) return;
        Stock.Peel(_loose[_chosen]);
        Chosen.OpenRind();
        _glow.Burst(0, Chosen.Position);
        StockChanged?.Invoke();
    }

    internal void Serve()
    {
        bool extracted = Extract();
        if (!Magic) Stock.Protect(_loose[_chosen], FruitUse.AtMouth);
        Serving = true;
        _preview = false;
        if (extracted) StockChanged?.Invoke();
    }

    internal void StopServing(Vector3 beside)
    {
        Serving = false;
        if (Magic) return;
        Stock.Protect(_loose[_chosen], FruitUse.Selected);
        _drop = Landing(beside);
        _home = _drop + Vector3.Up * Chosen.RestHeight;
    }

    internal int Bite(Target item)
    {
        if (!Serving || item != Selected)
            throw new System.InvalidOperationException("The offered fruit changed before contact.");

        bool magic = Magic;
        int remaining = magic ? _tray!.Tray.BiteApple() : Stock.Bite(_loose[_chosen]);
        if (magic) _offer = _offer with { Remaining = remaining };
        if (remaining > 0)
            Chosen.Show(Chosen.Kind, remaining, Chosen.Peeled);
        else
        {
            if (magic) _sample = 0;
            RefreshTray = _tray != null;
            RemoveFruit(_chosen);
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
            if (id == _hidden) continue;
            // Keep the handle clear during the bounce after a harvest. A direct click
            // on a seated fruit still switches the selection, including during feeding.
            int seat = HasLooseSelection ? System.Array.IndexOf(_seats, id) : -1;
            var center = seat >= 0 ? ToGlobal(_anchors[seat]) : model.GlobalPosition;
            float depth = -_camera.ToLocal(center).Z;
            float offset = _camera.ProjectPosition(point, depth).DistanceTo(center);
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
        // A restored selection owns the real fruit, including its saved position.
        if (id == _hidden) ClearSample();
        SettleFlight(id);
        _chosen = id;
        int slot = System.Array.IndexOf(_seats, id);
        if (slot >= 0) _roll[slot]?.Kill();
        _home = slot < 0 ? _fruit[id].GlobalPosition : ToGlobal(_anchors[slot]);
        if (_loose.TryGetValue(id, out var guid)) Stock.Protect(guid, FruitUse.Selected);
        else if (id != _sample) Stock.Reserve(Chosen.Kind);
        _fruit[id].GlobalPosition = _home + Vector3.Up * 0.10f;
    }

    private bool Extract()
    {
        if (_chosen == _sample) return ExtractSample();
        int slot = System.Array.IndexOf(_seats, _chosen);
        if (slot < 0) return false;
        // With every slot in flight there is no free overflow candidate. Complete
        // the oldest landing before extracting a protected fruit from a seat.
        if (_loose.Count==Pantry.Limit(_place) && _loose.Keys.All(key=>_fruit[key].Flight!=null))
        {
            var oldest = Stock.Outside.First(f=>f.Place==_place);
            SettleFlight(_loose.First(entry=>entry.Value==oldest.Id).Key);
        }
        var id = Stock.Take(Chosen.Kind, _place);
        if (_tray != null) RefreshTray = true;
        _loose.Add(_chosen, id);
        _seats[slot] = 0;
        _contents[slot].Clear();
        var candidates = FruitLibrary.Seats(Stock);
        foreach (int seat in _seats)
        {
            if (seat == 0) continue;
            int match = System.Array.IndexOf(candidates, _fruit[seat].Kind);
            if (match >= 0) candidates[match] = null;
        }
        foreach (var next in candidates)
            if (next.HasValue) { Fill(slot, next.Value); break; }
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

    internal Vector3 Landing(Vector3 point, bool cup = false, int exclude = 0)
    {
        int n = 0;
        void Exclude(Vector3 world, float radius)
        {
            var p = _area.ToLocal(world);
            _avoid[n++] = new(new(p.X, p.Z), radius);
        }
        if (_ball != null) Exclude(_ball.GlobalPosition, 0.43f);
        if (exclude!=0 && GetParent<LocationView>().Stage.Spring.Can is { Visible:true } can)
            Exclude(can.GlobalPosition,.84f);
        for (int i = 0; i < _body.Length; i++)
            Exclude(_body[i].GlobalPosition, i == 0 ? 0.53f : 0.36f);
        foreach (int id in _loose.Keys)
        {
            if (id != exclude && (cup || exclude!=0 || id != _chosen))
                Exclude(_fruit[id].Flight?.End ?? _fruit[id].GlobalPosition, 0.25f);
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
        if (Magic) { Cancel(); return; }
        bool extracted = Extract();
        _home = ReachableDrop(Landing(point),Chosen.RestHeight,false) + Vector3.Up * Chosen.RestHeight;
        Cancel();
        if (extracted) StockChanged?.Invoke();
    }

    // A projected landing behind the face is unreachable because the pet wins hit testing.
    internal Vector3 ReachableDrop(Vector3 floor,float height,bool cup)
    {
        var pointer = GetParent<LocationView>().Stage.Pointer;
        bool Covered(Vector3 spot) => pointer.LeafCovers(spot + Vector3.Up*height);
        if (!Covered(floor)) return floor;
        for (int ring=1;ring<=4;ring++)
        {
            for (int i=0;i<8;i++)
            {
                var offset = Vector3.Back.Rotated(Vector3.Up,i*Mathf.Tau/8);
                var candidate = Landing(floor+offset*(ring*.5f),cup);
                if (!Covered(candidate)) return candidate;
            }
        }
        return floor;
    }

    internal void Release(bool gently = false)
    {
        if (!gently && Dragging && !Magic) _drop = ReachableDrop(_drop,Chosen.RestHeight,false);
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
        if (_chosen == _sample)
        {
            _home = ToGlobal(_plate);
            retain = false;
        }
        else if (_dragging)
            _home = _drop + Vector3.Up * Chosen.RestHeight;
        _dragging = _preview = false;
        _glow.Mesh.ClearSurfaces();
        _fruit[_chosen].GlobalPosition = _home + Vector3.Up * (retain ? 0.10f : 0);
        if (retain)
            return;
        if (_loose.TryGetValue(_chosen, out var id))
            Stock.Settle(id, _place, new(_home.X, _home.Z));
        else Stock.CancelReservation();
        _chosen = 0;
        if (_tray != null) RefreshTray = true;
    }

    internal PantrySnapshot Capture()
    {
        var state = Stock.CaptureAtRest() with { Reserved = null };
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
