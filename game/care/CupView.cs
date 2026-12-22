using Godot;
using Pets.Rules;

namespace Pets;

public partial class CupView : Node3D
{
    internal const float Radius = 0.38f;
    private const float Height = 0.222f;
    private static readonly StringName Fill = "fill";
    private static readonly StringName Slope = "slope";
    private WorldStage _world = null!;
    private TrayView? _tray;
    internal bool Bedside => _tray != null;
    private Cup _cup => _tray?.Tray.Water ?? _world.Water;
    internal void OnTray(TrayView tray, Vector3 seat)
    {
        _tray = tray;
        _home = _rest = seat + Vector3.Up * Height;
        _fill = (float)Level;
        _settled = false;
        _fall = 1;
        Model.Transform = new(Basis.Identity, _rest);
        Show();
        Water(0);
    }
    internal KitchenSink? Sink { get; private set; }
    internal bool CanPick => Visible && (Available || Sink != null && !_cup.Returning);
    private readonly FruitGlow _glow = new();
    private MeadowAudio _sound = null!;
    private Vector3 _lastSlosh;
    private MeshInstance3D _noseDrop = null!;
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
    internal Vector3 Rest => _rest;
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
        var place = GetParent<LocationView>();
        _world = place.Stage;
        Sink = place.GetNodeOrNull<KitchenSink>("Sink");
        if (Sink != null)
        {
            _home = place.ToLocal(place.GetNode<Node3D>("Furniture/PantryTable/MugSeat").GlobalPosition);
            Hide();
        }
        else if (place is Meadow)
        {
            var seat = _area.GetNode<CollisionShape3D>("Obstacles/Cup");
            _home = seat.Position + Vector3.Up * (Height - ((CylinderShape3D)seat.Shape).Height / 2);
        }
        else Hide();
        _sound = _world.Audio;
        Model = GetNode<Node3D>("Mug");
        Model.Position = _rest = _home;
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
        _noseDrop = new MeshInstance3D { Mesh = Droplet, Visible = false };
        AddChild(_noseDrop);
    }

    internal CupSnapshot Capture()
    {
        if (Sink?.Docked == true) return new(_cup.Remaining, null, AtSink: true);
        if (!Available) return new(0, null);
        var position = Serving ? _basket.Landing(Model.GlobalPosition + Vector3.Back * 0.67f, true)
            : Dragging ? _drop : _rest;
        return new(_cup.Remaining, position == _home ? null : new(position.X, position.Z));
    }

    internal void Restore(CupSnapshot state, MeadowChoice choice, bool present)
    {
        Visible = present;
        if (!Visible) return;
        _rest = state.Position is { } p ? new(p.X, Height, p.Z) : _home;
        _area.DroppedCup = state.Position.HasValue ? ToGlobal(_rest) : null;
        if (state.AtSink) Dock(restore: true);
        Model.Transform = new(Basis.Identity, _rest);
        _from = Basis.Identity;
        _start = _rest;
        _fill = (float)Level;
        Water(0);
        if (choice == MeadowChoice.Cup) Click();
    }

    internal void Arrive(bool held, bool sparkle)
    {
        Show();
        if (held)
        {
            Place(_world.Pet.GlobalPosition + new Vector3(1, 0, .6f));
            Click();
        }
        _fill = (float)Level;
        Water(0);
        if (sparkle) _glow.Burst(0, Model.Position);
    }

    internal void BringNear()
    {
        if (!Available) return;
        var home = _world.Layout.Resolve(_world.Transfer.CupHome).Food!.Cup;
        if (home != this)
        {
            home.Leave(true);
            home.Hide();
        }
        Place(_world.Pet.GlobalPosition + new Vector3(1, 0, .6f));
        ReleaseGrip();
        Arrive(false, true);
    }

    internal void Dock(bool restore = false)
    {
        if (Sink == null) return;
        _rest = Sink.Seat;
        _area.DroppedCup = null;
        Choosing = Dragging = _preview = false;
        _start = Model.Position;
        _from = Model.Basis;
        _fall = restore ? 1 : 0;
        Sink.Install(restore);
    }

    internal void Leave(bool taking)
    {
        if (taking) Sink?.RemoveCup();
        Sink?.Stop(StopKind.Leave);
        if (!Visible || Sink?.Docked == true) return;
        if (_cup.Returning)
        {
            _cup.Tick(Cup.ReturnSeconds);
            if (Sink == null)
            {
                Hide();
                _world.Layout.Resolve(Location.Meadow).Area.Retire("Cup");
            }
            _world.KitchenFood.Cup.Show();
        }
        _fall = 1;
        _area.DroppedCup = null;
        Model.Transform = new(Basis.Identity, _rest = _home);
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
        Model.Transform = new(Basis.Identity, _rest + Vector3.Up * 0.1f);
    }

    internal void Preview(Vector3? ground, Vector3? pet)
    {
        _glow.Pet = pet;
        _preview = ground.HasValue || pet != null;
        if (ground.HasValue)
            _drop = _basket.Landing(ground.Value, true);
    }

    internal void Drag(Vector2 point, bool park = false)
    {
        Sink?.RemoveCup();
        _glow.Pet = null;
        Choosing = Dragging = true;
        _preview = !park;
        _fall = 1;
        Model.GlobalTransform = new(Basis.Identity, _basket.Hand(point, true, out _drop, park));
        if (Model.GlobalPosition.DistanceSquaredTo(_lastSlosh) > .64f)
        {
            _lastSlosh = Model.GlobalPosition;
            _sound.PlayAt("slosh", _lastSlosh);
        }
    }

    internal void Place(Vector3 point)
    {
        Sink?.RemoveCup();
        _rest = _basket.ReachableDrop(_basket.Landing(point,true),Height,true) + Vector3.Up * Height;
        _area.DroppedCup = _rest;
        Cancel();
    }

    internal void LowerAtEdge()
    {
        _start = Model.GlobalPosition;
        _from = Model.GlobalBasis;
        _fall = 0;
        Cancel();
    }

    internal void Release()
    {
        if (Dragging && !Bedside) _drop = _basket.ReachableDrop(_drop,Height,true);
        Cancel();
    }

    internal void Cancel(bool immediately = false)
    {
        if (!Choosing)
            return;
        if (Dragging && !Bedside)
            _rest = _drop + Vector3.Up * Height;
        if (!Bedside) _area.DroppedCup = _rest == _home || Sink?.Docked == true ? null : _rest;
        Choosing = Dragging = _preview = false;
        _glow.Mesh.ClearSurfaces();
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
        Sink?.RemoveCup();
        Serving = true;
        _sound.PlayAt("slosh", Model.GlobalPosition);
    }

    internal void StopServing(Vector3 beside)
    {
        Serving = false;
        if (!Bedside)
        {
            _drop = _basket.Landing(beside, true);
            _rest = _drop + Vector3.Up * Height;
            _area.DroppedCup = _rest;
        }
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

    internal bool LookingInside => _cup.Returning && !Serving;
    internal bool Shaking => _spray < 1;

    internal void FinishDrink()
    {
        _start = Model.GlobalPosition;
        _from = Model.GlobalBasis;
        Serving = Choosing = Dragging = false;
        if (_tray != null)
        {
            _tray.Tray.Refill();
            _fall = 0;
            return;
        }
        _area.DroppedCup = null;
        _sprinkle = !_sprinkle;
        if (_sprinkle)
            _spray = 0;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!_cup.Returning && _fall < 1)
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

    internal bool Advance(double seconds)
    {
        if (!_cup.Returning || Serving || !Visible) return false;
        _cup.Tick(seconds);
        float t = (float)_cup.ReturnProgress;
        // Give the pet time to peek into the mug before it floats home.
        float flight = Mathf.SmoothStep(.22f, 1, t);
        var destination = Sink != null || GetParent() is Meadow ? _home : _start + Vector3.Up*.32f;
        Lower(flight, destination);
        Model.GlobalPosition += Vector3.Up * (0.32f * Mathf.Sin(Mathf.Pi * flight));
        if (_cup.Returning) return false;
        Model.Position = _rest = _home;
        _fall = 1;
        _glow.Burst(0, Model.Position);
        if (Sink == null)
        {
            Hide();
            _world.Layout.Resolve(Location.Meadow).Area.Retire("Cup");
            _world.KitchenFood.Cup.Show();
            _world.GetNode<HintView>("Wish/View").InviteTap();
        }
        else
        {
            Sink.Highlight();
            _world.GetNode<HintView>("Wish/View").InviteTap();
        }
        return true;
    }

    private void Water(float dt)
    {
        float target = (float)(Sink?.Docked == true ? Sink.Level : Level);
        if (_settled && _fill == target && !Serving && _fall >= 1)
            return;
        _wave = Mathf.Max(0, _wave - dt * 1.65f);
        _fill = Mathf.MoveToward(_fill, target, dt * 1.6f);
        _water.Visible = _fill > 0;
        // Limit the moving surface to the space between the base and lip.
        float limit = (0.32f - 0.282f * _fill) / 0.185f;
        float slope = -Model.GlobalBasis.Z.Y / Model.GlobalBasis.Y.Y;
        slope += 0.115f * _wave * Mathf.Sin(15 * _wave);
        _settled = _wave == 0 && _fill == target && slope == 0;
        WaterMaterial.SetShaderParameter(Fill, _fill);
        WaterMaterial.SetShaderParameter(Slope, Mathf.Clamp(slope, -limit, limit));
    }

    internal void Splash()
    {
        _spray = 0;
        var face = _world.Pet.GetNode<LeafFace>("Face");
        face.React("Blink");
        face.React("Smile");
        _world.Pet.GetNode<LeafGaze>("Gaze").Splash();
    }

    private void Drops(float dt)
    {
        _spray = Mathf.Min(1, _spray + dt * 1.8f);
        var drop = _noseDrop;
        drop.Visible = _spray < 1;
        if (!drop.Visible) return;
        drop.GlobalPosition = _nose.GlobalPosition + _camera.GlobalBasis *
            new Vector3(0.55f * _spray, _spray * (1.1f - 1.55f * _spray), 0.08f);
        drop.Scale = Vector3.One * (1 - _spray);
    }
}
