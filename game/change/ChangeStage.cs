using Godot;
using Pets.Rules;

namespace Pets;

internal sealed class ChangeStage
{
    private readonly ButterflyView _pet;
    private readonly ChrysalisView _shell;
    private readonly Vector3 _start, _tip, _wide;
    private readonly Quaternion _wideRotation;
    private readonly OmniLight3D _glow;
    private readonly Vector3 _close;
    private readonly Node3D _cradle=new() { Name="LeafCradle" };
    private readonly float _initialFov;
    internal Camera3D Lens { get; } = new() { Fov=36 };
    internal FlightDirector Flight { get; }
    internal ButterflyView Pet => _pet;
    internal Node3D Daisies { get; }=new();
    internal Vector2 Point => Lens.UnprojectPosition(_pet.Actor.GlobalPosition);
    internal float Night { get; private set; }

    internal ChangeStage(Node owner,WorldStage world,WonderTree tree,Vector3 tip,LifeState life)
    {
        var scene=new Node3D { Name="Metamorphosis" };
        owner.AddChild(scene);
        scene.AddChild(Lens);
        var toys=new ToySets(scene);
        _pet=new ButterflyView(scene,toys,life.Color);
        _shell=new ChrysalisView(scene,toys);
        _glow=new OmniLight3D { LightColor=new("fff0b0"),OmniRange=4 };
        scene.AddChild(_glow);
        _start=world.Pet.GlobalPosition+new Vector3(-.52f,.96f,.53f);
        _tip=tip+new Vector3(0,-.94f,1.02f);
        _close=_tip+new Vector3(0,.52f,4.96f);
        scene.AddChild(_cradle);
        var leaf = GroveArt.Load("cradle");
        _cradle.AddChild(leaf);
        var blade = leaf as MeshInstance3D ?? leaf.GetNode<MeshInstance3D>("Cradle");
        var paint = (StandardMaterial3D)blade.Mesh.SurfaceGetMaterial(0);
        var surface = new ShaderMaterial { Shader = GD.Load<Shader>("res://grove/Cradle.gdshader") };
        surface.SetShaderParameter("leaf_map",paint.AlbedoTexture);
        blade.MaterialOverride = surface;
        _initialFov=world.Camera.Fov;
        _wide=world.Camera.GlobalPosition;
        _wideRotation=world.Camera.GlobalBasis.GetRotationQuaternion();
        Flight=new(tree,Lens);
        scene.AddChild(Daisies);
        for (int i=0;i<2;i++)
        {
            var seat=tree.GetNode<Node3D>(i==0 ? "../LandingLeft" : "../LandingRight");
            for (int j=0;j<6;j++)
            {
                float a=j*Mathf.Tau/6;
                var petal=toys.Orb(Daisies,"fff5c3",seat.GlobalPosition+new Vector3(.28f*Mathf.Cos(a),.12f,.28f*Mathf.Sin(a)),new(.43f,.14f,.29f));
                petal.Rotation=new(0,-a,0);
            }
            toys.Orb(Daisies,"ffbc28",seat.GlobalPosition+Vector3.Up*.19f,new(.42f,.18f,.42f));
        }
        Lens.MakeCurrent();
    }

    private void SupportLeaf(float seconds,Node3D actor,float climb)
    {
        _cradle.Visible=seconds<9;
        if (!_cradle.Visible) return;
        // The pad rests under the same local footprint throughout the curl.
        float fade = Mathf.SmoothStep(7.85f,9,seconds);
        var rest = actor.GlobalTransform * new Vector3(.59f,-.974f,-.735f);
        var turn = actor.Quaternion * new Quaternion(Vector3.Up,.59f);
        _cradle.Position = (_tip+new Vector3(.33f,-.58f,-.42f)).Lerp(rest,Mathf.SmoothStep(.86f,1,climb))
            + Vector3.Down*(.22f*fade);
        _cradle.Quaternion = new Quaternion(Vector3.Up,.59f).Slerp(turn,climb);
        _cradle.Scale = Vector3.One*Mathf.Max(.001f,Mathf.SmoothStep(0,2.7f,seconds)*(1-fade));
    }

    internal void Enter(LifePhase phase) => _pet.Crawl(phase==LifePhase.Cocoon);

