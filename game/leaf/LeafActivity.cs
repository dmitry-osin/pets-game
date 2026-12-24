using Godot;
using Pets.Rules;

namespace Pets;

public partial class LeafActivity : Node
{
    private const float QuietSeconds = 5.5f;
    private const int AfterPlay = 3;
    private PointerRouter _pointer = null!;
    private Visitors? _visitors;
    private FeedingView? _food;
    private LeafBall _play = null!;
    private LeafTravel _travel = null!;
    private TouchZones _touch = null!;
    private LeafGaze _gaze = null!;
    private LeafFace _face = null!;
    private LeafMotion _motion = null!;
    private CupView? _cup;
    private BasketView? _basket;
    private FruitView? _harvest;
    private PondLife? _pond;
    private Activity _current, _last;
    private float _age, _duration, _delay;
    private int _step;
    private bool _inExchange;
    private bool _animating;
    private bool _restFirst, _sniffFirst;
    private readonly RestPose _rest = new();
    internal Energy Energy { get; set; } = new();
    internal bool Quiet => _travel.Resting && !_play.ActivePlay && !_gaze.AttendingPointer && _touch.Roll == 0 &&
        _current is Activity.Idle or Activity.Survey or Activity.Sniff or Activity.Rest or Activity.Water or Activity.Apple;

    internal bool Considering { get; set; }

    internal void Request(Activity wish)
    {
        if (!Quiet) return;
        if (wish==Activity.Invite) _face.Voice.PlayCue("invite");
        if (wish is Activity.Apple or Activity.Water or Activity.Belly) Start(wish);
    }

    internal void EndRequest()
    {
        if (_current is Activity.Apple or Activity.Water) Interrupt(0);
    }

    internal Occupation CurrentOccupation
    {
        get
        {
            if (_touch.StrokeResponse == Response.Tickle) return Occupation.Tickle;
            if (_touch.StrokeResponse is Response.Nuzzle or Response.Stretch) return Occupation.Pet;
            if (_play.ActivePlay) return Occupation.Ball;
            if (_travel.Walking && !_travel.Wandering && !_travel.Playing) return Occupation.Move;
            if (_pond?.WatchingFish == true) return Occupation.Watch;
            return _current == Activity.Rest ? Occupation.Rest : Occupation.Normal;
        }
    }

    internal Activity Wish => _current switch
    {
        Activity.Invite when _play.Offering => Activity.Invite,
        Activity.Belly when _touch.Roll > 0.8f => Activity.Belly,
        Activity.Apple or Activity.Water or Activity.Rest => _current,
        _ => Activity.Idle
    };

    public string Current => _current.ToString();

    public override void _Ready() => SetPhysicsProcess(false);

    internal void Bind(PointerRouter pointer, FeedingView? food, Visitors? visitors)
    {
        _visitors = visitors;
        _pointer = pointer;
        _food = food;
        _play = GetNode<LeafBall>("../BallPlay");
        _travel = GetNode<LeafTravel>("../Travel");
        _touch = GetNode<TouchZones>("../Touch");
        _gaze = GetNode<LeafGaze>("../Gaze");
        _face = GetNode<LeafFace>("../Face");
        _motion = GetNode<LeafMotion>("../Motion");
        _cup = food?.Cup;
        _basket = food?.Basket;
        _delay = QuietSeconds;
        _pointer.Pressed += Interrupt;
        ProcessPhysicsPriority = 2;
        SetPhysicsProcess(true);
    }

    public override void _ExitTree() => Unbind();

    internal void Unbind()
    {
        if (_pointer == null) return;
        _pointer.Pressed -= Interrupt;
        Interrupt(0);
        _pointer = null!;
        _visitors = null;
        _food = null;
        _cup = null;
        _basket = null;
        SetPhysicsProcess(false);
    }

    private void Interrupt(ulong id)
    {
        if (id != 0 && _pointer.CapturingVisitor) return;
        if (_travel.Wandering) _travel.Stop();
        if (_current == Activity.Belly && id != GetParent().GetInstanceId())
            _touch.EndOffer();
        _gaze.Curiosity = Vector2.Zero;
        EndRest();
        StopPond();
        _harvest = null;
        _inExchange = _animating = false;
        _current = _last = Activity.Idle;
        _step = 0;
        _delay = QuietSeconds;
    }

