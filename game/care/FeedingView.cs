using Godot;
using Pets.Rules;

namespace Pets;

public partial class FeedingView : MeshInstance3D
{
    private const float FirstBite = 1.06f;
    private const float NextBite = 0.53f;
    private const float ChewTime = 0.94f;
    private MeadowAudio _sound = null!;

    private Feeding _meal => _world.Meal;
    private readonly ImmediateMesh _hearts = new();
    private MeadowCamera _camera = null!;
    internal CupView Cup { get; private set; } = null!;
    internal CupView? BedCup { get; private set; }
    internal CupView ActiveCup => BedCup is { Choosing:true } bedside ? bedside : Cup;
    private CupView _cup => ActiveCup;
    private BasketView _basket = null!;
    private LeafFace _face = null!;
    private LeafGaze _gaze = null!;
    private LeafTravel _travel = null!;
    private TouchZones _touch = null!;
    private Node3D _mouth = null!, _nose = null!, _head = null!;
    private WorldStage _world = null!;
    private Serving _portion;
    private Flavor? _afterSwallow;
    private Vector3 _start;
    private Vector2 _grip;
    private float _time, _duration, _heartsAge = 1, _lickAge = 1;
    private bool _sniffed, _last, _first;

    private bool Drinking => _portion.Kind == ServingKind.Sip;
    private float _tilt;
    private float _exhale = 1;
    internal event System.Action<Serving, Intent, FruitKind?, int>? PortionTaken;
    internal System.Guid Interaction { get; private set; }
    internal BasketView Basket => _basket;
    internal bool Serving => _basket.Serving || _cup.Serving;
    internal bool Finishing => _meal.Chewing || _lickAge < 0.48f || _exhale < 1;
    internal bool Busy => Serving || _cup.Choosing || _meal.Chewing || _lickAge < 0.48f;

    public override void _Ready()
    {
        Mesh = _hearts;
        _world = GetParent<LocationView>().Stage;
        _sound = _world.Audio;
        _camera = _world.Camera;
        Cup = GetNode<CupView>("../Cup");
        BedCup = GetNodeOrNull<CupView>("../BedCup");
        _basket = GetNode<BasketView>("../Basket");
        var pet = _world.Pet;
        _face = pet.GetNode<LeafFace>("Face");
        _gaze = pet.GetNode<LeafGaze>("Gaze");
        _travel = pet.GetNode<LeafTravel>("Travel");
        _touch = pet.GetNode<TouchZones>("Touch");
        _mouth = (Node3D)pet.FindChild("Mouth", true, false);
        _nose = (Node3D)pet.FindChild("Nose", true, false);
        _head = (Node3D)pet.FindChild("Head", true, false);
    }

    internal bool NearMouth(Vector2 screen)
    {
        float depth = -_camera.ToLocal(_mouth.GlobalPosition).Z;
        var point = _camera.ProjectPosition(screen, depth);
        // A still pointer should not lose the treat when the head turns.
        if (Serving && (_basket.Dragging || _cup.Dragging) && screen.DistanceTo(_grip) <
            GetViewport().GetVisibleRect().Size.Y * 0.037f)
            return true;
        return point.DistanceTo(_mouth.GlobalPosition) < (Serving ? 0.62f : 0.38f);
    }

    internal void Offer()
    {
        if (Serving || (_cup.Choosing && !_cup.Available))
            return;
        _grip = _camera.UnprojectPosition(Treat.GlobalPosition);
        _travel.FaceTreat(true);
        if (_cup.Choosing)
            _cup.Serve();
        else
            _basket.Serve();
        Interaction = _world.Pointer.Interaction;
        _meal.Offer(_cup.Choosing ? _cup.Target : _basket.Selected);
        _first = true;
        StopLicking();
        if (!_meal.Chewing)
            Begin();
    }

    private Node3D Treat => _cup.Choosing ? _cup.Model : _basket.Chosen;

    private void Begin()
    {
        _portion = _meal.BeginPortion(_world.Session, _cup.Serving ? ServingKind.Sip : ServingKind.Bite);
        _duration = Drinking ? (_first ? 0.96f : 0.45f) : (_first ? FirstBite : NextBite);
        _start = Treat.GlobalPosition;
        _sniffed = false;
        _time = 0;
    }

    internal void Withdraw()
    {
        _gaze.FruitAim = null;
        if (!Serving)
            return;
        _meal.Withdraw();
        var beside = _mouth.GlobalPosition + Vector3.Back * 0.67f;
        if (_cup.Serving)
        {
            if (_cup.Available)
                _cup.StopServing(beside);
            else
                _cup.FinishDrink();
        }
        else
            _basket.StopServing(beside);
        _gaze.DrinkLift = _face.Sip = 0;
        _travel.FaceTreat(false);
        _gaze.Reach = _face.Nibble = 0;
    }

    internal void BeforeLift()
    {
        Withdraw();
        if (_meal.Chewing)
            Swallow();
        StopLicking();
    }

