using Godot;

namespace Pets;

public partial class PondLife : Node3D
{
    private readonly Node3D[] _fish = new Node3D[3], _tails = new Node3D[3];
    private readonly float[] _leap = [2,2,2];
    private Node3D _frog = null!, _fly = null!, _pad = null!;
    private Node3D _left = null!, _right = null!, _legL = null!, _legR = null!;
    private SpringView _spring = null!;
    private WorldStage World => _spring.World;
    private PondWater _water = null!;
    private PondReflection? _reflection;
    private LeafFace _face = null!;
    private LeafGaze _gaze = null!;
    private Node3D _head = null!;
    private LeafActivity _activity = null!;
    private float _mirror, _blinkDelay;
    private Vector2 _lastSplash;
    private const float JumpDelay = .1f, Flight = .72f, Landing = JumpDelay + Flight;
    private float _time, _jump = 2, _jumpArc, _visit = 3, _watch, _cooldown;
    private Vector3 _approach, _target;
    private Node3D? _actor, _pressed;
    private Vector3? _stream;
    public bool Watching => _watch>0;
    public bool WatchingFish => Watching && _actor!=null && System.Array.IndexOf(_fish,_actor)>=0;
    public string Focus { get; private set; } = "";
    internal Vector3 Target => _actor?.GlobalPosition ?? ToGlobal(_target);
    internal float? FrogRise => _actor == _frog && _jump < Landing ? _jumpArc : null;

    // The pond lies behind the pet. From the raised bank camera a fish can be
    // above the face on screen even when its height in the world is lower.
    internal Vector3 EyeTarget
    {
        get
        {
            var camera = World.Camera;
            var nose = _gaze.Nose;
            var point = Target;
            var projected = camera.ProjectPosition(camera.UnprojectPosition(point),-camera.ToLocal(nose).Z);
            // Follow the full screen-space rise, then ease back to the pad.
            float follow = Mathf.Lerp(.62f, 1, FrogRise ?? 0);
            return point with { Y=Mathf.Lerp(nose.Y,projected.Y,follow) };
        }
    }

    internal void Bind(SpringView spring, Node3D[] lilies)
    {
        _spring = spring;
        _face = World.Pet.GetNode<LeafFace>("Face");
        _gaze = World.Pet.GetNode<LeafGaze>("Gaze");
        _head = (Node3D)World.Pet.GetNode("Model").FindChild("Head", true, false);
        _activity = World.Pet.GetNode<LeafActivity>("Activity");
        _pad = lilies[2];
        lilies[0].Position = new(-1.83f,.31f,.18f);
        lilies[1].Position = new(.24f,.31f,.21f);
        _water = new(this,lilies);
        var fish = GD.Load<PackedScene>("res://garden/fish.glb");
        string[] colors = ["ff7522","e853ac","4981eb"];
        for (int i=0;i<3;i++)
        {
            _fish[i] = Spawn(fish,"Fish"+i,.84f);
            var body = _fish[i].GetNode<MeshInstance3D>("Body");
            var tail = _fish[i].GetNode<MeshInstance3D>("Tail");
            _tails[i] = tail;
            var tint = (StandardMaterial3D)body.GetActiveMaterial(0).Duplicate();
            tint.AlbedoColor = new(colors[i]);
            body.SetSurfaceOverrideMaterial(0,tint);
            tail.SetSurfaceOverrideMaterial(0,tint);
        }
        _frog = Spawn(GD.Load<PackedScene>("res://garden/frog.glb"),"Frog",.94f);
        _legL = _frog.GetNode<Node3D>("LegL");
        _legR = _frog.GetNode<Node3D>("LegR");
        _fly = Spawn(GD.Load<PackedScene>("res://garden/dragonfly.glb"),"Dragonfly",.83f);
        _left = _fly.GetNode<Node3D>("WingL");
        _right = _fly.GetNode<Node3D>("WingR");
        Advance(0);
    }

    private Node3D Spawn(PackedScene asset,string name,float scale)
    {
        var node = asset.Instantiate<Node3D>();
        node.Name = name;
        node.Scale = Vector3.One*scale;
        AddChild(node);
        return node;
    }

