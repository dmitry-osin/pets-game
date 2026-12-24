using Godot;

namespace Pets;

// Two curved pearl valves. Each opens around its own top hinge, away from the face.
internal sealed class ChrysalisView
{
    private readonly Node3D[] _hinges = [new(),new()];
    private readonly ShaderMaterial _silk = new()
    {
        Shader=GD.Load<Shader>("res://change/Pearl.gdshader")
    };
    internal Node3D Root { get; } = new() { Name="Chrysalis", Visible=false };

    internal ChrysalisView(Node3D stage, ToySets toys)
    {
        stage.AddChild(Root);
        for (int i=0;i<2;i++)
        {
            int side=i*2-1;
            var hinge=_hinges[i];
            Root.AddChild(hinge);
            hinge.Position=Vector3.Up*1.13f;
            var mesh=new ImmediateMesh();
            mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            for (int row=0;row<32;row++)
            for (int col=0;col<24;col++)
            {
                Vertex(row,col); Vertex(row+1,col); Vertex(row+1,col+1);
                Vertex(row,col); Vertex(row+1,col+1); Vertex(row,col+1);
            }
            mesh.SurfaceEnd();
            hinge.AddChild(new MeshInstance3D { Mesh=mesh, MaterialOverride=_silk,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
            for (int j=1;j<24;j++)
            {
                float t=j*Mathf.Pi/24;
                var bead=toys.Orb(hinge,"ffe099",Point(t,Mathf.Pi*.43f),new(.038f,.16f,.038f));
                bead.Rotation=new(0,0,side*(t-Mathf.Pi*.5f));
            }

            Vector3 Point(float t,float a)
            {
                float r=.92f*Mathf.Sin(t)*(1-.18f*Mathf.Cos(t));
                return new(side*r*Mathf.Sin(a),1.13f*(Mathf.Cos(t)-1),r*Mathf.Cos(a));
            }

            void Vertex(int row,int col)
            {
                var p=Point(row*Mathf.Pi/32,col*Mathf.Pi/24);
                mesh.SurfaceSetNormal((p+Vector3.Up*1.13f).Normalized());
                mesh.SurfaceAddVertex(p);
            }
        }
    }

    internal void Pose(float form,float open,float pulse)
    {
        Root.Visible=form>0 && open<1;
        if (!Root.Visible) return;
        Root.Scale=Vector3.One*(1+.012f*pulse);
        for (int i=0;i<2;i++)
        {
            float side=i==0 ? -1 : 1;
            _hinges[i].Rotation=new(0,0,side*open*1.19f);
            _hinges[i].Position=new(side*open*.74f,1.13f,-.64f*open);
        }
        _silk.SetShaderParameter("strength", (.94f+.06f*pulse)*form*(1-open));
        Root.Scale *= .9f*Mathf.Max(.001f,form);
    }
}
