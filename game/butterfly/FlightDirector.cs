using Godot;

namespace Pets;

internal sealed class FlightDirector
{
    internal const float Delay = 3;
    private readonly Vector3 _center;
    private readonly Vector3[] _seats;
    private readonly Camera3D _lens;
    private Vector3 _position, _target;
    private Vector2 _cursor;
    private float _idle, _flap;
    private int _flower=-1;
    internal bool Landed { get; private set; }
    internal bool Steered { get; private set; }
    internal float Speed { get; private set; }
    internal float Wave => _flap;
    internal Vector3 Home => _center + new Vector3(0,1.58f,3.8f);
    internal Vector3 Focus => _center + new Vector3(0,1.85f,1.65f);
    internal Vector3 Eye => Focus+new Vector3(0,3.55f,11.3f);

    internal FlightDirector(WonderTree tree,Camera3D lens)
    {
        _center=tree.GlobalPosition;
        _lens=lens;
        _position=_target=Home;
        _seats=[tree.GetNode<Node3D>("../LandingLeft").GlobalPosition,
            tree.GetNode<Node3D>("../LandingRight").GlobalPosition];
    }

    internal Vector3 Orbit(Vector3 start,float u)
    {
        float a=Mathf.Tau*Mathf.SmoothStep(0,.71f,u);
        var ring=_center+new Vector3(3.96f*Mathf.Sin(a),2.61f+2.99f*(1-Mathf.Cos(a))*.5f,3.15f*Mathf.Cos(a));
        var approach=Home+new Vector3(0,.85f,2.4f);
        var point=start.Lerp(ring,Mathf.SmoothStep(0,.14f,u));
        point=point.Lerp(approach,Mathf.SmoothStep(.64f,.8f,u));
        return point.Lerp(Home,Mathf.SmoothStep(.87f,1,u));
    }

    internal Vector2 Seat(int index) => _lens.UnprojectPosition(_seats[index]);

    internal void Follow(Vector2 cursor,Vector2 size)
    {
        if (!new Rect2(Vector2.Zero,size).HasPoint(cursor)) { Leave(); return; }
        if (_cursor.DistanceSquaredTo(cursor)<1) return;
        Steered=true;
        _cursor=cursor;
        _idle=0;
        _flower=-1;
        for (int i=0;i<_seats.Length;i++)
            if (cursor.DistanceTo(Seat(i))<size.Y*.071f) _flower=i;
        var local=_lens.ProjectPosition(cursor,-_lens.ToLocal(Home).Z)-_center;
        _target=_center+new Vector3(Mathf.Clamp(local.X,-4.8f,4.8f),Mathf.Clamp(local.Y,1.03f,4.27f),local.Z);
    }

    internal void Leave() { _idle=4; _flower=-1; _cursor=Vector2.Inf; }
    internal void Flap() => _flap=.87f;

    internal Vector3 Fly(float dt,float t)
    {
        _idle+=dt;
        _flap=Mathf.Max(0,_flap-dt);
        if (_idle>3.5f)
        {
            _flower=-1;
            _target=Home+new Vector3(Mathf.Sin(t*.86f)*2.65f,.48f+Mathf.Sin(t*1.52f)*.72f,.45f*Mathf.Cos(t));
        }
        else if (_flower>=0 && _idle>.25f) _target=_seats[_flower]+Vector3.Up*.903f;
        var previous=_position;
        _position=_position.Lerp(_target,1-Mathf.Exp(-dt*5.4f));
        Speed=_position.DistanceTo(previous)/Mathf.Max(.00001f,dt);
        Landed=_flower>=0 && _idle>.25f && _position.DistanceTo(_target)<.13f;
        return _position;
    }
}