    private Node3D? Resident(Vector2 at)
    {
        Node3D? best = null;
        float distance = float.PositiveInfinity;
        float height = GetViewport().GetVisibleRect().Size.Y;
        void Offer(Node3D actor,float size)
        {
            if (!actor.Visible) return;
            float d = World.Camera.UnprojectPosition(actor.GlobalPosition).DistanceSquaredTo(at);
            if (d>=distance || d>size*size*height*height) return;
            distance = d;
            best = actor;
        }
        Offer(_fly,.054f);
        Offer(_frog,.048f);
        foreach (var fish in _fish) Offer(fish,.045f);
        foreach (var bubble in _water.Bubbles) Offer(bubble,.028f);
        return best;
    }

    private Vector3 Surface(Vector2 at)
    {
        var camera = World.Camera;
        var water = new Plane(Vector3.Up,GlobalPosition.Y+.28f);
        var hit = water.IntersectsRay(camera.ProjectRayOrigin(at),camera.ProjectRayNormal(at));
        return hit.HasValue ? ToLocal(hit.Value) : Vector3.Inf;
    }

    private static bool Inside(Vector3 p) => new Vector2(p.X/2.95f,p.Z/1.7f).LengthSquared()<=1;
    internal bool Hit(Vector2 at) => Resident(at)!=null || Inside(Surface(at)) || _spring.StreamAt(at).HasValue;

    // Keep ownership even when the swimmer has moved by the time the button comes up.
    internal void Press(Vector2 at)
    {
        _lastSplash = Vector2.Inf;
        _pressed = Resident(at);
        _stream = _pressed==null ? _spring.StreamAt(at) : null;
    }

    internal void Play(Vector2 at,bool moved,bool released)
    {
        if (moved && _pressed==null && _cooldown<=0 &&
            at.DistanceTo(_lastSplash)>.021f*GetViewport().GetVisibleRect().Size.Y)
        {
            _stream = _spring.StreamAt(at);
            if (Touch(Surface(at))) _lastSplash = at;
        }
        else if (released && !moved) Touch(Surface(at));
        if (released) _pressed = null;
    }

    internal bool Touch(Vector3 point)
    {
        if (!_spring.Open || _spring.Can.Selected) return false;
        int fish = System.Array.IndexOf(_fish,_pressed);
        int bubble = System.Array.IndexOf(_water.Bubbles,_pressed);
        _actor = null;
        if (fish>=0)
        {
            _actor = _fish[fish];
            _leap[fish] = 0;
            point = _actor.Position;
            _face.React("Smile");
        }
        else if (_pressed==_frog)
        {
            _actor = _frog;
            _jump = _jumpArc = 0;
            point = _pad.Position;
            _face.DeferBlink(Landing);
            _face.React("Surprise");
        }
        else if (_pressed==_fly)
        {
            _actor = _fly;
            _approach = _fly.Position;
            _visit = 0;
            World.Audio.PlayAt("spring/dart",_fly.GlobalPosition);
        }
        else if (bubble>=0)
        {
            point = _water.Bubbles[bubble].Position;
            _water.Pop(bubble);
            _face.React("Smile");
        }
        else
        {
            if (_stream.HasValue) point = _stream.Value;
            else if (!Inside(point)) return false;
            if (_blinkDelay<=0)
            {
                _blinkDelay = .95f;
                _face.React("Blink");
                _gaze.Splash();
            }
        }
        _cooldown = .19f;
        _target = point;
        Focus = _actor?.Name.ToString() ?? (bubble>=0 ? "Bubble" : _stream.HasValue ? "Stream" : "Water");
        if (Focus=="Water")
        {
            _reflection ??= new(this,World.Pet);
            // Continuous strokes keep a visible reflection instead of restarting its fade.
            _mirror = _mirror>0 ? Mathf.Max(_mirror,2) : 2.45f;
        }
        if (_actor!=_fly)
        {
            if (Inside(point)) _water.Splash(point);
            World.Audio.PlayAt(bubble>=0 ? "spring/bubble" : "spring/splash",ToGlobal(point));
        }
        _watch = fish>=0 ? 4.2f : _actor!=null ? 2.45f : 1.36f;
        _activity.ObservePond(this);
        return true;
    }

    internal void StopWatching()
    {
        _actor = null;
        _watch = 0;
        Focus = "";
    }

