using Godot;
using Pets.Rules;
using Turn = Pets.Rules.Activity;

namespace Pets;

// One exchange, followed by a short solo turn only if the child leaves the ball free.
public partial class LeafBall : Node
{
    private enum Phase { Idle, Watch, Rally, Chase, WindUp, Wait, Around, Peek, Climb, Celebrate, Explore }

    private BallBody _ball = null!;
    private PointerRouter _pointer = null!;
    private FeedingView? _food;
    private MeadowAudio _sound = null!;
    private LeafMotion _motion = null!;
    private LeafGaze _gaze = null!;
    private LeafFace _face = null!;
    private LeafTravel _travel = null!;
    private TouchZones _touch = null!;
    private Node3D _head = null!, _nose = null!, _left = null!, _right = null!;
    private BallPose _pose = null!;
    private readonly BallResponse _contact = new();
    private Phase _phase;
    private float _age, _nextRoute, _beat;
    private string _clip = "";
    private BallAction _serve;
    private bool _flew;
    private bool _inviting;
    private float _wait;

    private float _timeout;
    private int _returns;
    private Vector3 _strikePoint;
    private static readonly Vector3 Flat = new(1, 0, 1);

    public int Hits { get; private set; }
    public string Activity => _phase.ToString();
    public string Clip => _clip;
    private Vector3 Offset => (_ball.GlobalPosition - _travel.Front) * Flat;

    internal bool Offering => _inviting && _phase == Phase.Wait && _ball.Settled;
    internal bool ActivePlay => _phase is not (Phase.Idle or Phase.Wait or Phase.Explore);

    internal Turn Occupation => _phase switch
    {
        Phase.Idle => Turn.Idle,
        Phase.Watch => Turn.Direct,
        Phase.Explore => Turn.Explore,
        Phase.Around or Phase.Peek or Phase.Climb => Turn.Solo,
        Phase.WindUp when _clip == "BallPop" => Turn.Solo,
        Phase.Celebrate when _serve != BallAction.Pop => Turn.Solo,
        Phase.Wait => Turn.Invite,
        _ => _inviting ? Turn.Invite : Turn.Direct
    };

    internal Turn Completed => _phase switch
    {
        Phase.Wait when _age > _wait && _ball.Settled => Turn.Invite,
        Phase.Celebrate when _age > 1.7f && _serve != BallAction.Pop => Turn.Solo,
        _ => Turn.Idle
    };

    internal void Continue(Turn activity)
    {
        if (activity == Turn.Solo) Circle();
        else if (activity == Turn.Explore) Explore();
        else StopPlay();
    }

    internal void Invite()
    {
        StartRally(BallAction.RollToLeaf, true);
        _face.React("Smile");
    }

    public override void _Ready() => SetPhysicsProcess(false);

    internal void Bind(BallBody ball, PointerRouter pointer, FeedingView? food, MeadowAudio sound)
    {
        _ball = ball;
        _pointer = pointer;
        _food = food;
        _sound = sound;
        _motion = GetNode<LeafMotion>("../Motion");
        _gaze = GetNode<LeafGaze>("../Gaze");
        _face = GetNode<LeafFace>("../Face");
        _travel = GetNode<LeafTravel>("../Travel");
        _touch = GetNode<TouchZones>("../Touch");
        Node3D Part(string name) => (Node3D)GetParent().FindChild(name, true, false);
        _head = Part("Head");
        _nose = Part("Nose");
        _left = Part("PawL");
        _right = Part("PawR");
        if (_pose == null)
        {
            _pose = new BallPose();
            Part("Skeleton3D").AddChild(_pose);
        }
        _pointer.Pressed += Press;
        _ball.Resolved += Release;
        ProcessPhysicsPriority = 1;
        SetPhysicsProcess(false);
    }

    public override void _ExitTree() => Unbind();

    internal void Unbind()
    {
        if (_pointer == null) return;
        StopPlay();
        _pointer.Pressed -= Press;
        _ball.Resolved -= Release;
        _pointer = null!;
        _ball = null!;
        _food = null;
    }

    internal bool CanObserve => _phase is Phase.Idle or Phase.Around or Phase.Peek
        or Phase.Explore || (_phase == Phase.Celebrate && Occupation == Turn.Solo);

    private void Press(ulong id)
    {
        if (_pointer.CapturingVisitor) return;
        StopPlay();
        if (id == _ball.GetInstanceId())
            Enter(Phase.Watch);
    }

