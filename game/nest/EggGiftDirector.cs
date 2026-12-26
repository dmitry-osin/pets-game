using Godot;
using Pets.Rules;

namespace Pets;

// The destination and the butterfly belong to different generations.
internal sealed class EggGiftDirector
{
    private readonly Node3D _flight = new() { Name="EggGift" };
    private readonly ButterflyView _parent;
    private readonly Node3D[] _dust = new Node3D[44];
    private readonly EggShell _shell;
    private float _time;

    internal EggGiftDirector(EggShell shell, LeafColor parent)
    {
        _shell = shell;
        shell.Egg.Hide();
        shell.Egg.GetParent().AddChild(_flight);
        var toys = new ToySets(_flight);
        _parent = new ButterflyView(_flight,toys,parent);
        var gold = new StandardMaterial3D { AlbedoColor=new("fff2a1"), EmissionEnabled=true,
            Emission=new("ffbc27"), EmissionEnergyMultiplier=1.6f };
        for (int i=0;i<_dust.Length;i++)
        {
            var mote = toys.Orb(_flight,"fffafa",Vector3.Zero,Vector3.One);
            mote.MaterialOverride = gold;
            _dust[i]=mote;
        }
    }

    internal bool Advance(float dt, Camera3D lens)
    {
        _time+=dt;
        float t=_time;
        var center=_shell.Egg.Position;
        float appear=Mathf.SmoothStep(2.2f,4.35f,t);
        float land=Mathf.SmoothStep(3.9f,5.25f,t);
        // Cross above the nest while the egg is small, then clear the rocking shell.
        float arc=Mathf.SmoothStep(0,3.8f,t);
        float a=3*Mathf.Pi*arc;
        var hover=new Vector3(-1.32f*Mathf.Cos(a),1.32f+.27f*Mathf.Sin(a),1.34f-.42f*Mathf.Sin(a));
        var pet=_parent.Actor;
        pet.Position=new Vector3(-2.95f,2.1f,1).Lerp(hover,Mathf.SmoothStep(0,1.3f,t))
            .Lerp(new(1.54f,.18f,.95f),land);
        pet.Scale=Vector3.One*Mathf.Lerp(.46f,.34f,land);
        pet.Rotation=new(-.18f,-.52f*land,.2f*Mathf.Sin(3*t)*(1-land));
        _parent.Pose(1,1,(.68f-.52f*land)*Mathf.Sin(12*t),0,0,.8f,0);
        for (int i=0;i<_dust.Length;i++)
        {
            var mote=_dust[i];
            float phase=i*2.4f+t*3;
            float radius=(1-appear)*1.1f+.42f;
            mote.Position=center+new Vector3(radius*Mathf.Cos(phase),.62f*(1-appear)+.59f*Mathf.Sin(t*4+i),
                radius*Mathf.Sin(phase));
            mote.Scale=Vector3.One*Mathf.Max(.001f,.051f*Mathf.SmoothStep(.6f,2,t)*(1-Mathf.SmoothStep(4,5,t)));
        }
        var focus=_shell.Egg.GlobalPosition+new Vector3(.56f*land,.46f-.58f*land,0);
        lens.LookAtFromPosition(focus+new Vector3(0,1.26f,6.6f-1.45f*land),focus);
        _shell.Animate(t,0,land,0);
        _shell.Egg.Visible=appear>0;
        _shell.Egg.Scale=Vector3.One*Mathf.Max(.001f,appear);
        if(t<6.4f) return false;
        _flight.QueueFree();
        return true;
    }
}
