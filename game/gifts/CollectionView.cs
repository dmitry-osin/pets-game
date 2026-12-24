using Godot;
using Pets.Rules;

namespace Pets;

// Change only decoration on the original interaction nodes, including in the cutaway.
internal sealed class CollectionView(WorldStage world)
{
    internal Outfit Wear { get; private set; }
    private LocationView? _room;
    private bool _visible;
    private Vector3 _at;
    private BallBody Ball => world.Layout.Resolve(Location.Meadow).Ball!;

    internal static void Pattern(MeshInstance3D mesh,int id)
    {
        if (id==0) { if(mesh.MaterialOverride is ShaderMaterial) mesh.MaterialOverride=null; return; }
        if(mesh.MaterialOverride is ShaderMaterial old && old.GetShaderParameter("style").AsInt32()==id) return;
        var mat=new ShaderMaterial { Shader=GD.Load<Shader>("res://gifts/Pattern.gdshader") };
        mat.SetShaderParameter("style",id);
        mesh.MaterialOverride=mat;
    }

    internal static void Bedroom(Node3D room,MeshInstance3D quilt,Outfit wear)
    {
        // A whole-mesh override would cover the raised embroidery as well.
        const string key="gift_quilt_original";
        if (!wear.Quilt && quilt.HasMeta(key))
        {
            var originals=quilt.GetMeta(key).AsGodotArray();
            for(int i=0;i<originals.Count;i++)
                quilt.SetSurfaceOverrideMaterial(i,originals[i].As<Material>());
            quilt.RemoveMeta(key);
        }
        if (wear.Quilt && !quilt.HasMeta(key))
        {
            var originals=new Godot.Collections.Array();
            var cloth=new ShaderMaterial { Shader=GD.Load<Shader>("res://gifts/Pattern.gdshader") };
            cloth.SetShaderParameter("style",4);
            var thread=new StandardMaterial3D {
                Transparency=BaseMaterial3D.TransparencyEnum.Alpha,AlbedoColor=Colors.Transparent };
            for(int i=0;i<quilt.Mesh.GetSurfaceCount();i++)
            {
                bool embroidery=quilt.Mesh.SurfaceGetMaterial(i)?.ResourceName is "Pets_Stitch" or "Pets_Cloud";
                originals.Add(quilt.GetSurfaceOverrideMaterial(i));
                quilt.SetSurfaceOverrideMaterial(i,embroidery ? thread : cloth);
            }
            quilt.SetMeta(key,originals);
        }
        room.GetNode<NightLight>("Lantern").Moon(wear.Lamp);
        var rug=room.GetNodeOrNull<Node3D>("LeafRug");
        if (rug==null && wear.Rug)
        {
            rug=new() { Name="LeafRug",Position=new(0,.085f,-.55f),Scale=new(1.68f,1,1.41f) };
            room.AddChild(rug);
            var t=new ToySets(rug);
            t.Orb(rug,"529659",Vector3.Zero,new(3.92f,.045f,2.38f));
            t.Orb(rug,"95cc54",Vector3.Up*.02f,new(3.75f,.043f,2.23f));
            t.Orb(rug,"f5e488",Vector3.Up*.04f,new(3.8f,.029f,.085f));
            for(int i=-1;i<=1;i++)
            for(int j=-1;j<=1;j+=2)
                t.Orb(rug,"f5e488",new(i*.77f,.036f,j*.38f),new(1.11f,.019f,.05f)).Rotation=new(0,-j*.76f,0);
        }
        if (rug!=null) rug.Visible=wear.Rug;
    }

    internal void Apply(Outfit wear)
    {
        if (Wear==wear) return;
        Wear=wear;
        Ball.Dress(wear.Ball);
        world.Bed.DressRoom(wear);
    }

    internal void Preview(int item,Outfit wear)
    {
        Apply(wear);
        _room=world.Layout.Resolve(item<=3 ? Location.Meadow : Location.Bedroom);
        _visible=_room.Visible;
        _room.Show();
        _at=item<=3 ? Ball.GlobalPosition : item==4 ? world.Bed.GlobalPosition+Vector3.Up*.92f :
            item==5 ? _room.ToGlobal(new(0,0,-.55f)) : _room.ToGlobal(new(2.12f,1.3f,-3.22f));
        if(item==6) world.Bed.GetNode<NightLight>("../Lantern").Display(true,false,1);
    }

    internal void Frame(Camera3D camera,int item)
    {
        var offset=item<=3 ? new Vector3(0,.84f,2.8f) : item==5 ? new(0,7.8f,5) : new(0,2.3f,6.9f);
        camera.LookAtFromPosition(_at+offset,_at);
    }

    internal void Close(Outfit wear)
    {
        if (_room!=null) _room.Visible=_visible;
        _room=null;
        Apply(wear);
        world.Bed.GetNode<NightLight>("../Lantern").Display(world.Bed.State.LampOn,false,1);
    }
}
