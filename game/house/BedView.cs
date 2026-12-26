using Godot;
using Pets.Rules;
using System;

namespace Pets;

public partial class BedView : Node3D
{
    [Signal] public delegate void RequestedEventHandler(BedResult result);
    internal event Action? Changed;
    internal CareDay Care { get; set; } = null!;
    private Bedtime _bed = new();
    internal NightDirector Director { get; private set; } = null!;
    internal TrayView Table { get; private set; } = null!;
    internal BedState State => _bed.State with { Tray = Table.Tray.State };
    internal WishKind? Need => State.InBed && !State.Covered && !Table.Tray.IsOpen
        ? !Care.Drank ? WishKind.Water : !Care.Ate ? WishKind.Food : null
        : null;

    internal void ShowTable()
    {
        if (Need == null) return;
        _world.Pointer.ClearForTray();
        Table.Open();
        Changed?.Invoke();
    }
    private WorldStage _world = null!;
    private NightLight _lamp = null!;
    private LeafMotion _motion = null!;
    private LeafTravel _travel = null!;
    private LeafGaze _gaze = null!;
    private LeafFace _face = null!;
    private BoneAttachment3D _chest = null!;
    private float _restHeight;
    private MeshInstance3D _quilt = null!, _pillow = null!, _mattress = null!;
    private StandardMaterial3D _gold = null!, _green = null!;
    private bool _approach, _climbing, _watching, _highlight;
    private float _climb, _press, _pull, _fold, _peek, _guide;
    private Vector3 _start, _top;
    private Func<Vector3,float> _support = null!;

    internal bool Occupied => _climbing || State.InBed;
    internal bool Busy => Occupied || _approach;
    internal bool Highlight
    {
        get => _highlight;
        set
        {
            if (_highlight == value && _guide <= 0) return;
            _guide = 0;
            _highlight = value;
            // Drag and pause events can both arrive before the next physics tick.
            _mattress.MaterialOverlay = value ? _green : null;
        }
    }
    internal Vector3 Foot => ToGlobal(new(1.06f,0,2.95f));
    internal Vector3 Nest => ToGlobal(new(-.22f,.77f,.18f));
    private bool Here => _world.Travel.Current == Location.Bedroom && !_world.Travel.InTransit;
    private Target Edge => new(TargetKind.Decoration, _quilt.GetInstanceId());

    internal void Bind(WorldStage world)
    {
        _world = world;
        Table = GetNode<TrayView>("../../Tray");
        Table.Bind(world);
        Director = GetNode<NightDirector>("../../Night");
        _support = Support;
        _lamp = GetNode<NightLight>("../Lantern");
        _travel = world.Pet.GetNode<LeafTravel>("Travel");
        _motion = world.Pet.GetNode<LeafMotion>("Motion");
        _gaze = world.Pet.GetNode<LeafGaze>("Gaze");
        _face = world.Pet.GetNode<LeafFace>("Face");
        _chest = (BoneAttachment3D)world.Pet.FindChild("Body02",true,false);
        _restHeight = _chest.GetParent<Skeleton3D>().GetBoneGlobalRest(_chest.BoneIdx).Origin.Y;
        _pillow = GetNode<MeshInstance3D>("Model/Pillow");
        _mattress = GetNode<MeshInstance3D>("Model/Mattress");
        _quilt = GetNode<MeshInstance3D>("Model/Quilt");
        _gold = Overlay(new("ffca39"));
        _green = Overlay(new("adff74"));
        _travel.Arrived += Arrive;
        world.Light.EveningStarted += Evening;
    }

    internal void DressRoom(Outfit wear) => CollectionView.Bedroom(GetParent<Node3D>(),_quilt,wear);

    private static StandardMaterial3D Overlay(Color color) => new()
    {
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new(color,.48f)
    };

    public override void _ExitTree()
    {
        if (_world == null) return;
        _travel.Arrived -= Arrive;
        _world.Light.EveningStarted -= Evening;
    }

    private void Evening()
    {
        _bed.Evening();
        Changed?.Invoke();
    }

    internal void Restore(BedState state)
    {
        _bed = new(state with { Tray = default });
        Table.Restore(state.Tray);
        if (!state.InBed) return;
        _travel.Lift();
        Settle();
        _press = 1;
        _fold = state.Covered ? 1 : 0;
        Dress(0);
        if (state.Covered) Director.Resume(_world, state.Stage);
    }

    internal void Checkpoint(BedState state)
    {
        if (state.Covered) _bed = new(state);
        else Leave();
    }

