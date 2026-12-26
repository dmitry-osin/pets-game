using Godot;

namespace Pets;

// Matching open rims pivot above the sleeper. Forming silk never shrinks through the body.
internal sealed class ChrysalisView
{
    private readonly MeshInstance3D[] _hinges;
    private readonly ShaderMaterial _silk = new()
    {
        Shader=GD.Load<Shader>("res://change/Pearl.gdshader")
    };
    internal Node3D Root { get; } = new() { Name="Chrysalis", Visible=false };

    internal ChrysalisView(Node3D stage)
    {
        stage.AddChild(Root);
        var shell=GD.Load<PackedScene>("res://change/chrysalis.glb").Instantiate<Node3D>();
        Root.AddChild(shell);
        _hinges=[shell.GetNode<MeshInstance3D>("LeftValve"),shell.GetNode<MeshInstance3D>("RightValve")];
        foreach (var valve in _hinges)
        {
            valve.MaterialOverride=_silk;
            valve.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    internal void Pose(float form,float open,float pulse)
    {
        Root.Visible=form>0 && open<1;
        if (!Root.Visible) return;
        Root.Scale=Vector3.One*(1+.008f*pulse);
        for (int i=0;i<2;i++)
        {
            float side=i==0 ? -1 : 1;
            _hinges[i].Rotation=new(0,0,side*open*1.03f);
            _hinges[i].Position=new(side*open*.42f,1.36f,-.14f*open);
        }
        _silk.SetShaderParameter("strength",(.95f+.05f*pulse)*form*(1-open));
    }
}