    private ActivityContext Context() => new(
        Available: _pointer.WideView && !_pointer.WatchingFirefly && (_travel.Resting || _travel.Wandering || _travel.Playing),
        Direct: (_pointer.CapturedId != 0 && !_pointer.CapturingVisitor && !_pointer.PageOwner) ||
            _touch.Stroking || _food?.Serving == true,
        Finishing: _food?.Finishing == true,
        Selected: _pointer.Selected.Kind != TargetKind.None,
        BallFree: _travel.BallSettled,
        Last: _last);

    private void EndRest()
    {
        if (_current != Activity.Rest) return;
        _motion.EndRest();
        _rest.Clear(_face);
    }

    internal void ObservePond(PondLife pond)
    {
        if (!_travel.Resting || !_pointer.WideView || _touch.Roll>0 || _pointer.Selected.Kind!=TargetKind.None)
        {
            pond.StopWatching();
            return;
        }
        EndRest();
        _pond = pond;
        _current = Activity.Observe;
    }

    private void StopPond()
    {
        if (_pond==null) return;
        _pond.StopWatching();
        _pond = null;
        _gaze.FrogRise = null;
        _gaze.GardenTarget = null;
        _travel.WatchPoint(null);
        _current = Activity.Idle;
        _delay = QuietSeconds;
    }

    internal void ObserveFruit(FruitView fruit)
    {
        if (_basket==null || !_travel.Resting || _touch.Roll>0 || _basket.Choosing) return;
        _harvest = fruit;
        Start(Activity.Observe);
    }

    private void PlayWithFruit(FruitView fruit, float dt)
    {
        if (!IsInstanceValid(fruit) || !fruit.IsInsideTree())
        {
            Interrupt(0);
            return;
        }
        var point = fruit.GlobalPosition;
        _gaze.Curiosity = _gaze.Track(point);
        if (fruit.Flight!=null) return;
        var direction = ((point-_travel.Front) with { Y=0 }).Normalized();
        if (_current==Activity.Observe)
        {
            _current = Activity.Explore;
            var target = (point with { Y=0 })-direction*.55f;
            _travel.GoTo(target,LeafTravel.RouteKind.Wander);
            return;
        }
        if (_travel.Wandering) return;
        if (((point-_gaze.Nose) with { Y=0 }).Length()>.82f)
        {
            Interrupt(0);
            return;
        }
        if (_current==Activity.Explore)
        {
            _current = Activity.Sniff;
            _face.React("Sniff");
            _face.Voice.PlayCue("snuffle");
        }
        _age += dt;
        if (_age<.57f) return;
        _basket!.Nudge(fruit,direction);
        _harvest = null;
        Start(Activity.Survey);
    }

    internal void ObserveVisitor()
    {
        if (!_play.CanObserve || _touch.Roll > 0 || _visitors?.TryFocus(out _) != true)
            return;

        var choice = ActivityChoice.Next(Context() with { Event = true, Wish = Wish });
        if (choice != Activity.Observe) return;
        _play.StopPlay();
        _inExchange = false;
        if (_travel.Wandering) _travel.Stop();
        Start(choice);
        _duration = 2.24f;
    }

    public override void _PhysicsProcess(double delta)
    {
        var c = Context();
        if (_current == Activity.Rest && _gaze.AttendingPointer) Interrupt(0);
        if (_pond!=null)
        {
            if (!_pond.Watching || !c.Available || c.Selected) StopPond();
            else
            {
                _gaze.GardenTarget = _pond.EyeTarget;
                _gaze.FrogRise = _pond.FrogRise;
                _travel.WatchPoint(_pond.Target);
                return;
            }
        }
        if (_play.Occupation != Activity.Idle)
        {
            _inExchange = true;
            if (_play.Completed != Activity.Idle)
                _play.Continue(ActivityChoice.Next(c with { Last = _play.Completed }));
            _current = _play.Occupation;
            return;
        }
        if (_inExchange)
        {
            _inExchange = false;
            _last = _current == Activity.Explore ? Activity.Explore : Activity.Idle;
            _current = Activity.Idle;
            _delay = 2.5f;
            // A child-led rally also earns a break before the next invitation.
            if (_last == Activity.Explore) _step = AfterPlay;
        }

        if (!c.Available || c.Direct || c.Finishing || c.Selected)
        {
            if (_animating) Interrupt(0);
            _current = ActivityChoice.Next(c);
            _delay = QuietSeconds;
            return;
        }

        float dt = (float)delta;
        if (_animating)
        {
            if (_harvest is { } fruit) PlayWithFruit(fruit,dt);
            else Animate(dt);
            return;
        }

        _current = Activity.Idle;
        if (Considering || _touch.Roll > 0 || _gaze.AttendingPointer || (_delay -= dt) > 0) return;
        Start(ActivityChoice.Next(Offer(c)));
    }