    internal void Guide()
    {
        if (!Here) _world.House.OpenRoom(Location.Bedroom, TravelSource.Hint);
        _mattress.MaterialOverlay = _green;
        _guide = 4;
    }

    private bool At(Vector2 point, Vector3 centre, float width, float height)
    {
        var camera = _world.Camera;
        var origin = camera.UnprojectPosition(centre);
        float unit = origin.DistanceTo(camera.UnprojectPosition(centre + Vector3.Right));
        var distance = (point-origin).Abs();
        return distance.X <= width*unit && distance.Y <= height*unit;
    }

    internal bool OnBed(Vector2 point) => Here && At(point, ToGlobal(new(0,.82f,0)),1.8f,.78f);

    internal Target? Pick(Vector2 point)
    {
        if (!Here) return null;
        if (At(point, _lamp.GlobalPosition+Vector3.Up*1.72f,.73f,1))
            return new(TargetKind.Decoration,_lamp.GetInstanceId());
        if (State.InBed && !State.Covered && At(point, ToGlobal(new(1.13f,1,.09f)),.67f,.66f))
            return Edge;
        if (OnBed(point) || At(point,ToGlobal(new(1.06f,.3f,1.42f)),.78f,.42f)
            || At(point,ToGlobal(new(-1.48f,1.52f,-.35f)),.68f,.84f))
            return new(TargetKind.Decoration,GetInstanceId());
        return null;
    }

    internal bool Owns(Target target) => target.Kind == TargetKind.Decoration &&
        (target == Edge || target.Id == GetInstanceId() || target.Id == _lamp.GetInstanceId());

    internal void Handle(Target owner, Vector2 point, bool moved, bool released, bool onPet)
    {
        if (owner == Edge && moved)
        {
            var edge = _world.Camera.UnprojectPosition(ToGlobal(new(.72f,1,0)));
            var to = _world.Camera.UnprojectPosition(Nest + Vector3.Up*.6f);
            _pull = Mathf.Clamp((point-edge).Dot(to-edge)/(to-edge).LengthSquared(),0,1);
            if (released) Cover(onPet || (_pull >= .5f && OnBed(point)),InputMethod.Drag);
            return;
        }
        if (!released || moved || Pick(point) != owner) return;
        if (owner == Edge) _bed.Select();
        else if (owner.Id == _lamp.GetInstanceId())
        {
            _bed.ToggleLight();
            _world.Soundscape.Interface("ui/touch");
        }
        else
        {
            if (Occupied) return;
            Highlight = false;
            _travel.GoTo(Foot);
            _approach = _travel.Walking;
            return;
        }
        Changed?.Invoke();
    }

    internal void Cover(bool onPet,InputMethod method=InputMethod.Click)
    {
        if(!onPet && _pull>.15f && Care.Ate && Care.Drank) _world.MissedLesson?.Invoke("H10");
        _pull = 0;
        var result = _bed.Release(onPet, Care.Ate, Care.Drank);
        if (result != BedResult.None) _world.Audio.PlayAt("bedroom/quilt",Nest);
        if (result == BedResult.NeedTable)
        {
            ShowTable();
            _peek = 1.38f;
            _face.React("Surprise");
        }
        if (result == BedResult.SleepRequested)
        {
            _world.Learned?.Invoke("H10",method);
            Table.Close();
            StopWatching();
            Director.Resume(_world, State.Stage);
        }
        Changed?.Invoke();
        if (result != BedResult.None) EmitSignal(SignalName.Requested, (int)result);
    }

    internal void Cancel()
    {
        Highlight = false;
        _pull = 0;
        if (!State.Selected) return;
        _bed.Cancel();
        Changed?.Invoke();
    }

    internal void StopApproach()
    {
        if (!_approach) return;
        _travel.Stop();
        _approach = false;
    }

    private void Arrive()
    {
        if (!_approach) return;
        _approach = false;
        _travel.Lift();
        _climbing = true;
        _start = _travel.Front;
        _climb = 0;
        _motion.FollowPassage("StepStair");
        _motion.SetPace(.7f,0);
    }

    private void Climb(float dt)
    {
        _climb += dt;
        // Lead with the front segment. Each pair of feet reaches the steps in turn.
        if (_climb <= 2.85f)
        {
            float t = Mathf.SmoothStep(0,2.85f,_climb);
            var corner = ToGlobal(new(1.05f,0,.03f));
            var end = Nest + new Vector3(-.48f,0,.17f);
            var a = _start.Lerp(corner,t);
            var b = corner.Lerp(end,t);
            var front = a.Lerp(b,t);
            front.Y = Support(front);
            _travel.Climb(front,b-a,dt,_support);
            _top = _world.Pet.GlobalPosition;
            return;
        }
        float blend = Mathf.SmoothStep(2.85f,3.54f,_climb);
        _world.Pet.GlobalPosition = _top.Lerp(Nest,blend);
        _travel.Relax(Mathf.Min(1,dt*4),blend);
        if (blend >= 1) Settle();
    }

