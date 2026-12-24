using Godot;
using Pets.Rules;

namespace Pets;

public partial class SeedChest : Node3D
{
    private Node3D _lid = null!, _tray = null!;
    private Camera3D _camera = null!;
    private readonly Node3D[] _packets = new Node3D[12];
    private Tween? _hinge;
    private Vector2 _hand;
    private int _selected = -1;
    public bool Opened => _tray.Visible;
    public int Selection => _selected;
    internal bool Active => Opened || Selection >= 0;

    public override void _Ready() => SetProcess(false);

    internal void Bind(Camera3D camera)
    {
        _camera = camera;
        var model = MapScenery.Model(this,"garden/chest",Vector3.Zero,1);
        _lid = model.GetNode<Node3D>("Lid");
        _tray = new Node3D { Name = "Packets", Visible = false, TopLevel = true };
        AddChild(_tray);
        // Register the packet surfaces before the first interactive frame.
        Build();
    }

    private static MeshInstance3D Tile(Node3D owner, Vector3 at, Vector3 size, string color)
    {
        var tile = new MeshInstance3D
        {
            Position = at, Mesh = new BoxMesh { Size = size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new(color), Roughness=.69f },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        owner.AddChild(tile);
        return tile;
    }

    private void Build()
    {
        Tile(_tray,new(0,0,-.12f),new(6.39f,2.52f,.14f),"965735");
        Tile(_tray,new(0,0,-.04f),new(6.27f,2.4f,.08f),"d59447");
        var green = new StandardMaterial3D { AlbedoColor = new("65b952"), Roughness=.55f };
        for (int i=0;i<12;i++)
        {
            var packet = new Node3D { Name = "Seed"+i, TopLevel = true, Visible = false };
            AddChild(packet);
            _packets[i] = packet;
            var envelope = MapScenery.Model(packet,"garden/packet",Vector3.Zero,1);
            var seals = envelope.GetNode<MeshInstance3D>("Seals");
            if (i>=6) seals.MaterialOverride = green;
            seals.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            envelope.GetNode<MeshInstance3D>("Envelope").CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            var fruit = FruitLibrary.Create((FruitKind)i);
            packet.AddChild(fruit);
            fruit.Position = new(0,-.029f,.38f);
            fruit.Scale = Vector3.One * fruit.Fit(.60f);
            foreach (var child in fruit.GetChildren())
                if (child is MeshInstance3D part) part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    internal void Open()
    {
        _tray.Show();
        foreach (var packet in _packets) packet.Show();
        Swing(-1.12f);
        SetProcess(true);
        Layout();
    }

    internal void Close()
    {
        if (!Active) return;
        _selected = -1;
        _tray.Hide();
        foreach (var packet in _packets) packet.Hide();
        Swing(0);
        SetProcess(false);
    }

    private void Swing(float angle)
    {
        _hinge?.Kill();
        _hinge = CreateTween().SetTrans(Tween.TransitionType.Sine);
        _hinge.TweenProperty(_lid,"rotation:x",angle,.28);
    }

    internal void Select(int kind, Vector2 at)
    {
        if (Opened)
        {
            _tray.Hide();
            for (int i=0;i<12;i++) _packets[i].Visible = i==kind;
            _selected = kind;
        }
        _hand = at;
        Layout();
    }

    private Vector2 Size => GetViewport().GetVisibleRect().Size;
    private float Unit => Mathf.Min(Size.Y*.143f, Size.X*.141f);
    public Vector2 PacketPoint(int i) => Size*new Vector2(.5f,.761f) + new Vector2((i%6-2.5f)*1.025f,(i/6-.5f)*1.16f)*Unit;
    internal int PacketAt(Vector2 at)
    {
        for (int i=0;i<12;i++)
        {
            var d = (at-PacketPoint(i)).Abs();
            if (d.X < Unit*.501f && d.Y < Unit*.56f) return i;
        }
        return -1;
    }

    public override void _Process(double delta) => Layout();

    private void Layout()
    {
        const float depth = 4;
        float unit = _camera.ProjectPosition(Vector2.Zero,depth).DistanceTo(_camera.ProjectPosition(Vector2.Right*Unit,depth));
        Transform3D Pose(Vector2 pos, float scale) => new(_camera.GlobalBasis.Scaled(Vector3.One*(unit*scale)),
            _camera.ProjectPosition(pos,depth));
        if (Opened)
        {
            _tray.GlobalTransform = Pose(Size*new Vector2(.5f,.761f),1);
            for (int i=0;i<12;i++) _packets[i].GlobalTransform = Pose(PacketPoint(i),1);
        }
        else if (_selected>=0)
            _packets[_selected].GlobalTransform = Pose(_hand + new Vector2(-.34f,.25f)*Unit,.71f);
    }
}
