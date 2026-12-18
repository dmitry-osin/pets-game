using Godot;
using Pets.Rules;

namespace Pets;

public partial class FeedingView : MeshInstance3D
{
    private const float FirstBite = 1.06f;
    private const float NextBite = 0.53f;
    private const float ChewTime = 0.94f;

    private readonly Feeding _meal = new();
    private readonly ImmediateMesh _hearts = new();
    private MeadowCamera _camera = null!;
    private BasketView _basket = null!;
    private LeafFace _face = null!;
    private LeafGaze _gaze = null!;
    private LeafTravel _travel = null!;
    private TouchZones _touch = null!;
    private Node3D _mouth = null!, _nose = null!, _head = null!;
    private long _token;
    private Vector3 _start;
    private Vector2 _grip;
    private float _time, _duration, _heartsAge = 1, _lickAge = 1;
    private bool _sniffed, _last, _first;

    internal bool Busy => _basket.Serving || _meal.Chewing || _lickAge < 0.48f;

    public override void _Ready()
    {
        Mesh = _hearts;
        _camera = GetNode<MeadowCamera>("../Camera");
        _basket = GetNode<BasketView>("../Basket");
        var pet = GetNode("../Target");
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
        // A still pointer should not lose the apple when the head turns.
        if (_basket.Serving && _basket.Dragging && screen.DistanceTo(_grip) <
            GetViewport().GetVisibleRect().Size.Y * 0.037f)
            return true;
        return point.DistanceTo(_mouth.GlobalPosition) < (_basket.Serving ? 0.62f : 0.38f);
    }

    internal void Offer()
    {
        if (_basket.Serving)
            return;
        _grip = _camera.UnprojectPosition(_basket.Chosen.GlobalPosition);
        _travel.FaceTreat(true);
        _basket.Serve();
        _meal.Offer(_basket.Selected);
        _first = true;
        StopLicking();
        if (!_meal.Chewing)
            Begin();
    }

    private void Begin()
    {
        _token = _meal.BeginPortion();
        _duration = _first ? FirstBite : NextBite;
        _start = _basket.Chosen.GlobalPosition;
        _sniffed = false;
        _time = 0;
    }

    internal void Withdraw()
    {
        if (!_basket.Serving)
            return;
        _meal.Withdraw();
        var beside = _mouth.GlobalPosition + Vector3.Back * 0.67f;
        _basket.StopServing(beside);
        _travel.FaceTreat(false);
        _gaze.Reach = _face.Nibble = 0;
        _gaze.FruitAim = null;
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
        _face.Lick = 0;
        _lickAge = 1;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_meal.Chewing)
            Chew(dt);
        else if (_basket.Serving)
            Approach(dt);

        FollowFruit();
        if (_lickAge < 0.48f)
        {
            _lickAge += dt;
            _face.Lick = Mathf.SmoothStep(0, 0.14f, _lickAge) * (1 - Mathf.SmoothStep(0.19f, 0.46f, _lickAge));
        }
        DrawHearts(dt);
    }

    private void FollowFruit()
    {
        if (!_basket.Dragging && !_basket.Serving)
        {
            _gaze.FruitAim = null;
            return;
        }
        var offset = _camera.UnprojectPosition(_basket.Chosen.GlobalPosition)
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
        if (t < 1 || !_meal.Contact(_token))
            return;

        _last = _basket.Bite(_meal.Item) == 0;
        if (_last)
        {
            _meal.Withdraw();
            _travel.FaceTreat(false);
        }
        if (_first || _last)
            _heartsAge = 0;
        _first = false;
        _time = 0;
        _face.Chew = 1;
    }

    private void Chew(float dt)
    {
        bool continuing = _basket.Serving && !_first;
        _time += dt * (continuing || _last ? 1 : 3.5f);
        float t = Mathf.Min(1, _time / ChewTime);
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
        _meal.Finish(_token);
        _face.Puff = _face.Chew = _gaze.Reach = 0;
        if (_last && !_basket.Serving)
            _lickAge = 0;
        _face.React("Smile");
        if (_basket.Serving)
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