    private float Support(Vector3 point)
    {
        float z = ToLocal(point).Z;
        return GlobalPosition.Y + .77f * (1 - Mathf.SmoothStep(.6f,2.05f,z));
    }

    internal void Settle()
    {
        _climbing = false;
        _motion.FollowPassage("");
        _travel.Lift();
        _travel.Relax(1);
        _world.Pet.GlobalPosition = Nest;
        _bed.Enter();
        _world.Audio.PlayAt("bedroom/bed",Nest);
        _face.React("Smile");
        Changed?.Invoke();
    }

    internal void Leave(bool lift = false)
    {
        StopApproach();
        StopWatching();
        if (lift || _highlight) Highlight = false;
        if (!Occupied) return;
        if (_climbing) _travel.Relax(1);
        _climbing = false;
        Table.Close();
        _bed.Leave();
        _motion.FollowPassage("");
        _motion.SetPace(0,0);
        _motion.Nestle(0);
        _face.SlowBlink = 0;
        _peek = _pull = _press = _fold = 0;
        Dress(0);
        if (!lift)
        {
            _travel.Land(false);
            _world.Pet.GlobalPosition = Foot;
            _travel.EnterSurface();
        }
        Changed?.Invoke();
    }

    private void StopWatching()
    {
        if (_watching) _gaze.GardenTarget = null;
        _watching = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Here) return;
        float dt = (float)delta;
        if (_climbing) Climb(dt);
        _lamp.Display(State.LampOn,State.Covered,dt);
        if (State.LampOn && !State.Covered && !_gaze.AttendingPointer &&
            (State.InBed || _travel.Resting) && _world.Pointer.CapturedId == 0)
        {
            _watching = true;
            _gaze.GardenTarget = _lamp.Star;
        }
        else StopWatching();
        Dress(dt);
    }

    private void Dress(float dt)
    {
        if (_guide > 0 && (_guide -= dt) <= 0) _mattress.MaterialOverlay = null;
        _peek = Mathf.Max(0,_peek-dt);
        float wake = Director.WakeTime;
        _press = Mathf.MoveToward(_press, State.InBed && wake < 1.12f ? 1 : 0,dt*3);
        _mattress.Position = Vector3.Down*(.045f*_press);
        _pillow.Position = Vector3.Down*(.114f*_press);
        _quilt.MaterialOverlay = State.Selected ? _gold : null;
        float goal = State.Covered ? 1 - Mathf.SmoothStep(.06f,.64f,wake) : _peek > .59f ? .82f : _pull;
        _fold = Mathf.MoveToward(_fold,goal,dt*2.35f);
        float tucked = Mathf.SmoothStep(0,1,_fold);
        _quilt.SetBlendShapeValue(0,tucked);
        // Arch over the back during the pull, then settle with room to breathe.
        const float hemHeight = .55f;
        float extraHeight = .06f * tucked + .4f * Mathf.Sin(Mathf.Pi * tucked);
        float size = ((LeafPalette)_world.Pet).BodySize;
        extraHeight += Mathf.Max(0,size-1)*4*tucked;
        // Keep the foot of the quilt fixed. The shorter body leaves the
        // hatchling's cheek closer to the centre of the mattress.
        float inset = .128f * Mathf.SmoothStep(.95f,.65f,size) * tucked;
        _quilt.Scale = new(1-inset,1 + extraHeight,1);
        // Follow the actual Nest pose, including its phase after a pause or reload.
        float breath = Mathf.Clamp((_chest.Position.Y - _restHeight + .04f)*1.5f,-.027f,.027f);
        _quilt.Position = new(1.72f*inset,breath*_fold - hemHeight*extraHeight + (State.Selected ? .085f : 0),0);
        if (!State.InBed) return;
        float peek = Mathf.SmoothStep(0,.47f,_peek)*Mathf.SmoothStep(1.38f,.9f,_peek);
        _motion.Nestle(_press*(1-.83f*peek), tucked);
        _face.SlowBlink = State.Covered ? _fold * (1 - Mathf.SmoothStep(.05f,.28f,wake)) : 0;
    }
}
