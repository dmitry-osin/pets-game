using Godot;
using Pets.Rules;

namespace Pets;

// One permanent attachment. Only presentation interpolates a confirmed watering.
internal sealed class TreeCrop
{
    private static readonly Color Green = new("53c74b");
    private static readonly Color Golden = new("ffc238");
    private readonly TreeKind _tree;
    private readonly Node3D _bud, _flower;
    private readonly FruitView _fruit;
    private readonly StandardMaterial3D _skin;
    private readonly Color _ripe;
    private readonly float _size;
    private double _display = -1;
    private double _from;
    internal Vector3 Seat => _fruit.Position;
    internal Vector3 Center => _fruit.GlobalPosition;
    internal bool Ripe => _display == 0;

    internal TreeCrop(Node3D owner, Node3D model, TreeKind tree, int index)
    {
        _tree = tree;
        var seat = model.GetNode<Node3D>("Seat"+index).Position;
        _bud = Copy("Bud");
        _flower = Copy("Blossom");
        Node3D Copy(string name)
        {
            var node = (Node3D)model.GetNode<Node3D>(name).Duplicate();
            node.Name = name+index;
            owner.AddChild(node);
            node.Position = seat;
            return node;
        }

        _fruit = FruitLibrary.Create(tree == TreeKind.Apple ? FruitKind.Apple : FruitKind.Pear);
        _fruit.Name = "Slot"+index;
        owner.AddChild(_fruit);
        _fruit.Position = seat;
        _size = _fruit.Fit(tree == TreeKind.Apple ? .74f : .84f);
        var body = _fruit.GetNode<MeshInstance3D>("Whole");
        _skin = (StandardMaterial3D)body.GetActiveMaterial(0).Duplicate();
        _ripe = _skin.AlbedoColor;
        body.SetSurfaceOverrideMaterial(0,_skin);
    }

    internal void StartPour() => _from = _display;

    internal void Pick(double remaining)
    {
        // Detaching during a refresh also cancels this slot's old animation.
        _from = -1;
        Show(remaining);
    }

    internal void Show(double remaining, float progress = 1)
    {
        double left = progress < 1 && _from > 0 ? double.Lerp(_from,remaining,progress) : remaining;
        if (_display == left) return;
        _display = left;
        var stage = Orchard.StageAt(_tree,left);
        float age = 6*(1-(float)(left/Orchard.Duration(_tree)));
        _bud.Visible = stage == TreeStage.Bud;
        _flower.Visible = stage == TreeStage.Flower;
        _fruit.Visible = stage >= TreeStage.Green;
        if (_bud.Visible) _bud.Scale = Vector3.One*(.74f+.3f*age);
        if (_flower.Visible) _flower.Scale = Vector3.One*(.45f+.55f*Mathf.SmoothStep(1,1.35f,age));
        if (!_fruit.Visible) return;
        float ripeness = Mathf.SmoothStep(4,6,age);
        _fruit.Scale = Vector3.One*(_size*(.32f+.24f*Mathf.SmoothStep(2,4,age)+.44f*ripeness));
        // A direct red/green blend turns muddy halfway through an apple's blush.
        _skin.AlbedoColor = _tree == TreeKind.Pear ? Green.Lerp(_ripe,ripeness)
            : ripeness<.5f ? Green.Lerp(Golden,2*ripeness) : Golden.Lerp(_ripe,2*ripeness-1);
    }
}
