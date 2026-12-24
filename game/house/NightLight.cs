using Godot;

namespace Pets;

public partial class NightLight : Node3D
{
    private readonly OmniLight3D _bulb = new()
    {
        Name = "Glow", LightColor = new("ffb24e"), Position = new(0, 1.94f, .52f),
        ShadowEnabled = false, LightEnergy = 0
    };
    private readonly Node3D _stars = new() { Name = "Stars", Visible = false };
    private StandardMaterial3D _spots = null!, _shine = null!;
    private float _time, _level;
    internal Vector3 Star => _stars.ToGlobal(new(-.74f, 3.46f, 0));

    public override void _Ready()
    {
        var mushroom = GetNode<MeshInstance3D>("Model/Toadstool");
        for (int i = 0; i < mushroom.Mesh.GetSurfaceCount(); i++)
        {
            if (mushroom.Mesh.SurfaceGetMaterial(i) is not StandardMaterial3D mat ||
                mat.ResourceName != "Pets_Glow") continue;
            _spots = (StandardMaterial3D)mat.Duplicate();
            _spots.EmissionEnabled = true;
            _spots.Emission = new("ffd568");
            mushroom.SetSurfaceOverrideMaterial(i, _spots);
        }
        // Lights do not inherit their range from the scaled-down house.
        _bulb.OmniRange = 4.1f * GlobalBasis.X.Length();
        AddChild(_bulb);
        AddChild(_stars);
        _shine = new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        var shape = StarMesh();
        Vector2[] points = [new(-5.6f,3.3f),new(-4.99f,3.85f),new(-4.54f,2.88f),
            new(-3.74f,3.44f),new(-.74f,3.46f),new(.16f,3.86f),new(.88f,3.02f),new(1.47f,3.61f)];
        for (int i = 0; i < points.Length; i++)
            _stars.AddChild(new MeshInstance3D
            {
                Mesh = shape, MaterialOverride = _shine,
                Position = new(points[i].X,points[i].Y,0), Rotation = new(0,0,i*.7f),
                Scale = Vector3.One * (.15f + i%3*.052f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        Display(false, false, 1);
    }

    private static ImmediateMesh StarMesh()
    {
        static Vector3 Tip(int i) => new Vector3(Mathf.Sin(i*Mathf.Tau/10),Mathf.Cos(i*Mathf.Tau/10),0)
            * (i%2 == 0 ? 1 : .47f);
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 10; i++)
        {
            mesh.SurfaceAddVertex(Vector3.Zero);
            mesh.SurfaceAddVertex(Tip(i));
            mesh.SurfaceAddVertex(Tip(i+1));
        }
        mesh.SurfaceEnd();
        return mesh;
    }

    private Node3D? _moon;
    private StandardMaterial3D? _ivory;

    internal void Moon(bool enabled)
    {
        if (enabled && _moon==null)
        {
            _moon=new() { Name="Moon",Position=new(0,1.93f,.52f) };
            AddChild(_moon);
            var baseParts=new ToySets(_moon);
            baseParts.Disc(_moon,"b97845",new(0,-1.36f,-.5f),new(1.38f,1.05f,1.21f));
            baseParts.Disc(_moon,"edb759",new(0,-.76f,-.5f),new(1.67f,.18f,1.5f));
            baseParts.Disc(_moon,"579d78",new(0,-.63f,-.37f),new(.91f,.13f,.78f));
            baseParts.Orb(_moon,"ffd258",new(0,-1.27f,.115f),Vector3.One*.215f);
            _ivory=new() { AlbedoColor=new("fff186"),EmissionEnabled=true,Emission=new("ffbc50") };
            var t=new ToySets(_moon);
            for (int i=0;i<25;i++)
            {
                float u=i/24f, a=Mathf.Lerp(1.15f,5.13f,u);
                var at=new Vector3(.43f*Mathf.Cos(a),.43f*Mathf.Sin(a),0);
                t.Orb(_moon,"fff186",at,Vector3.One*(.065f+.39f*Mathf.Sin(Mathf.Pi*u))).MaterialOverride=_ivory;
            }
            t.Orb(_moon,"ffc635",new(.19f,.04f,0),Vector3.One*.21f);
        }
        GetNode<Node3D>("Model/Toadstool").Visible=!enabled;
        if (_moon!=null) _moon.Visible=enabled;
    }

    internal void Display(bool on, bool dim, float dt)
    {
        _level = Mathf.MoveToward(_level, on ? dim ? .28f : 1 : 0, 3*dt);
        _bulb.LightEnergy = 2.4f * _level * GlobalBasis.X.Length();
        if (_ivory!=null) _ivory.EmissionEnergyMultiplier=1.6f*_level;
        _spots.EmissionEnergyMultiplier = 2.2f * _level;
        _stars.Visible = _level > 0;
        if (!_stars.Visible) return;
        _time += dt;
        _stars.Position = new(.13f*Mathf.Sin(_time), .09f*Mathf.Cos(_time*1.35f), -.94f);
        _shine.AlbedoColor = new(1.65f,1.3f,.44f,_level*(.85f+.11f*Mathf.Sin(_time*2)));
    }
}
