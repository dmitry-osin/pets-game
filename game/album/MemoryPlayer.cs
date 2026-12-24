using Godot;
using Pets.Rules;
using System;

namespace Pets;

// A separate 3D world, with no route, gameplay scripts, input receiver or save writer.
internal sealed class MemoryPlayer
{
    private readonly MemoryFrame _f;
    private readonly SubViewport _view=new() { OwnWorld3D=true, GuiDisableInput=true };
    private readonly Node3D _set=new();
    private readonly Camera3D _camera=new() { Fov=31 };
    private readonly LeafFace.Shape _smile=new("Smile"),_eyes=new("Blink"),_mouth=new("Nibble");
    private readonly LeafPalette? _leaf;
    private readonly AnimationPlayer? _clips;
    private readonly ButterflyView? _butterfly;
    private readonly ChrysalisView? _shell;
    private readonly Node3D? _cradle;
    private readonly EggShell? _egg;
    private readonly Node3D? _prop;
    private Node3D? _can;
    private Node3D[] _drops=[];
    private readonly bool _full;
    private float _length;
    private float _time;
    internal bool Playing=>_time<_length;
    internal void HoldForVoice(float seconds)=>_length=Mathf.Max(_length,_time+seconds+.18f);
    internal Texture2D Texture=>_view.GetTexture();

    internal MemoryPlayer(Node parent,MemoryFrame frame,bool full,bool still=false)
    {
        _f=frame;
        _full=full;
        int code=frame.Action;
        _length=!full ? 5 : code==1 ? 12 : 38;
        _view.Size=still ? new(416,234) : new(960,540);
        _view.RenderTargetUpdateMode=still ? SubViewport.UpdateMode.Once : SubViewport.UpdateMode.Always;
        parent.AddChild(_view);
        _view.AddChild(_set);
        _set.AddChild(_camera);
        var toys=new ToySets(_set);
        Scenery(toys);
        if(code>=52 || code==50 && frame.Branch!=BranchChoice.None)
        {
            _butterfly=new(_set,toys,frame.Color);
            _shell=new(_set,toys);
            _cradle=new Node3D();
            _set.AddChild(_cradle);
            var pad=toys.Orb(_cradle,"93cb36",Vector3.Zero,new(1.95f,.16f,.92f));
            pad.RotationDegrees=new(0,20,3);
            toys.Orb(_cradle,"cae951",new(.02f,.075f,0),new(1.86f,.046f,.059f)).Rotation=pad.Rotation;
            var tint=frame.Branch switch {BranchChoice.Dew=>"9ace4c",BranchChoice.Star=>"ffc635",_=>"ff9fb2"};
            var limb=toys.Orb(_set,"945d38",new(0,2.38f,-.58f),new(4.5f,.14f,.2f));
            limb.RotationDegrees=new(0,0,4);
            for(int i=-2;i<=2;i++)
                toys.Orb(_set,tint,new(i*.73f,2.4f+i*.055f,-.51f),new(.43f,.31f,.29f));
        }
        else
        {
            _leaf=new LeafPalette();
            var model=GD.Load<PackedScene>("res://leaf/leaf.glb").Instantiate<Node3D>();
            model.Name="Model";
            _leaf.AddChild(model);
            _set.AddChild(_leaf);
            _leaf.SetVariant(frame.Color);
            _leaf.SetAge(frame.Day>0 ? frame.Day : 7);
            _clips=model.GetNode<AnimationPlayer>("AnimationPlayer");
            _clips.Play(code is 0 or 2 ? "GreetingWave" : "Idle");
            _clips.Pause();
            foreach(MeshInstance3D mesh in model.FindChildren("SoftFace*","MeshInstance3D",true,false))
            {
                _smile.Bind(mesh); _eyes.Bind(mesh); _mouth.Bind(mesh);
            }
            if(code==1) _egg=new(_set,frame.Color);
            if(code==49) _butterfly=new(_set,toys,(LeafColor)frame.Detail);
        }
        _prop=Prop(toys);
        Pose(still ? code==1 ? .9f : 2.4f : 0);
    }

