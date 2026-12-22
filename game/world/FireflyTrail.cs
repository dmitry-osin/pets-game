using Godot;

namespace Pets;

// Short-lived screen-space ink. No texture, save data or nodes per stroke.
public partial class FireflyTrail : Node2D
{
    private const float Lifetime = 1.85f;
    private readonly record struct Mark(Vector2 Point, double At, bool Start);
    private Mark[] _points = [];
    private int _first;
    private bool _start = true;
    internal int Count { get; private set; }
    private double _time;

    public override void _Ready() => SetProcess(false);

    internal void Trace(Vector2 point)
    {
        if (!_start && Count > 0 && point.DistanceSquaredTo(At(Count-1).Point) < 6) return;
        if (_points.Length == 0) _points = new Mark[384];
        if (Count == 0) SetProcess(true);
        if (Count == _points.Length) Pop();
        _points[(_first + Count++) % _points.Length] = new(point,_time,_start);
        _start = false;
        QueueRedraw();
    }

    private Mark At(int i) => _points[(_first+i)%_points.Length];

    private void Pop()
    {
        _first = (_first+1)%_points.Length;
        Count--;
    }

    internal void Finish() => _start = true;

    internal void Clear()
    {
        Finish();
        Count = 0;
        SetProcess(false);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _time += delta;
        while (Count>0 && _time - At(0).At >= Lifetime) Pop();
        if (Count == 0) SetProcess(false);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float unit = GetViewportRect().Size.Y/800;
        for (int i=0; i<Count; i++)
        {
            var mark = At(i);
            float age = (float)(_time-mark.At);
            float light = 1-Mathf.SmoothStep(.35f,Lifetime,age);
            var p = mark.Point;
            if (i>0 && !mark.Start)
            {
                var prev = At(i-1).Point;
                DrawLine(prev,p,new Color(1,.49f,.035f,.25f*light),unit*16,true);
                DrawLine(prev,p,new Color(1,.8f,.08f,.75f*light),unit*8,true);
                DrawLine(prev,p,new Color(1,1,.75f,light),unit*3.3f,true);
            }
            int k = (_first+i)%_points.Length;
            if (k%4!=0 && i!=Count-1) continue;
            float radius = unit*(2.5f+2*Mathf.Sin(7*age+k));
            p += new Vector2(9*Mathf.Sin(k),-17)*age*unit;
            var glow = new Color(1,1,.77f,light);
            DrawCircle(p,radius,glow);
            if (k%12!=0) continue;
            DrawLine(p-Vector2.Up*radius*2.7f,p+Vector2.Up*radius*2.7f,glow,unit*2,true);
            DrawLine(p-Vector2.Left*radius*2,p+Vector2.Left*radius*2,glow,unit*2,true);
        }
    }
}