    private ActivityContext Offer(ActivityContext c)
    {
        if (_rest.Due(Energy.Band, c.Last))
            return c with { Wish = Activity.Rest };
        // Alternate quiet and active turns, varying which comes first in each pair.
        if (_step == 0)
        {
            _sniffFirst = GD.Randf() < 0.5f;
            _restFirst = GD.Randf() < 0.5f;
        }
        int turn = _step;
        _step = (_step + 1) % 8;
        return turn switch
        {
            0 or 4 => c with { Suggestion = (turn == 0) == _sniffFirst ? Activity.Sniff : Activity.Survey },
            1 or 5 => c with { Wish = c.Last != Activity.Rest && (turn == 1) == _restFirst ? Activity.Rest : Activity.Belly },
            2 => c with { Invite = true },
            6 => c with { Suggestion = Activity.Explore },
            _ => c
        };
    }

    private void Start(Activity next)
    {
        EndRest();
        _animating = next != Activity.Invite;
        _current = next;
        _age = 0;
        _duration = (float)GD.RandRange(1.9, 2.7);
        switch (next)
        {
            case Activity.Invite:
                _play.Invite();
                _face.Voice.PlayCue("invite");
                break;
            case Activity.Explore:
                var start = _travel.Front;
                var point = new Vector3(start.X > 0 ? -1 : 1, 0, (float)GD.RandRange(-1.5, 1.5));
                _travel.GoTo(start.MoveToward(point, 1.9f), LeafTravel.RouteKind.Wander);
                break;
            case Activity.Rest:
                _duration = _rest.Begin(Energy.Band, _motion, _duration);
                _face.Voice.PlayCue("snuffle");
                break;
            case Activity.Belly:
                _duration += 3.6f;
                _touch.OfferBelly(_duration - 0.8f);
                break;
            case Activity.Water:
            case Activity.Apple:
                _face.Voice.PlayCue("question");
                _duration = 5.1f;
                _face.React("Smile");
                break;
            default:
                _face.React("Smile");
                break;
        }
    }

    private void Animate(float dt)
    {
        if (_current == Activity.Explore && _travel.Wandering) return;
        if (_current == Activity.Sniff && _age < 0.56f && _age + dt >= 0.56f)
            _face.React("Sniff");
        Vector3 point = default;
        if (_current == Activity.Observe && _visitors?.TryFocus(out point) != true)
        {
            Interrupt(0);
            return;
        }
        _age += dt;
        float t = Mathf.Clamp(_age / _duration, 0, 1);
        float weight = Mathf.SmoothStep(0, 0.24f, t) * (1 - Mathf.SmoothStep(0.74f, 1, t));
        if (_current == Activity.Rest) _rest.Animate(_face, _age, weight);
        _gaze.Curiosity = weight * (_current switch
        {
            Activity.Observe => _gaze.Track(point),
            Activity.Sniff => new Vector2(0.16f, -0.91f),
            Activity.Apple when _basket?.ApplePosition is Vector3 fruit => _gaze.Track(fruit),
            Activity.Water when _cup is { Visible: true } => _gaze.Track(_cup.Model.GlobalPosition),
            Activity.Survey or Activity.Explore => new Vector2(0.66f * Mathf.Sin(Mathf.Tau * t), 0.23f),
            _ => Vector2.Zero
        });
        if (t < 1) return;
        _animating = false;
        _last = _current;
        _current = Activity.Idle;
        _delay = (float)GD.RandRange(0.7, 1.6);
    }
}