    private void Scenery(ToySets toys)
    {
        bool evening=_f.Light==DayPhase.Evening || _f.Action==23;
        _camera.Environment=new Godot.Environment {
            BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(evening ? "65559b" : "8ddff6"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightColor=new(evening ? "ffdcf4" : "fff8e4"), AmbientLightEnergy=evening ? .54f : .63f };
        _set.AddChild(new DirectionalLight3D { RotationDegrees=new(-41,-27,0),LightEnergy=evening ? .58f : .84f,
            ShadowEnabled=true,DirectionalShadowMaxDistance=14 });
        bool room=_f.Place.Place<=Location.Studio;
        toys.Disc(_set,room ? "ecbd84":"99cf56",new(0,-.12f,0),new(24,.24f,24));
        if(room)
        {
            toys.Orb(_set,"f0cb95",new(0,1.3f,-3.6f),new(20,12,.32f));
            for(int i=-3;i<=3;i++)
                toys.Orb(_set,"ecae70",new(i*1.1f,0,-3.28f),new(1.11f,1.1f,.33f));
            return;
        }
        for(int i=-2;i<=2;i++)
        {
            ToySets.Prop(_set,"bush",new(i*1.53f,0,-2.36f),1.42f);
            ToySets.Prop(_set,"flower",new(i*.91f,0,-1.47f),.74f);
        }
        foreach(int sign in new[]{-1,1})
        {
            ToySets.Prop(_set,"tree",new(sign*2.7f,0,-3.15f),.68f);
            ToySets.Prop(_set,"mushroom",new(sign*1.87f,0,.49f),.58f);
        }
    }

    private Node3D? Prop(ToySets toys)
    {
        int a=_f.Action;
        if(a is >=32 and <=35)
        {
            var ball=toys.Orb(_set,"e0363a",Vector3.Zero,new(.72f,.72f,.72f));
            CollectionView.Pattern(ball,a-32);
            return ball;
        }
        if(a is >=6 and <=19 or >=27 and <=31)
        {
            var kind=(FruitKind)(a<20 ? a-6 : _f.Detail);
            if(a is 27 or 28)
            {
                toys.Disc(_set,"ce724a",new(1,.19f,0),new(.72f,.38f,.72f));
                var sprout=new Node3D();
                _set.AddChild(sprout);
                toys.Disc(sprout,"598047",new(0,.27f,0),new(.065f,.57f,.065f));
                foreach(var side in new[]{-1,1})
                    toys.Orb(sprout,"7fbc39",new(.15f*side,.29f,0),new(.48f,.19f,.17f)).RotationDegrees=new(0,0,side*27);
                if(a==28)
                {
                    _can=GD.Load<PackedScene>("res://garden/can.glb").Instantiate<Node3D>();
                    _set.AddChild(_can);
                    _can.Scale=Vector3.One*.55f;
                    _drops=new Node3D[5];
                    for(int i=0;i<5;i++) _drops[i]=toys.Orb(_set,"44bcff",Vector3.Zero,new(.063f,.11f,.063f));
                }
                var seed=FruitLibrary.Create(kind);
                sprout.AddChild(seed);
                seed.Scale=Vector3.One*.43f;
                seed.Position=Vector3.Up*.59f;
                return sprout;
            }
            var fruit=FruitLibrary.Create(kind,a<20 && _f.Detail>0 ? _f.Detail : null,peeled:FruitCatalog.Get(kind).NeedsPeeling);
            _set.AddChild(fruit);
            return fruit;
        }
        if(a is 20 or 26)
        {
            var prop=GD.Load<PackedScene>(a==20 ? "res://care/cup.glb" : "res://studio/easel.glb").Instantiate<Node3D>();
            _set.AddChild(prop);
            return prop;
        }
        if(a==50 || a==57) return PersonalFlower.Model(_set,toys,a==50 ? _f.Detail : 9,_f.Color);
        return null;
    }

    private void Pose(float time)
    {
        int a=_f.Action;
        float t=time/_length;
        float wave=Mathf.Sin(time*4);
        var focus=new Vector3(0,a>=52 ? 1.15f : .68f,0);
        if(a==1) focus.Y+=.41f*(1-Mathf.SmoothStep(3,7,time*(_full ? 1 : 2.1f)));
        _camera.LookAtFromPosition(focus+new Vector3(0,1.1f,4.78f-.29f*t),focus);
        if(_leaf!=null)
        {
            float hatch=time*(_full ? 1 : 2.1f);
            float rise=a==1 ? Mathf.SmoothStep(2,7,hatch) : 1;
            _egg?.Animate(time,(int)Mathf.Min(3,hatch*1.35f),1-rise,hatch);
            _leaf.Visible=rise>0;
            _leaf.Scale=Vector3.One*Mathf.Lerp(.12f,1,rise);
            _leaf.Position=new Vector3(_prop!=null || a==49 ? -.60f : 0,.01f,0)+Vector3.Up*(1-rise)*.72f;
            _leaf.Rotation=new(0,(_prop==null ? .30f : .81f)+.13f*wave,.034f*wave);
            if(a==22) _leaf.Position+=Vector3.Up*(.22f*Mathf.Abs(wave));
            if(a==21) _leaf.Rotation+=Vector3.Right*(.16f*wave);
            if(a is >=3 and <=5) _leaf.Scale*=.91f+.09f*Mathf.SmoothStep(0,2.4f,time);
            _clips!.Seek(Mathf.Min((float)_clips.CurrentAnimationLength,time*.89f),true);
            _smile.Set(.48f+.46f*Mathf.SmoothStep(.3f,2.1f,time));
            _mouth.Set(a is >=6 and <=20 or 22 ? Mathf.Max(0,wave)*.87f : 0);
            _eyes.Set(a==23 ? Mathf.SmoothStep(0,1.2f,time) : Mathf.Max(0,1-Mathf.Abs(time-1.42f)*12));
            if(a==49)
            {
                _butterfly!.Actor.Position=new(1.03f,.97f+.11f*wave,.1f);
                _butterfly.Actor.Scale=Vector3.One*.35f;
                _butterfly.Pose(1,1,.48f*Mathf.Sin(11*time),0,0,1,0);
            }
        }
        else Transform(time);
        if(_prop==null) return;
        float x=1.03f,y=0;
        if(a is >=32 and <=35)
        {
            float u=(time*.83f)%1;
            y=.36f+3.1f*u*(1-u);
            x+=.47f*Mathf.Cos(time*2.61f);
            _prop.RotationDegrees=new(0,time*83,0);
        }
        if(a is >=6 and <=20 or >=27 and <=31)
        {
            y=a is 27 or 28 ? .37f : .39f;
            if(a is 27 or 28)
            {
                _prop.Position=new(1,y,0);
                _prop.Scale=Vector3.One*Mathf.Lerp(a==27 ? .1f : .73f,1,Mathf.SmoothStep(.3f,3.8f,time));
                if(_can!=null)
                {
                    _can.Position=new(1.72f,1.52f,.05f);
                    _can.Rotation=Vector3.Back*(.88f+.12f*wave);
                    for(int i=0;i<_drops.Length;i++)
                    {
                        float drop=(time*2+i*.2f)%1;
                        _drops[i].Position=new(1.11f+.045f*Mathf.Sin(22*drop),1.27f-.86f*drop,.18f);
                    }
                }
                return;
            }
            if(a<20 && _prop is FruitView fruit && t>=.5f)
            {
                int left=(_f.Detail>0 ? _f.Detail : FruitCatalog.Get(fruit.Kind).Bites)-1;
                if(left==0) fruit.Hide();
                else if(fruit.Remaining!=left) fruit.Show(fruit.Kind,left,fruit.Peeled);
            }
            if(a<21) { x-=.5f*Mathf.Sin(t*Mathf.Pi); y+=.35f*Mathf.Sin(t*Mathf.Pi); }
        }
        _prop.Position=new(x,y,.49f);
    }

    private void Transform(float time)
    {
        float s=_full ? time : _f.Action switch
        {
            52=>time,53=>8+time,54=>22+time*1.6f,55=>31+time*1.4f,_=>30
        };
        float Rise(float start,float end)=>Mathf.SmoothStep(start,end,s);
        float grow=Rise(13,17),open=Rise(21,24.5f),wings=Rise(24,29);
        var pet=_butterfly!;
        float beat=Mathf.Sin(time*10);
        float orbit=Mathf.Tau*Rise(31,38);
        pet.Actor.Position=new(1.13f*Mathf.Sin(orbit),1.1f+.1f*Mathf.Sin(3*time)+.28f*Mathf.Sin(orbit*2),0);
        pet.Actor.Scale=Vector3.One*.58f;
        _cradle!.Visible=s<9;
        _cradle.Position=pet.Actor.Position+new Vector3(.26f,-.58f,-.38f);
        _cradle.Scale=Vector3.One*Mathf.Max(.001f,1-Rise(7,9));
        if(s<17) pet.Curl(Rise(4,8)*(1-grow));
        pet.Pose(grow,wings,.48f*beat*wings,Rise(5,7)*(1-open),0,open,beat);
        _shell!.Root.Position=new(.21f*(1-grow),1,-.21f);
        _shell.Pose(Rise(6,10),open,beat);
        if(_full && s>=10 && s<=21)
            _camera.Environment!.AmbientLightEnergy=.63f-.38f*Mathf.Sin((s-10)*Mathf.Pi/11);
    }

    internal void Step(float dt)
    {
        if(!Playing) return;
        _time=Mathf.Min(_length,_time+dt);
        Pose(_time);
        if(!Playing) _view.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
    }

    internal void Close() => _view.QueueFree();
}
