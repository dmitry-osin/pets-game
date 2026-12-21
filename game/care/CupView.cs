using Godot;
using Pets.Rules;

namespace Pets;

public partial class CupView : Node3D
{
    internal event System.Action? Refilled;
    internal const float Radius = 0.38f;
    private const float Height = 0.222f;
    private static readonly StringName Fill = "fill";
    private static readonly StringName Slope = "slope";
    private Cup _cup = new();
    private readonly FruitGlow _glow = new();
    private MeadowAudio _sound = null!;
    private Vector3 _lastSlosh;
    private readonly MeshInstance3D[] _drops = new MeshInstance3D[5];
    private PlayArea _area = null!;
    private BasketView _basket = null!;
    private MeadowCamera _camera = null!;
    private Node3D _rim = null!, _nose = null!;
    private MeshInstance3D _water = null!;
    private Node3D _left = null!, _right = null!, _gripL = null!, _gripR = null!;
    private Vector3 _home, _rest, _drop, _start;
    private Basis _from;
    private float _fall = 1, _grasp, _fill = 1, _wave, _spray = 1;
    private bool _preview, _sprinkle, _settled;

    [Export] public ShaderMaterial WaterMaterial { get; set; } = null!;
    [Export] public SphereMesh Droplet { get; set; } = null!;
    public double Level => _cup.Level;
    internal Node3D Model { get; private set; } = null!;
    internal Vector3 Rest => Available ? _rest : _home;
    internal bool Choosing { get; private set; }
    internal bool Dragging { get; private set; }
    internal bool Serving { get; private set; }
    internal bool Available => _cup.Available;
    internal Target Target => new(TargetKind.Object, Model.GetInstanceId());

