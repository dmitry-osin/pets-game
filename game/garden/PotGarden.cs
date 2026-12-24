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
    private LeafGaze _gaze = null!;
    private int _watched = -1;
    private long _gesture;
    private int _contact = -1;
    private int _packet = -1;
    private int _pressedPot = -1, _slot = -1;
    private bool _onChest;
    internal Vector3 ChestPoint => _chest.GlobalPosition+Vector3.Up*.63f;
    internal Vector3 Soil(int pot) => _views[pot].GlobalPosition+Vector3.Up*.91f;
    internal Vector3? RipePoint(int pot,int slot) => _views[pot].RipePoint(slot);
    internal bool Choosing => _chest.Active;
    internal GardenState State => _garden.Capture();
    private bool Here => _world.Travel.Current == Location.Pots && !_world.Travel.AtSpring && !_world.Travel.InTransit;
    internal Target Target => new(TargetKind.Decoration, GetInstanceId());

    internal void Bind(WorldStage world)
    {
        _world = world;
        _gaze = world.Pet.GetNode<LeafGaze>("Gaze");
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

    private void Render(int i, WaterResult result = WaterResult.None, int pickedSlot = -1) =>
        _views[i].Render(_garden[i].State, result, _garden[i].Remaining, pickedSlot);

    internal System.Guid PickForTray(int pot, int slot)
    {
        var id = _garden[pot].Pick(slot);
        Render(pot);
        return id;
    }

    internal void Advance(double seconds)
    {
        for (int i=0;i<4;i++)
        {
            double left = _garden[i].Remaining;
            if (left<=0 && !_views[i].Animating) continue;
            double remaining = System.Math.Max(0,left-seconds);
            _views[i].Animate(remaining,seconds);
            if (Here && left>0 && remaining<=0 && _garden[i].State.Slots.Contains(GrowthStage.Flower))
                _world.Audio.PlayAt("pots/bloom",_views[i].GlobalPosition);
            if (i != _watched) continue;
            if (!Here || remaining<=0)
            {
                StopWatching();
                if (Here) _world.Pet.GetNode<LeafFace>("Face").React("Smile");
                continue;
            }
            _gaze.GardenTarget = _views[i].Watch(1-(float)(remaining/Pot.Duration),_gaze);
        }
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

    private int FruitAt(Vector2 p, out int slot)
    {
        // Outer berries extend past the rim, so compare all four crowns in screen space.
        slot = -1;
        float best = float.MaxValue;
        int pot = -1;
        for (int i=0;i<4;i++)
        {
            int candidate = _views[i].FruitAt(Camera,p,ref best);
            if (candidate<0) continue;
            slot = candidate;
            pot = i;
        }
        return pot;
    }

    private int PotAt(Vector2 p) => PotAt(p,out _);

    private int PotAt(Vector2 p, out int slot)
    {
        int fruit = FruitAt(p,out slot);
        if (fruit>=0) return fruit;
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
        _slot = -1;
        _pressedPot = _chest.Opened ? -1 : PotAt(p,out _slot);
        if (_chest.Active || Can.Selected) _slot = -1;
    }

    internal void Hover(Vector2 p)
    {
        if (_chest.Selection>=0) _chest.Select(_chest.Selection,p);
    }

    internal void Cancel()
    {
        _contact = -1;
        _chest.Close();
        StopWatching();
    }

    private void StopWatching()
    {
        if (_watched>=0) _views[_watched].StopWatching();
        _watched = -1;
        _gaze.GardenTarget = null;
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
        _views[i].Sow();
        Can.BringToPlant();
        _world.Audio.PlayAt("pots/grow",_views[i].GlobalPosition);
        _world.ReportResult?.Invoke(27,kind);
        Changed?.Invoke();
    }

    private bool Pick(int i,int slot)
    {
        var id = _garden[i].Pick(slot);
        Render(i,pickedSlot:slot);
        bool picked = _world.ReceiveHarvest(id,_views[i].GlobalPosition);
        _world.Audio.PlayAt("pots/leaf",_views[i].GlobalPosition);
        _world.ReportResult?.Invoke(29,(int)_garden[i].State.Kind!.Value);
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
        var result = _garden.Apply(i,++_gesture);
        if (result==WaterResult.None) return;
        Render(i,result);
        StopWatching();
        _watched = i;
        var soil = _views[i].GlobalPosition;
        Can.Pour(soil,soil+Vector3.Up*1.52f,(int)_garden[i].State.Kind!.Value);
        if (result==WaterResult.Growth) _world.Audio.PlayAt("pots/grow",_views[i].GlobalPosition);
        Changed?.Invoke();
    }
}
