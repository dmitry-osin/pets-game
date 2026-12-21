using Godot;
using Pets.Rules;

namespace Pets;

public partial class PotGarden : Node
{
    internal event System.Action? Changed;
    private WorldStage _world = null!;
    private CanView Can => _world.Spring.Can;
    private Camera3D Camera => _world.Camera;
    private BasketView Basket => _world.Active.Food!.Basket;
    private SeedChest _chest = null!;
    private readonly PotView[] _views = new PotView[4];
    private Watering _garden = null!;
    private long _gesture;
    private int _contact = -1;
    private int _packet = -1;
    private int _pressedPot = -1, _slot = -1;
    private bool _onChest;
    internal bool Choosing => _chest.Active;
    internal GardenState State => _garden.Capture();
    private bool Here => _world.Travel.Current == Location.Pots && !_world.Travel.AtSpring && !_world.Travel.InTransit;
    internal Target Target => new(TargetKind.Decoration, GetInstanceId());

    internal void Bind(WorldStage world)
    {
        _world = world;
        var scene = GetParent().GetNode<Node3D>("Scenery");
        for (int i=0; i<4; i++) _views[i] = scene.GetNode<PotView>("Pot"+(i+1));
        _chest = scene.GetNode<SeedChest>("Chest");
        _chest.Bind(Camera);
        Restore(GardenState.Initial);
    }

    internal void Restore(GardenState state)
    {
        _garden = new(_world.Stock, Can.Home, state);
        for (int i=0; i<4; i++) Render(i);
    }

    private void Render(int i) => _views[i].Render(_garden[i].State);

    internal void Advance(double seconds)
    {
        for (int i=0;i<4;i++)
            if (_garden[i].Remaining>0) _views[i].Animate(System.Math.Max(0,_garden[i].Remaining-seconds));
        _garden.Advance(seconds);
    }

    public override void _Process(double delta)
    {
        if (!Here) return;
        for (int i=0;i<4;i++)
            _views[i].Highlight(_chest.Selection>=0 ||
                Can.Selected && _garden[i].State.Kind != null && _garden[i].Remaining==0);
    }

    private float Height => GetViewport().GetVisibleRect().Size.Y;
    private bool ChestAt(Vector2 p) =>
        p.DistanceTo(Camera.UnprojectPosition(_chest.GlobalPosition+Vector3.Up*.63f)) < .082f*Height;

    internal bool Covers(Rect2 button)
    {
        if (!Here) return false;
        var area = button.Grow(Height*.052f);
        foreach (var pot in _views)
        {
            var low = Camera.UnprojectPosition(pot.GlobalPosition + Vector3.Up*.91f);
            var high = Camera.UnprojectPosition(pot.GlobalPosition + Vector3.Up*2.35f);
            if (area.Intersects(new Rect2(high,low-high).Grow(Height*.022f))) return true;
        }
        return area.HasPoint(Camera.UnprojectPosition(_chest.GlobalPosition+Vector3.Up*.63f));
    }

    private int PotAt(Vector2 p)
    {
        for (int i=0;i<4;i++)
        {
            var pos = _views[i].GlobalPosition;
            var center = Camera.UnprojectPosition(pos+Vector3.Up*.86f);
            var extent = Camera.UnprojectPosition(pos+Vector3.Up*.86f+Camera.GlobalBasis.X*.97f);
            var top = Camera.UnprojectPosition(pos+Vector3.Up*(_garden[i].State.Kind == null ? 1.21f : 2.63f));
            if (Mathf.Abs(p.X-center.X)<center.DistanceTo(extent) && p.Y>=top.Y-.02f*Height && p.Y<center.Y+.065f*Height) return i;
        }
        return -1;
    }

    internal bool Hit(Vector2 p) => Here && (_chest.Active || ChestAt(p) || PotAt(p)>=0);

    internal void Begin(Vector2 p)
    {
        _packet = _chest.Opened ? _chest.PacketAt(p) : -1;
        _onChest = !_chest.Active && ChestAt(p);
        _pressedPot = _chest.Opened ? -1 : PotAt(p);
        _slot = _pressedPot>=0 && !_chest.Active && !Can.Selected ? _views[_pressedPot].FruitAt(Camera,p) : -1;
    }

    internal void Hover(Vector2 p)
    {
        if (_chest.Selection>=0) _chest.Select(_chest.Selection,p);
    }

    internal void Cancel()
    {
        _contact = -1;
        _chest.Close();
    }

    internal bool HoldingPot => _pressedPot>=0 && Can.Selected;

    // Return a newly picked fruit to the ordinary feeding/drag gesture.
    internal bool Handle(Vector2 p, bool moved, bool released)
    {
        if (_packet>=0)
        {
            if (moved || released) _chest.Select(_packet,p);
            if (released && moved) Plant(PotAt(p));
            return false;
        }
        if (_slot>=0 && (moved || released))
        {
            int slot = _slot;
            _slot = -1;
            return Pick(_pressedPot,slot);
        }
        if (!released) return false;
        int target = PotAt(p);
        if (_chest.Active)
        {
            if (_chest.Selection>=0 && target==_pressedPot) Plant(target);
            else Cancel();
        }
        else if (_onChest && ChestAt(p))
        {
            _chest.Open();
            _world.Audio.PlayAt("land",_chest.GlobalPosition);
        }
        else if (target>=0 && target==_pressedPot && Can.Selected) Water(target);
        return false;
    }

    private void Plant(int i)
    {
        int kind = _chest.Selection;
        Cancel();
        if (i<0 || kind<0) return;
        var harvest = _garden[i].Plant((FruitKind)kind);
        if (harvest.Count>0)
        {
            _views[i].SendHarvest(Basket);
            _world.SyncBaskets();
        }
        Render(i);
        _world.Audio.PlayAt("spark",_views[i].GlobalPosition);
        Changed?.Invoke();
    }

    private bool Pick(int i,int slot)
    {
        var id = _garden[i].Pick(slot);
        Render(i);
        Basket.Reconcile();
        _world.SyncBaskets();
        bool picked = id != System.Guid.Empty;
        if (picked)
            foreach (var loose in _world.Stock.Outside)
                if (loose.Id==id)
                {
                    Basket.Receive(loose,_views[i].GlobalPosition+Vector3.Back*2.7f);
                    break;
                }
        _world.Audio.PlayAt("land",_views[i].GlobalPosition);
        Changed?.Invoke();
        return picked;
    }

    internal bool DragCan(Vector2 point, bool released)
    {
        int i = Here ? PotAt(point) : -1;
        if (i>=0 && i!=_contact) Water(i);
        _contact = released || Can.Portions==0 ? -1 : i;
        if (i<0) return false;
        if (released && Can.Portions>0) Can.Select(true);
        return true;
    }

    private void Water(int i)
    {
        if (_garden.Apply(i,++_gesture)==WaterResult.None) return;
        Render(i);
        Can.Pour(_views[i].GlobalPosition+Vector3.Up*1.52f);
        _world.Audio.PlayAt("slosh",_views[i].GlobalPosition);
        Changed?.Invoke();
    }
}
