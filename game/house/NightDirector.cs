using Godot;
using Pets.Rules;

namespace Pets;

// A presentation clock only. The session publishes completed stages with their world changes.
public partial class NightDirector : Node2D
{
    private readonly Night _clock = new();
    private static readonly Vector2[] Crescent = MoonShape();
    private static readonly Vector2[] Star = [Vector2.Up,new(.19f,-.19f),new(.74f,0),new(.19f,.19f),
        Vector2.Down,new(-.19f,.19f),new(-.74f,0),new(-.19f,-.19f)];

    private static Vector2[] MoonShape()
    {
        const int steps = 36;
        var points = new Vector2[steps*2];
        for (int i=0; i<steps; i++)
        {
            float a = Mathf.Pi*i/steps;
            points[i] = new(-Mathf.Sin(a),Mathf.Cos(a));
            points[steps+i] = new(-.35f*Mathf.Sin(a),-Mathf.Cos(a));
        }
        return points;
    }
    private WorldStage _world = null!;
    private LeafGaze _gaze = null!;
    private LeafFace _face = null!;
    private LeafMotion _motion = null!;
    private ProcessModeEnum _inputMode;
    private bool _stretch, _hello;
    private float _shade;
    public bool Magic => _world != null && _world.AgeDay > 0 && _clock.Stage == NightStage.Waking &&
        Growth.At(_world.AgeDay).Magic;
    public double Seconds => _clock.Seconds;
    internal float WakeTime => _clock.Stage == NightStage.Waking ? (float)Seconds - 6 : 0;

    internal void Resume(WorldStage world, NightStage stage)
    {
        _world = world;
        _gaze = world.Pet.GetNode<LeafGaze>("Gaze");
        _face = world.Pet.GetNode<LeafFace>("Face");
        _motion = world.Pet.GetNode<LeafMotion>("Motion");
        _inputMode = world.Pointer.ProcessMode;
        world.Pointer.ProcessMode = ProcessModeEnum.Disabled;
        _gaze.Observe(null);
        _gaze.SetProcessUnhandledInput(false);
        _hello = _stretch = false;
        _clock.Resume(stage);
        Present();
    }

    internal NightStage Advance(double seconds) => _clock.Advance(seconds);

    internal void Present()
    {
        if (_clock.Stage == NightStage.Awake)
        {
            if (_world.AgeDay>0) ((LeafPalette)_world.Pet).SetAge(_world.AgeDay);
            Hide();
            _world.Pointer.ProcessMode = _inputMode;
            _gaze.SetProcessUnhandledInput(true);
            return;
        }

        float t = (float)Seconds;
        _shade = Mathf.SmoothStep(2,3.8f,t) * (1 - Mathf.SmoothStep(4,6,t));
        Visible = _shade > 0;
        if (Visible)
        {
            _world.Light.Moonlight(_world.ActiveSeconds,_shade,Mathf.SmoothStep(4,6,t));
            QueueRedraw();
        }
        if (_clock.Stage == NightStage.Waking)
        {
            if (_world.AgeDay>0 && (!_stretch || Magic))
                ((LeafPalette)_world.Pet).SetAge(_world.AgeDay,Mathf.SmoothStep(.06f,.72f,WakeTime));
            if (Magic)
            {
                Visible = true;
                QueueRedraw();
            }
            Wake(WakeTime);
        }
    }

    private void Wake(float t)
    {
        var bed = _world.Bed;
        if (!_stretch)
        {
            _stretch = true;
            _motion.Wake();
            _world.Audio.PlayAt("song",bed.Nest + Vector3.Up*2);
        }
        if (!_hello && t >= .67f)
        {
            _hello = true;
            _face.React("Smile");
            _face.Voice.GreetMorning();
        }
        if (t <= 1.08f) return;
        // Two soft bounds, first onto the steps and then onto the rug.
        var step = bed.ToGlobal(new(1.06f,.44f,1.42f));
        bool first = t < 1.55f;
        float u = first ? (t-1.08f)/.47f : (t-1.55f)/.45f;
        var a = first ? bed.Nest : step;
        var b = first ? step : bed.Foot;
        _world.Pet.GlobalPosition = a.Lerp(b,Mathf.SmoothStep(0,1,u))
            + Vector3.Up*(4*u*(1-u)*(first ? .39f : .26f));
    }

    private void Sparkles(float height)
    {
        float t = WakeTime;
        float light = Mathf.SmoothStep(0,.27f,t)*(1-Mathf.SmoothStep(.76f,1.45f,t));
        if (light<=0) return;
        var center = _world.Camera.UnprojectPosition(_world.Pet.GlobalPosition+Vector3.Up*.53f);
        for (int i=1;i<=8;i++)
            DrawCircle(center,height*(.08f+.024f*i),new Color(1,.79f,.24f,.027f*light));
        for (int i=0;i<19;i++)
        {
            float a = i*2.4f+t*.35f;
            float radius = height*(.13f+(i%3)*.035f+.042f*t);
            var position = center + new Vector2(1.45f*Mathf.Cos(a),Mathf.Sin(a)-t*.41f)*radius;
            float side = height*(.012f+.006f*Mathf.Sin(9*t+i))*light;
            DrawSetTransform(position,.25f*a,Vector2.One*side);
            DrawColoredPolygon(Star,new Color(1,.76f,.19f,light));
            DrawCircle(Vector2.Zero,.38f,new Color(1,1,.85f,light));
        }
    }

    public override void _Draw()
    {
        var size = GetViewportRect().Size;
        float h = size.Y;
        if (Magic)
        {
            Sparkles(h);
            return;
        }
        var moon = new Vector2(size.X*.905f,h*(.22f + .065f*(1-_shade)));
        float r = h*.052f;
        DrawRect(new Rect2(Vector2.Zero,size),new Color(.06f,.065f,.29f,.30f*_shade));
        for (int i=6;i>0;i--)
            DrawCircle(moon,r*(1+.18f*i),new Color(1,.82f,.47f,.025f*_shade));
        // Two arcs with common tips leave the sky visible through the crescent.
        var glow = new Color(1,.91f,.58f,_shade);
        DrawSetTransform(moon,.47f,Vector2.One*r);
        DrawColoredPolygon(Crescent,glow);
        for (int i=0;i<26;i++)
        {
            float x = .015f + .107f*((i*17%29)/29f);
            var p = new Vector2(size.X*(i%2==0 ? x : 1-x),h*(.04f+.38f*(i*7%23)/23f));
            if (p.DistanceTo(moon) < r*1.35f) continue;
            float s = h*(.005f+.002f*(i%3))*(1+.28f*Mathf.Sin(3*(float)Seconds+i));
            DrawSetTransform(p,0,Vector2.One*s);
            DrawColoredPolygon(Star,glow);
        }
    }
}