    internal void Pose(LifePhase phase,float t,float age,float dt)
    {
        if (phase>=LifePhase.Orbit)
        {
            Fly(phase,t,dt);
            return;
        }
        float seconds=phase switch
        {
            LifePhase.Cocoon=>t, LifePhase.MagicNight=>10+t, LifePhase.WaitShell=>20,
            LifePhase.Reveal=>20+t, _=>30
        };
        float Rise(float start,float end) => Mathf.SmoothStep(start,end,seconds);
        float climb=Rise(0,4.6f), curl=Rise(5,8), emerge=Rise(13,17);
        float open=Rise(21,24.5f), spread=Rise(24.2f,28.6f);
        Night=Rise(8,12)*(1-Rise(18,21));
        float breath=Mathf.Sin(age*2.8f);
        var sway=new Vector3(.052f*Mathf.Sin(age*1.6f),.018f*breath,0)*curl;
        var actor=_pet.Actor;
        var center=_start.Lerp(_tip,climb)+sway;
        actor.GlobalPosition=center+Vector3.Up*(.23f*Mathf.Sin(climb*Mathf.Pi));
        actor.Scale=Vector3.One*Mathf.Lerp(1,.57f,climb);
        actor.Rotation=new(-.11f*curl+.028f*breath,-.31f*(1-climb),-.14f*curl*(1-emerge)+.016f*breath);
        if (phase==LifePhase.Cocoon && t>=4.6f && t-dt<4.6f) _pet.Crawl(false);
        if (seconds>=4.8f && seconds<17.1f) _pet.Curl(curl*(1-emerge));
        SupportLeaf(seconds,actor,climb);
        _pet.Pose(emerge,spread,.13f*Mathf.Sin(5*age)*spread,Rise(5.1f,6.6f)*(1-Rise(20,21)),
            Rise(4.5f,5.3f)*(1-Rise(5.5f,6.3f)),Rise(20,22),breath);
        _shell.Root.GlobalPosition=_tip+sway+new Vector3(.21f*(1-emerge),-.12f,-.21f);
        _shell.Root.Rotation=new(0,0,.033f*Mathf.Sin(age*1.6f));
        _shell.Pose(Rise(6.7f,9.7f),open,breath);
        _glow.Position=_tip+new Vector3(0,.6f,1.35f);
        _glow.LightEnergy=(.24f+.19f*breath)*curl+.42f*open;
        Lens.Fov=Mathf.Lerp(_initialFov,36,climb);
        Lens.LookAtFromPosition(_close,_tip);
        var closeRotation=Lens.Quaternion;
        Lens.Position=_wide.Lerp(_close,climb);
        Lens.Quaternion=_wideRotation.Slerp(closeRotation,climb);
    }

    private void Fly(LifePhase phase,float t,float dt)
    {
        Night=0;
        _cradle.Hide();
        _shell.Root.Hide();
        bool orbit=phase==LifePhase.Orbit;
        float u=orbit ? Mathf.Clamp(t/(float)Transformation.Duration(phase),0,1) : 1;
        float pull=Mathf.SmoothStep(0,.2f,u);
        var actor=_pet.Actor;
        var p=orbit ? Flight.Orbit(_tip,u) : Flight.Fly(dt,t);
        float flap=Mathf.Sin(t*(Flight.Wave>0 ? 23 : 12));
        float strength=Flight.Landed && Flight.Wave==0 ? .09f : .56f;
        actor.GlobalPosition=p+Vector3.Up*(.09f*flap*strength+.14f*Flight.Wave);
        actor.Rotation=new(0,.24f*Mathf.Sin(t*2),-.09f*Mathf.Sin(t*3));
        actor.Scale=Vector3.One*(.57f+.14f*pull+.32f*Mathf.Sin(Mathf.Pi*Mathf.SmoothStep(.6f,1,u)));
        _pet.Pose(1,1,flap*strength,0,0,1,flap);
        _glow.LightEnergy=.4f*(1-pull);
        var focus=Flight.Focus+Vector3.Up*(orbit ? Mathf.Sin(Mathf.Pi*u)*1.5f : 0);
        Lens.LookAtFromPosition(_close.Lerp(Flight.Eye,pull),_tip.Lerp(focus,pull));
    }
}
