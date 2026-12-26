using Godot;

namespace Pets;

// The live transformation and its book replay use the same local footprint.
internal sealed class LeafCradle
{
    private readonly Node3D _cradle=new() { Name="LeafCradle" };

    internal LeafCradle(Node3D scene)
    {
        scene.AddChild(_cradle);
        var leaf = GroveArt.Load("cradle");
        _cradle.AddChild(leaf);
        var blade = leaf as MeshInstance3D ?? leaf.GetNode<MeshInstance3D>("Cradle");
        var paint = (StandardMaterial3D)blade.Mesh.SurfaceGetMaterial(0);
        var surface = new ShaderMaterial { Shader = GD.Load<Shader>("res://grove/Cradle.gdshader") };
        surface.SetShaderParameter("leaf_map",paint.AlbedoTexture);
        blade.MaterialOverride = surface;
    }

    internal void Hide() => _cradle.Hide();

    internal void Pose(float seconds,Node3D actor,Vector3 tip,float climb=1)
    {
        _cradle.Visible=seconds<9;
        if (!_cradle.Visible) return;
        // The pad rests under the same local footprint throughout the curl.
        float fade = Mathf.SmoothStep(7.85f,9,seconds);
        var rest = actor.GlobalTransform * new Vector3(.59f,-.974f,-.735f);
        var turn = actor.Quaternion * new Quaternion(Vector3.Up,.59f);
        _cradle.Position = (tip+new Vector3(.33f,-.58f,-.42f)).Lerp(rest,Mathf.SmoothStep(.86f,1,climb))
            + Vector3.Down*(.22f*fade);
        _cradle.Quaternion = new Quaternion(Vector3.Up,.59f).Slerp(turn,climb);
        _cradle.Scale = Vector3.One*Mathf.Max(.001f,Mathf.SmoothStep(0,2.7f,seconds)*(1-fade));
    }
}