    private void Release(BallAction action, Vector2 point, Vector2 speed)
    {
        StopPlay();
        if (action is BallAction.RollToLeaf or BallAction.Throw or BallAction.Pop)
            StartRally(action, false);
    }

    private void StartRally(BallAction action, bool inviting)
    {
        _serve = action;
        _inviting = inviting;
        _wait = inviting ? (float)GD.RandRange(5.5, 6.1) : 3;
        _flew = false;
        _timeout = 16;
        Enter(Phase.Rally);
    }

    private void Enter(Phase phase, string clip = "", bool start = true)
    {
        _phase = phase;
        _age = _nextRoute = 0;
        _clip = clip;
        SetPhysicsProcess(phase != Phase.Idle);
        if (start && clip.Length > 0)
            _motion.PlayReaction(clip);
    }

    internal void StopPlay()
    {
        if (_phase == Phase.Idle) return;
        if (_travel.Playing) _travel.Stop();
        _contact.Contact(true, false);
        _pose.Release();
        _gaze.BallTarget = null;
        _travel.WatchPoint(null);
        _motion.EndPlay();
        Enter(Phase.Idle);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_pointer.WideView || _food?.Serving == true || _pointer.Selected.Kind != TargetKind.None)
        {
            StopPlay();
            return;
        }

        // Keep the new serve live while finishing one swallow or righting the body.
        // Another press cancels this rally immediately through Press().
        if (_food?.Finishing == true || _touch.Roll > 0) return;

        float dt = (float)delta;
        _age += dt;
        if (_phase is Phase.Rally or Phase.Chase or Phase.WindUp && (_timeout -= dt) <= 0)
        {
            StopPlay();
            return;
        }
        if (_phase != Phase.Explore)
        {
            _gaze.BallTarget = _ball.GlobalPosition;
            _travel.WatchPoint(_ball.GlobalPosition);
        }
        if (_ball.IsHeld) return;