    private void StopLicking()
    {
        _exhale = 1;
        _face.Sip = _face.Lick = 0;
        _gaze.Shake = 0;
        _lickAge = 1;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Drinking && (_meal.Chewing || _cup.Serving))
            Drink(dt);
        else if (_meal.Chewing)
            Chew(dt);
        else if (_basket.Serving)
            Approach(dt);

        FollowTreat();
        if (_lickAge < 0.48f)
        {
            _lickAge += dt;
            _face.Lick = Mathf.SmoothStep(0, 0.14f, _lickAge) * (1 - Mathf.SmoothStep(0.19f, 0.46f, _lickAge));
        }
        if (_exhale < 1)
        {
            _exhale = Mathf.Min(1, _exhale + dt * 1.9f);
            float breath = Mathf.Sin(_exhale * Mathf.Pi);
            _face.Sip = 0.89f * breath;
            _gaze.Shake = _cup.Shaking ? 0.096f * breath * Mathf.Sin(_exhale * Mathf.Tau * 2) : 0;
        }
        DrawHearts(dt);
    }

    private void FollowTreat()
    {
        if (_cup.LookingInside && !_basket.Choosing)
        {
            _gaze.FruitAim = new Vector2(.27f, -.82f);
            return;
        }
        if (!_basket.Choosing && !_cup.Choosing && !Serving)
        {
            _gaze.FruitAim = null;
            return;
        }
        var offset = _camera.UnprojectPosition(Treat.GlobalPosition)
            - _camera.UnprojectPosition(_nose.GlobalPosition);
        float side = _camera.GlobalBasis.X.Dot(_nose.GlobalBasis.X.Normalized());
        float scale = Mathf.Max(1, GetViewport().GetVisibleRect().Size.Y * 0.12f);
        _gaze.FruitAim = (new Vector2(side * offset.X, -offset.Y) / scale).LimitLength();
    }

    // Follow the animated socket, not the static head origin. Keep the fruit
    // slightly below the nose so the reaction is visible from the meadow.
    private Vector3 Socket(float away)
    {
        var basis = _mouth.GlobalBasis;
        var bite = basis.Z * 0.145f - basis.Y * 0.09f - basis.X * 0.113f;
        var retreat = basis.Z * 0.18f - basis.Y * 0.14f - basis.X * 0.16f;
        return _mouth.GlobalPosition + bite + retreat * away;
    }

    private void Approach(float dt)
    {
        if (!_touch.ReadyToWalk())
            return;
        _time += dt;
        float t = Mathf.Min(1, _time / _duration);
        float reach = Mathf.SmoothStep(0.73f, 0.98f, t);
        _gaze.Reach = Mathf.SmoothStep(0, 0.58f, t);
        if (_first && t >= 0.32f && !_sniffed)
        {
            _sniffed = true;
            _face.React("Sniff");
        }
        _face.Nibble = Mathf.SmoothStep(0.52f, 0.81f, t) * (1 - Mathf.SmoothStep(0.91f, 1, t));
        var target = Socket(1 - reach);
        var position = _start.Lerp(target, Mathf.SmoothStep(0, 0.50f, t));
        _basket.Chosen.GlobalPosition = position;
        if (t >= .37f) _basket.Peel();
        var fruit = _basket.Chosen;
        var kind = fruit.Kind;
        int before = fruit.Remaining;
        if (t < 1 || !TakePortion(kind,before)) return;
        var reaction = Taste.AtBite(kind, before, _world.FavoriteFood);
        bool tiny = FruitCatalog.Get(kind).Bites == 1;
        if (tiny) _afterSwallow = reaction.Taste;
        else if (reaction.Taste is { } flavor) _face.Taste(flavor);
        _sound.PlayAt(tiny ? "chew" : "crunch", _mouth.GlobalPosition);
        if (_last)
        {
            _meal.Withdraw();
            _travel.FaceTreat(false);
        }
        // Favorite food still earns hearts on a renewed offer, without replaying the taste.
        if (reaction.Hearts || ((_first || _last) && kind == _world.FavoriteFood))
        {
            _heartsAge = 0;
            _face.Voice.PlayCue("apple");
        }
        _first = false;
        _time = 0;
        _face.Chew = 1;
    }

    private void Drink(float dt)
    {
        if (_meal.Chewing)
        {
            FinishSip(dt);
            return;
        }
        if (!_touch.ReadyToWalk())
            return;
        _time += dt;
        float t = Mathf.Min(1, _time / _duration);
        float approach = _first ? t : 1;
        float reach = Mathf.SmoothStep(0.58f, 0.98f, t);
        _gaze.Reach = _gaze.DrinkLift = Mathf.SmoothStep(0, 0.76f, approach);
        _face.Sip = reach;
        _tilt = 0.23f + 0.82f * (1 - (float)_cup.Level);
        _cup.Hold(_mouth, _start, approach, _tilt * reach);
        if (t < 1 || !TakePortion()) return;
        _sound.PlayAt("sip", _mouth.GlobalPosition);
        _first = false;
        _time = 0;
    }

    private bool TakePortion(FruitKind? kind = null,int before = 0)
    {
        if (_world.Session != _portion.Session || _world.Active.Food != this ||
            !_meal.Contact(_portion.Token)) return false;

        // Capture runs synchronously. Publish only after the remaining amount has changed.
        bool dragged = Drinking ? _cup.Dragging : _basket.Dragging;
        _last = Drinking ? _cup.Sip() : _basket.Bite(_meal.Item) == 0;
        PortionTaken?.Invoke(_portion, dragged ? Intent.Drag : Intent.Click,kind,before);
        return true;
    }

    private void FinishSip(float dt)
    {
        bool held = _cup.Serving && !_first;
        _time += dt * (held ? 1 : 3.5f);
        float t = Mathf.Min(1, _time / 0.63f);
        float pulse = Mathf.Sin(t * Mathf.Pi);
        _face.Puff = 0.49f * pulse;
        if (held)
        {
            _gaze.DrinkLift = 1 + 0.26f * pulse;
            _face.Sip = 1 - Mathf.SmoothStep(0.36f, 0.91f, t);
            _cup.Hold(_mouth, _start, 1, _tilt * (1 - Mathf.SmoothStep(0.29f, 1, t)));
        }
        if (t < 1)
            return;
        if (held && _last)
        {
            _cup.FinishDrink();
            _exhale = 0;
            _face.Voice.PlayCue("exhale");
            _face.React("Blink");
            _meal.Withdraw();
            _travel.FaceTreat(false);
        }
        Swallow();
    }

    private void Chew(float dt)
    {
        bool continuing = _basket.Serving && !_first;
        float previous = _time;
        _time += dt * (continuing || _last ? 1 : 3.5f);
        float t = Mathf.Min(1, _time / ChewTime);
        if (t < 1 && (int)(3 * t) != (int)(3 * previous / ChewTime))
            _sound.PlayAt("chew", _mouth.GlobalPosition);
        float pulse = Mathf.Pow(Mathf.Cos(t * Mathf.Pi * 3), 2);
        float swallow = 1 - Mathf.SmoothStep(0.71f, 1, t);
        _face.Chew = (0.50f + 0.50f * pulse) * swallow;
        _face.Puff = Mathf.SmoothStep(0, 0.13f, t) * (0.79f + 0.21f * pulse) * swallow;
        _gaze.Reach = 1 - Mathf.SmoothStep(0, 0.38f, t);
        if (continuing)
        {
            float away = Mathf.SmoothStep(0, 0.31f, t);
            _basket.Chosen.GlobalPosition = Socket(away);
        }
        if (t >= 1)
            Swallow();
    }

    private void Swallow()
    {
        _meal.Finish(_portion.Token);
        _face.Puff = _face.Chew = _gaze.Reach = 0;
        _gaze.DrinkLift = _face.Sip = 0;
        if (_afterSwallow is { } flavor)
        {
            _afterSwallow = null;
            _face.Taste(flavor);
        }
        else
        {
            if (_last && !Drinking && !Serving) _lickAge = 0;
            _face.React("Smile");
        }
        if (Serving)
            Begin();
    }

    private void DrawHearts(float dt)
    {
        if (_hearts.GetSurfaceCount() > 0)
            _hearts.ClearSurfaces();
        if (_heartsAge >= 1)
            return;
        _heartsAge += dt;
        _hearts.SurfaceBegin(Godot.Mesh.PrimitiveType.Triangles);
        var basis = _camera.GlobalBasis;
        var origin = ToLocal(_head.GlobalPosition) + basis.Z * 0.48f;
        for (int i = 0; i < 5; i++)
        {
            float t = Mathf.Clamp((_heartsAge - i * 0.045f) / 0.83f, 0, 1);
            float x = (i % 2 == 0 ? -1 : 1) * (0.48f + 0.24f * t + 0.108f * (i % 3));
            float y = 0.22f + 0.67f * t + 0.14f * (i % 3);
            var center = origin + basis.X * x + basis.Y * y;
            float size = (0.124f - 0.011f * i) * Mathf.Sin(Mathf.Pi * t);
            var color = new Color(i switch { 1 => 0xff3686ffu, 2 => 0xffac20ffu, 3 => 0xb569ffffu, _ => 0xff3852ffu });
            Heart(center, basis, size * 1.18f, new Color(0xfff9dfff));
            Heart(center + basis.Z * 0.005f, basis, size, color);
        }
        _hearts.SurfaceEnd();
    }

    private void Heart(Vector3 center, Basis basis, float size, Color color)
    {
        _hearts.SurfaceSetColor(color);
        var previous = center + basis.Y * (size * 0.3125f);
        for (int i = 1; i <= 32; i++)
        {
            float a = i * Mathf.Tau / 32;
            float s = Mathf.Sin(a);
            float y = (13 * Mathf.Cos(a) - 5 * Mathf.Cos(2 * a) - 2 * Mathf.Cos(3 * a) - Mathf.Cos(4 * a)) / 16;
            var next = center + (basis.X * (s * s * s) + basis.Y * y) * size;
            _hearts.SurfaceAddVertex(center);
            _hearts.SurfaceAddVertex(previous);
            _hearts.SurfaceAddVertex(next);
            previous = next;
        }
    }
}
