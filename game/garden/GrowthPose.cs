using Godot;
using Pets.Rules;

namespace Pets;

// A fruit, its bud and its flower share a branch pivot and one picking point.
internal sealed class GrowthPose
{
    private readonly Node3D _bud, _bloom, _branch;
    private readonly Vector3 _offset;
    private readonly float _size;
    private readonly float _radius;
    private GrowthStage _stage;
    private float _recoil;
    internal FruitView Fruit { get; }
    internal bool Pickable => _stage == GrowthStage.Ripe && Fruit.Visible && Fruit.Scale.X > _size * .72f;

    internal GrowthPose(Node3D owner, Node3D model, FruitKind kind, int slot)
    {
        _branch = model.GetNode<Node3D>("Branch"+slot);
        var seat = model.GetNode<Node3D>("Seat"+slot);
        _offset = seat.Position - _branch.Position;
        _bud = Copy("Bud");
        _bloom = Copy("Blossom");
        Node3D Copy(string name)
        {
            var copy = (Node3D)model.GetNode<Node3D>(name).Duplicate();
            copy.Name = (name == "Bud" ? "Bud" : "Bloom") + slot;
            owner.AddChild(copy);
            return copy;
        }

        Fruit = FruitLibrary.Create(kind);
        Fruit.Name = "Slot"+slot;
        owner.GetParent().AddChild(Fruit);
        float width = kind switch
        {
            FruitKind.Pineapple => 1.15f,
            FruitKind.Banana => .85f,
            FruitKind.Peach => .80f,
            FruitKind.Kiwi or FruitKind.Lemon or FruitKind.Mandarin => .71f,
            FruitKind.Blueberry or FruitKind.RedCurrant => .51f,
            _ => .608f
        };
        _size = Fruit.Fit(width);
        _radius = width * .54f;
    }

    internal float Radius => _radius;

    internal void Clear()
    {
        Fruit.Free();
        _bud.Free();
        _bloom.Free();
    }

    internal void Play(GrowthStage stage, bool picked)
    {
        _stage = stage;
        if (picked) _recoil = .72f;
    }

    internal void Sample(float t, float canopy, Vector3 soil, float dt)
    {
        _recoil = Mathf.Max(0,_recoil-dt);
        float age = .72f-_recoil;
        float swing = _recoil>0 ? .43f*Mathf.Exp(-6*age)*Mathf.Sin(20*age) : 0;
        _branch.Rotation = new(swing,0,swing*_offset.X);
        var anchor = (_branch.Transform * _offset) * canopy;
        // The GLB is scaled at its root. Branch translations stay in authored metres.
        _bud.Position = _bloom.Position = anchor;
        Fruit.Position = soil + anchor;
        float open = Mathf.SmoothStep(.35f,.86f,t);
        float ripe = Mathf.SmoothStep(.29f,.92f,t);
        float bud = _stage == GrowthStage.Flower ? Mathf.SmoothStep(.04f,.34f,t)*(1-open) : 0;
        float flower = _stage == GrowthStage.Flower ? open : _stage == GrowthStage.Ripe ? 1-ripe : 0;
        float fruit = _stage == GrowthStage.Ripe ? ripe : 0;
        Scale(_bud,bud);
        Scale(_bloom,flower);
        Scale(Fruit,fruit*_size);
    }

    private static void Scale(Node3D node, float size)
    {
        node.Visible = size > .001f;
        if (node.Visible) node.Scale = Vector3.One*size;
    }
}