    internal void Leave()
    {
        StopWatching();
        _pressed = null;
        _blinkDelay = _mirror = _cooldown = 0;
        _stream = null;
        _water.Reset();
        _jump = _visit = 3;
        System.Array.Fill(_leap,2);
        Advance(0);
    }

    internal void Advance(float dt)
    {
        _time += dt;
        _cooldown -= dt;
        _blinkDelay -= dt;
        if (Watching && (_watch-=dt)<=0) StopWatching();
        _mirror = Mathf.Max(0,_mirror-dt);
        _reflection?.Update(_mirror,ToLocal(_gaze.Nose));
        _water.Advance(dt,_time);
        for (int i=0;i<3;i++) Swim(i,dt);
        Jump(dt);
        Fly(dt);
    }

    private void Swim(int i,float dt)
    {
        float phase = _time*(.82f+.13f*i)+i*2.15f;
        _leap[i] += dt;
        float t = Mathf.Min(1,_leap[i]/.74f);
        float lift = 4*t*(1-t);
        var fish = _fish[i];
        var position = new Vector3((i-1)*1.72f+(i==0 ? .19f : .31f)*Mathf.Sin(phase),
            .345f+.036f*Mathf.Sin(phase*3)+.58f*lift,.94f+.19f*Mathf.Sin(phase*2));
        if (i==1) position.X = Mathf.Lerp(position.X,-.23f,Mathf.SmoothStep(0,.42f,_mirror));
        if (t==1 && _leap[i]-dt<.74f) _water.Splash(position);
        fish.Position = position;
        float turn = Mathf.Atan2(-.34f,.78f*Mathf.Cos(phase));
        fish.Rotation = new(0,turn,.65f*Mathf.Sin(t*Mathf.Tau));
        _tails[i].Rotation = new(0,.52f*Mathf.Sin(13*_time+4*i+lift*3),0);
    }

    private void Jump(float dt)
    {
        _jump += dt;
        float t = Mathf.Clamp((_jump-JumpDelay)/Flight,0,1);
        float arc = 4*t*(1-t);
        _jumpArc = arc;
        float squash = Mathf.Max(0,1-Mathf.Abs(_jump-.09f)*10)+Mathf.Max(0,1-Mathf.Abs(_jump-.83f)*9);
        _frog.Position = _pad.Position+new Vector3(.42f*arc,.234f+.97f*arc-.048f*squash,.23f*arc);
        _frog.Scale = new Vector3(1+.1f*squash,1-.21f*squash+.03f*Mathf.Sin(4*_time),1)*.94f;
        _frog.Rotation = new(-.27f*Mathf.Sin(t*Mathf.Tau),.2f+.17f*Mathf.Sin(_time),0);
        _legL.Rotation = _legR.Rotation = new(-1.22f*arc,0,0);
        if (_jump>=Landing && _jump-dt<Landing)
        {
            _water.Splash(_pad.Position);
            World.Audio.PlayAt("spring/frog",_frog.GlobalPosition);
        }
    }

    private void Fly(float dt)
    {
        _visit += dt;
        var home = new Vector3(-.25f+.78f*Mathf.Sin(.95f*_time),1.68f+.21f*Mathf.Sin(2.7f*_time),.36f);
        var nose = ToLocal(_gaze.Nose)+new Vector3(.89f,.32f,.58f);
        // A left-facing nose would bring the wings back across the cheek.
        if (_visit < 2.32f)
            nose.X = Mathf.Max(nose.X, ToLocal(_head.GlobalPosition).X + .9f);
        if (_visit<.85f)
            _fly.Position = _approach.Lerp(nose,Mathf.SmoothStep(0,.85f,_visit))+Vector3.Up*.63f*Mathf.Sin(_visit*Mathf.Pi/.85f);
        else if (_visit<2.32f)
            _fly.Position = nose.Lerp(home,Mathf.SmoothStep(1.34f,2.32f,_visit));
        else _fly.Position = home;
        if (_visit>=.85f && _visit-dt<.85f && _actor==_fly) _face.React("Sniff");
        _fly.Rotation = new(.22f,.43f*Mathf.Sin(2*_time),.09f*Mathf.Cos(4*_time));
        float wing = .55f*Mathf.Sin(43*_time);
        _left.Rotation = Vector3.Back*(-wing);
        _right.Rotation = Vector3.Back*wing;
    }
}
