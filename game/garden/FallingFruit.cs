using Godot;
using Pets.Rules;

namespace Pets;

// A bounded trajectory to an already reserved rest point. Only the view deforms.
internal sealed class FallingFruit(Vector3 start, Vector3 end, bool nudge, float size)
{
    internal Vector3 End => end;
    internal bool Held { get; set; }
    private float _age;

    internal bool Step(FruitView fruit, float dt, MeadowAudio audio)
    {
        if (Held) return false;
        bool pear = fruit.Kind==FruitKind.Pear;
        float height = Mathf.Max(0,start.Y-end.Y);
        float fall = nudge ? 0 : Mathf.Sqrt(2*height/10);
        float roll = nudge ? (pear ? .43f : .68f) : (pear ? .62f : 1.02f);
        if (!nudge && _age<fall && _age+dt>=fall) audio.PlayAt("orchard/fall",fruit.GlobalPosition);
        if (_age<fall+.12f && _age+dt>=fall+.12f) audio.PlayAt("orchard/tumble",fruit.GlobalPosition);
        _age += dt;
        float after = _age-fall;
        if (after>=roll) return true;
        float down = fall>0 ? Mathf.Min(1,_age/fall) : 1;
        float t = Mathf.Max(0,after/roll);
        float hit = nudge ? 0 : pear ? .81f : .55f;
        float travel = hit*down + (1-hit)*t*(2-t);
        var position = start.Lerp(end,travel);
        float lift = after<0 ? height*(1-down*down)
            : nudge ? 0 : Arc(after,.34f,pear ? .23f : .35f)+Arc(after-.34f,.19f,.078f);
        float flatten = nudge ? 0 : Pulse(after)+.48f*Pulse(after-.34f)+.22f*Pulse(after-.53f);
        float stretch = nudge ? 0 : Mathf.Sin(Mathf.Pi*down)*.1f+.08f*Arc(after,.28f,1);
        float vertical = 1+stretch-.28f*flatten;
        float side = 1/Mathf.Sqrt(vertical);
        var direction = ((end-start) with { Y=0 }).Normalized();
        var axis = Vector3.Up.Cross(direction);
        float turn = pear ? (nudge ? 0 : down*Mathf.Tau)+.63f*Mathf.Sin(13*t)*(1-t)*(1-t)
            : (nudge ? 1 : 2)*Mathf.Tau*travel;
        var spin = axis.IsZeroApprox() ? Basis.Identity : new Basis(axis,turn);
        float scale = Mathf.Lerp(size,1,Mathf.SmoothStep(0,.8f,down));
        fruit.GlobalBasis = spin.Scaled(new Vector3(side,vertical,side)*scale);
        fruit.GlobalPosition = position with { Y=end.Y+lift+fruit.RestHeight*(vertical-1) };
        return false;
    }

    private static float Pulse(float seconds) => Mathf.Max(0,1-Mathf.Abs(seconds)/.066f);

    private static float Arc(float seconds, float duration, float height)
    {
        float t = Mathf.Clamp(seconds/duration,0,1);
        return 4*height*t*(1-t);
    }
}
