using Godot;
using Pets.Rules;

namespace Pets;

// The map uses only Render. Only the playable orchard binds a clock and inventory.
public partial class OrchardView : Node3D
{
    private TreeCrown[] _trees = [];
    private WorldStage _world = null!;
    private Orchard _orchard = null!;
    private int _pressed = -1, _slot = -1, _contact = -1;
    private CanView Can => _world.Spring.Can;
    private Camera3D Camera => _world.Camera;
    private float Height => GetViewport().GetVisibleRect().Size.Y;
    private bool Here => _world.Travel.Current==Location.Orchard && !_world.Travel.AtSpring && !_world.Travel.InTransit;
    internal Target Target => new(TargetKind.Decoration,GetInstanceId());
    internal OrchardState State => _orchard.Capture();
    internal event System.Action? Changed;

    public override void _Ready()
    {
        _trees = [new(GetNode<Node3D>("AppleTree"),TreeKind.Apple),new(GetNode<Node3D>("PearTree"),TreeKind.Pear)];
        MapScenery.Model(GetNode<Node3D>("Bench"),"garden/picnic",Vector3.Zero,1);
        Render(OrchardState.Initial);
    }

    internal void Bind(WorldStage world)
    {
        _world = world;
        Restore(OrchardState.Initial);
    }

    internal void Restore(OrchardState state)
    {
        _orchard = new(_world.Stock,Can.Home,state);
        Render(state);
    }

    internal void Render(OrchardState state)
    {
        _trees[0].Render(state.Apples);
        _trees[1].Render(state.Pears);
    }

    public double Remaining(int tree, int slot) => _orchard.Remaining((TreeKind)tree,slot);

    internal void Advance(double seconds)
    {
        _orchard.Advance(seconds);
        bool show = Here && Can.Selected;
        foreach (var tree in _trees) tree.Advance(_orchard,seconds,show);
    }

    internal bool Covers(Rect2 button)
    {
        if (!Here) return false;
        var area = button.Grow(Height*.05f);
        foreach (var tree in _trees)
            if (tree.Covers(Camera,area)) return true;
        return false;
    }

    // Dragging a can targets the roots. A selected can also accepts a click on the crown.
    private int TreeAt(Vector2 point, bool rootsOnly, out int slot)
    {
        slot = -1;
        for (int i=0;i<2;i++)
        {
            var tree = _trees[i];
            if (!rootsOnly && !Can.Selected)
            {
                slot = tree.FruitAt(Camera,point,Height*.042f);
                if (slot>=0) return i;
                continue;
            }
            var bottom = Camera.UnprojectPosition(tree.Base+Vector3.Back*.35f);
            var top = Camera.UnprojectPosition(tree.Base+new Vector3(0,rootsOnly ? 1.35f : 4.1f,.75f));
            float width = !rootsOnly && point.Y<bottom.Y-Height*.115f ? .165f : .087f;
            if (point.Y>top.Y-.02f*Height && point.Y<bottom.Y+.028f*Height &&
                Mathf.Abs(point.X-bottom.X)<width*Height) return i;
        }
        return -1;
    }

    internal bool Hit(Vector2 point) => Here && TreeAt(point,false,out _)>=0;
    internal void Begin(Vector2 point) => _pressed = TreeAt(point,false,out _slot);
    internal void Cancel() => _pressed = _slot = _contact = -1;

    internal bool Handle(Vector2 point, bool moved, bool released)
    {
        if (_pressed<0 || (!moved && !released)) return false;
        int tree = _pressed;
        if (_slot<0)
        {
            if (released && Can.Selected && TreeAt(point,false,out _)==tree) Water(tree);
            return false;
        }
        _pressed = -1;
        var id = _orchard.Pick((TreeKind)tree,_slot);
        _trees[tree].Pick(_slot);
        var where = _trees[tree].Base;
        bool selected = _world.ReceiveHarvest(id,where);
        _world.Audio.PlayAt("land",where);
        Changed?.Invoke();
        return selected;
    }

    internal bool DragCan(Vector2 point, bool released, WorldPicker picker)
    {
        int tree = Here ? TreeAt(point,true,out _) : -1;
        // A foreground basket, cup or pet can cover the foot of the tree.
        if (tree>=0 && tree!=_contact)
        {
            if (picker.Pick(point,default,out _).Kind is TargetKind.Object or TargetKind.Leaf)
            {
                _contact = -1;
                return false;
            }
            Water(tree);
        }
        _contact = released || Can.Portions==0 ? -1 : tree;
        if (tree<0) return false;
        if (released && Can.Portions>0) Can.Select(true);
        return true;
    }

    private void Water(int index)
    {
        if (_orchard.Water((TreeKind)index)==WaterResult.None) return;
        var tree = _trees[index];
        tree.Water();
        Can.Pour(tree.Base+new Vector3(0,.61f,.48f));
        _world.Audio.PlayAt("slosh",tree.Base);
        Changed?.Invoke();
    }
}