        switch (_phase)
        {
            case Phase.Rally:
            case Phase.Chase: Rally(); break;
            case Phase.WindUp:
                _pose.Reach(_clip, _ball.GlobalPosition, Mathf.SmoothStep(0, _beat * 0.9f, _age));
                if (_age >= _beat) Strike();
                break;
            case Phase.Wait:
                FollowThrough();
                break;
            case Phase.Around:
                if (!_travel.Playing || _age > 9) Peek();
                break;
            case Phase.Peek:
                if (_age >= 2.1f) Enter(Phase.Climb, "BallClimb");
                break;
            case Phase.Climb:
                float grip = Mathf.SmoothStep(0.1f, 0.92f, _age) * (1 - Mathf.SmoothStep(1.05f, 1.78f, _age));
                _pose.Reach(_clip, _ball.GlobalPosition, grip);
                if (_age >= 2.2f)
                {
                    _timeout = 2;
                    Prepare("BallPop", 14);
                }
                break;
            case Phase.Celebrate:
                FollowThrough();
                if (_age > 1.7f && _serve == BallAction.Pop) StopPlay();
                break;
            case Phase.Explore:
                if (!_travel.Playing || _age > 5) StopPlay();
                break;
        }
    }

    private void Rally()
    {
        var velocity = _ball.Velocity * Flat;
        bool flying = _ball.GlobalPosition.Y > _ball.Radius + 0.13f || _ball.Velocity.Y > 0.8f;
        bool approaching = Offset.Dot(velocity) < 0;
        var response = BallResponse.Choose(_ball.IsHeld, flying, approaching, velocity.Length());
        if (response == BallReaction.LookUp)
        {
            _flew = true;
            if (_travel.Playing) _travel.Stop();
            return;
        }
        if (_flew)
        {
            _flew = false;
            if (Offset.Length() < 2.2f) _face.React("Smile");
        }
        if (_serve == BallAction.Pop)
        {
            if (_ball.Settled)
            {
                _face.React("Smile");
                ReportPlay();
                Enter(Phase.Celebrate, "BallCheer");
            }
            return;
        }

        bool fast = response == BallReaction.Return && _serve == BallAction.Throw;
        var predicted = Offset + velocity * (fast ? 0.2f : 0.4f);
        bool inRange = _ball.Settled ? Offset.Length() < 1.20f :
            predicted.Length() < 1.48f && Offset.Length() < 2.1f;
        bool ready = fast || velocity.Length() < 1.35f;
        if (ready && (approaching || _ball.Settled) && inRange && Facing(0.05f))
        {
            if (fast)
                Prepare(_returns++ % 2 == 0 ? "BallHead" : "BallPaws", 6);
            else
                Prepare("BallNose", 12);
            return;
        }
        if (response == BallReaction.Chase || _ball.Settled)
            Chase();
    }

    private bool Facing(float minimum)
    {
        var axis = (_nose.GlobalPosition - _head.GlobalPosition) * Flat;
        return axis.Normalized().Dot(Offset.Normalized()) > minimum;
    }

    private void Chase()
    {
        if (_phase != Phase.Chase) Enter(Phase.Chase);
        if (_age < _nextRoute) return;
        _nextRoute = _age + 0.45f;
        if (!_travel.Playing || !_ball.Settled)
            _travel.GoTo(_ball.GlobalPosition - Offset.Normalized() * 1.15f, LeafTravel.RouteKind.Ball);
    }

    private void Prepare(string clip, int frame)
    {
        if (_travel.Playing) _travel.Stop();
        _face.React(clip is "BallHead" or "BallPaws" ? "Surprise" : "Smile");
        _contact.Arm();
        _beat = frame / 30f;
        Enter(Phase.WindUp, clip);
    }

    private void ReportPlay()
    {
        if (!_inviting)
        {
            var stage=_pointer.GetParent<WorldStage>();
            stage.ReportResult?.Invoke(null,(BallId)(stage.Active.Ball?.Style ?? 0),FavoriteActivity.Ball);
        }
    }

    private void Strike()
    {
        var away = (_ball.GlobalPosition - _head.GlobalPosition) * Flat;
        var point = _ball.GlobalPosition;
        bool reachable = _clip switch
        {
            "BallHead" => _head.GlobalPosition.DistanceTo(point) <= 1.0f,
            "BallNose" => _nose.GlobalPosition.DistanceTo(point) <= 0.55f,
            _ => Mathf.Min(_left.GlobalPosition.DistanceTo(point), _right.GlobalPosition.DistanceTo(point)) < 0.60f
        };
        reachable &= Offset.Length() <= 1.58f && point.Y < 1.42f && Facing(0.1f);
        if (!_contact.Contact(_ball.IsHeld, reachable))
        {
            _pose.Release();
            Enter(Phase.Chase);
            return;
        }

        bool pop = _clip == "BallPop";
        var direction = away.Normalized();
        var side = _ball.GlobalPosition.X > 0 ? Vector3.Left : Vector3.Right;
        var roll = (direction + side * 1.58f + Vector3.Back * 0.12f).Normalized();
        if (_inviting && !pop)
            roll = (Vector3.Back + side * 0.62f).Normalized();
        var velocity = _clip switch
        {
            "BallPop" => direction * 0.75f + Vector3.Up * 3.8f,
            "BallNose" => roll * 2.35f,
            _ => roll * 3.05f + Vector3.Up * 1.65f
        };
        _strikePoint = point;
        _ball.Apply(BallAction.Throw, velocity);
        _sound.PlayAt("impact", point);
        Hits++;
        if (!pop) ReportPlay();
        _face.React("Smile");
        Enter(pop ? Phase.Celebrate : Phase.Wait, _clip, false);
    }

    private void FollowThrough()
    {
        if (_clip == "BallCheer") return;
        if (_age < 0.24f)
        {
            _pose.Reach(_clip, _strikePoint, 1 - Mathf.SmoothStep(0, 0.24f, _age));
            return;
        }
        _pose.Release();
        if (_age >= 0.62f)
        {
            _clip = "BallCheer";
            _face.React("Smile");
            _motion.PlayReaction(_clip);
        }
    }

    private void Circle()
    {
        var behind = _ball.GlobalPosition + Vector3.Forward * 1.16f;
        _travel.GoTo(behind, LeafTravel.RouteKind.Ball);
        Enter(Phase.Around);
    }

    private void Peek()
    {
        if (_travel.Playing) _travel.Stop();
        if (Offset.Length() > 1.6f)
        {
            Explore();
            return;
        }
        _face.React("Smile");
        Enter(Phase.Peek, "BallPeek");
    }

    private void Explore()
    {
        _gaze.BallTarget = null;
        _travel.WatchPoint(null);
        var side = _travel.Front.X > 0 ? Vector3.Left : Vector3.Right;
        _travel.GoTo(_travel.Front + side * 1.3f + Vector3.Forward * 0.45f, LeafTravel.RouteKind.Ball);
        Enter(Phase.Explore);
    }
}