    public override void _Ready()
    {
        _basket = GetNode<BasketView>("../Basket");
        _camera = GetParent<LocationView>().Stage.Camera;
        _area = GetNode<PlayArea>("../PlayArea");
        var seat = _area.GetNode<CollisionShape3D>("Obstacles/Cup");
        _home = seat.GlobalPosition + Vector3.Up * (Height - ((CylinderShape3D)seat.Shape).Height / 2);
        _sound = GetParent<LocationView>().Stage.Audio;
        Model = GetNode<Node3D>("Mug");
        Model.GlobalPosition = _rest = _home;
        _rim = Model.GetNode<Node3D>("RimContact");
        _water = Model.GetNode<MeshInstance3D>("Water");
        _water.MaterialOverride = WaterMaterial;
        var glass = Model.GetNode<MeshInstance3D>("Glass");
        glass.MaterialOverride = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(0.65f, 0.89f, 1, 0.16f),
            Roughness = 0.19f
        };
        glass.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        var pet = GetParent<LocationView>().Stage.Pet;
        _nose = (Node3D)pet.FindChild("Nose", true, false);
        _left = (Node3D)pet.FindChild("PawL", true, false);
        _right = (Node3D)pet.FindChild("PawR", true, false);
        // The handles are labelled facing the child, opposite the pet's paws.
        _gripL = Model.GetNode<Node3D>("GripR");
        _gripR = Model.GetNode<Node3D>("GripL");
        GetNode<MeshInstance3D>("Glow").Mesh = _glow.Mesh;
        for (int i = 0; i < _drops.Length; i++)
        {
            _drops[i] = new MeshInstance3D { Mesh = Droplet, Visible = false };
            AddChild(_drops[i]);
        }
    }

    internal CupSnapshot Capture()
    {
        if (!Available) return new(0, null, Level * Cup.FillSeconds);
        var position = Serving ? _basket.Landing(Model.GlobalPosition + Vector3.Back * 0.67f, true)
            : Dragging ? _drop : _rest;
        return new((int)(Level * Cup.Portions), position == _home ? null : new(position.X, position.Z), 0);
    }

    internal void Restore(CupSnapshot state, MeadowChoice choice)
    {
        _cup = Cup.Restore(state);
        _rest = state.Position is { } p ? new(p.X, Height, p.Z) : _home;
        _area.DroppedCup = state.Position.HasValue ? _rest : null;
        Model.GlobalTransform = new(Basis.Identity, _rest);
        _from = Basis.Identity;
        _start = _rest;
        _fill = (float)Level;
        Water(0);
        if (choice == MeadowChoice.Cup) Click();
    }

    internal void Click()
    {
        if (Choosing)
        {
            Cancel();
            return;
        }
        Choosing = true;
        _fall = 1;
        Model.GlobalTransform = new(Basis.Identity, _rest + Vector3.Up * 0.1f);
    }

    internal void Preview(Vector3? ground, Vector3? pet)
    {
        _glow.Pet = pet;
        _preview = ground.HasValue || pet != null;
        if (ground.HasValue)
            _drop = _basket.Landing(ground.Value, true);
    }

    internal void Drag(Vector2 point)
    {
        _glow.Pet = null;
        Choosing = Dragging = _preview = true;
        _fall = 1;
        Model.GlobalTransform = new(Basis.Identity, _basket.Hand(point, true, out _drop));
        if (Model.GlobalPosition.DistanceSquaredTo(_lastSlosh) > .64f)
        {
            _lastSlosh = Model.GlobalPosition;
            _sound.PlayAt("slosh", _lastSlosh);
        }
    }

    internal void Place(Vector3 point)
    {
        _rest = _basket.Landing(point, true) + Vector3.Up * Height;
        Cancel();
    }

    internal void Cancel(bool immediately = false)
    {
        if (!Choosing)
            return;
        if (Dragging)
            _rest = _drop + Vector3.Up * Height;
        _area.DroppedCup = _rest == _home ? null : _rest;
        Choosing = Dragging = _preview = false;
        if (immediately)
        {
            _grasp = 0;
            Paws();
        }
        if (immediately || _fall >= 1)
        {
            _fall = 1;
            Model.GlobalTransform = new(Basis.Identity, _rest);
        }
    }

    internal void ReleaseGrip()
    {
        _grasp = 0;
        Paws();
        if (!Available) return;
        _fall = 1;
        Model.GlobalTransform = new(Basis.Identity, _rest);
    }

    internal void Serve()
    {
        _fall = 1;
        _preview = false;
        Serving = true;
        _sound.PlayAt("slosh", Model.GlobalPosition);
    }

    internal void StopServing(Vector3 beside)
    {
        Serving = false;
        _drop = _basket.Landing(beside, true);
        _rest = _drop + Vector3.Up * Height;
        _area.DroppedCup = _rest;
        _start = Model.GlobalPosition;
        _from = Model.GlobalBasis;
        _fall = 0;
    }

    internal void Hold(Node3D mouth, Vector3 start, float approach, float tilt)
    {
        var forward = mouth.GlobalBasis.Z.Slide(Vector3.Up).Normalized();
        var basis = Basis.LookingAt(-forward, Vector3.Up) * new Basis(Vector3.Right, -tilt);
        var target = mouth.GlobalPosition + Vector3.Up * 0.026f - basis * _rim.Position;
        Model.GlobalPosition = start.Lerp(target, Mathf.SmoothStep(0, 0.90f, approach));
        Model.GlobalBasis = Basis.Identity.Slerp(basis, Mathf.SmoothStep(0, 0.85f, approach));
        float gap = Model.GlobalPosition.DistanceTo(target);
        _grasp = Mathf.SmoothStep(0.32f, 0.85f, approach) * (1 - Mathf.SmoothStep(0.12f, 0.55f, gap));
        Paws();
    }

    private void Paws()
    {
        Align(_left, _gripL);
        Align(_right, _gripR);
    }

    private void Align(Node3D socket, Node3D grip)
    {
        var paw = socket.GetParent<Node3D>();
        paw.Position = (paw.GetParent<Node3D>().ToLocal(grip.GlobalPosition) - socket.Position) * _grasp;
    }

    internal bool Sip()
    {
        _cup.Sip();
        _wave = 1;
        return !Available;
    }

    internal bool Shaking => _spray < 1;

    internal void FinishDrink()
    {
        _start = Model.GlobalPosition;
        _from = Model.GlobalBasis;
        _area.DroppedCup = null;
        Serving = Choosing = Dragging = false;
        _sprinkle = !_sprinkle;
        if (_sprinkle)
            _spray = 0;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!Available && !Serving)
            ReturnAndFill(delta);
        else if (_fall < 1)
        {
            _fall = Mathf.Min(1, _fall + dt * 3.8f);
            Lower(_fall, _rest);
            if (_fall >= 1) _sound.PlayAt("land", _rest, .48f);
        }
        if (!Serving && _grasp > 0)
        {
            float next = Mathf.MoveToward(_grasp, 0, dt * 5);
            // Once released, return from the last local pose independently of the cup.
            _left.GetParent<Node3D>().Position *= next / _grasp;
            _right.GetParent<Node3D>().Position *= next / _grasp;
            _grasp = next;
        }
        Water(dt);
        Drops(dt);
        _glow.Draw(dt, Choosing && !Serving ? Model.Position : null, _glow.Goal(this, _preview, _drop),
            _camera.GlobalBasis, _camera.View.Close || _camera.Transitioning, 0.39f);
    }

    private void Lower(float t, Vector3 destination)
    {
        Model.GlobalBasis = _from.Slerp(Basis.Identity, Mathf.SmoothStep(0, 0.65f, t));
        Model.GlobalPosition = _start.Lerp(destination, Mathf.SmoothStep(0, 1, t));
    }

    private void ReturnAndFill(double delta)
    {
        bool returning = _cup.Returning;
        _cup.Tick(delta);
        if (returning && !_cup.Returning) _sound.PlayAt("fill", _home);
        float t = (float)_cup.ReturnProgress;
        Lower(t, _home);
        Model.GlobalPosition += Vector3.Up * (0.32f * Mathf.Sin(Mathf.Pi * t));
        if (Available)
        {
            Model.GlobalPosition = _rest = _home;
            _glow.Burst(0, Model.Position);
            _sound.PlayAt("refill", Model.GlobalPosition);
            Refilled?.Invoke();
        }
    }

    private void Water(float dt)
    {
        if (_settled && Available && !Serving && _fall >= 1)
            return;
        _wave = Mathf.Max(0, _wave - dt * 1.65f);
        _fill = Mathf.MoveToward(_fill, (float)Level, dt * 1.3f);
        _water.Visible = _fill > 0;
        // Limit the moving surface to the space between the base and lip.
        float limit = (0.32f - 0.282f * _fill) / 0.185f;
        float slope = -Model.GlobalBasis.Z.Y / Model.GlobalBasis.Y.Y;
        slope += 0.115f * _wave * Mathf.Sin(15 * _wave);
        _settled = _wave == 0 && _fill == (float)Level && slope == 0;
        WaterMaterial.SetShaderParameter(Fill, _fill);
        WaterMaterial.SetShaderParameter(Slope, Mathf.Clamp(slope, -limit, limit));
    }

    private void Drops(float dt)
    {
        _spray = Mathf.Min(1, _spray + dt * 1.8f);
        bool filling = !Available && Level > 0;
        for (int i = 0; i < _drops.Length; i++)
        {
            var drop = _drops[i];
            drop.Visible = filling || (i == 0 && _spray < 1);
            if (filling)
            {
                float t = ((float)Level * 3 + i * 0.2f) % 1;
                drop.GlobalPosition = _home + new Vector3(0.1f * Mathf.Sin(i * 4), 0.87f - 0.73f * t * t, 0);
                drop.Scale = Vector3.One * (0.1f + Mathf.Sin(t * Mathf.Pi));
            }
            else if (drop.Visible)
            {
                drop.GlobalPosition = _nose.GlobalPosition + _camera.GlobalBasis *
                    new Vector3(0.55f * _spray, _spray * (1.1f - 1.55f * _spray), 0.08f);
                drop.Scale = Vector3.One * (1 - _spray);
            }
        }
    }
}
