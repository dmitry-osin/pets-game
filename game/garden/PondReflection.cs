using Godot;

namespace Pets;

// A small, live mirror on the water. Only the pet is in this camera's mask.
// The viewport never renders the water sampling it, or a second copy of the world.
internal sealed class PondReflection
{
    private const uint PetLayer = 1u<<17;
    private readonly SubViewport _view;
    private readonly Camera3D _camera;
    private readonly MeshInstance3D _surface;
    private readonly ShaderMaterial _mirror;
    private readonly Node3D _head;

    internal PondReflection(Node3D owner,Node3D pet)
    {
        var model = pet.GetNode<Node3D>("Model");
        _head = (Node3D)model.FindChild("Head",true,false);
        foreach (MeshInstance3D part in model.FindChildren("*","MeshInstance3D",true,false))
            part.Layers |= PetLayer;
        _view = new SubViewport { Name="MirrorView", Size=new(160,160), TransparentBg=true,
            HandleInputLocally=false, GuiDisableInput=true, RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled };
        owner.AddChild(_view);
        _camera = new Camera3D { Projection=Camera3D.ProjectionType.Orthogonal, Size=2.24f, CullMask=PetLayer };
        _view.AddChild(_camera);
        _mirror = new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;
            uniform sampler2D portrait : filter_linear, repeat_disable;
            uniform float remaining;
            void fragment() {
                vec2 uv = vec2(UV.x,1.0-UV.y);
                uv.x += sin(uv.y*46.0+remaining*7.0)*0.014;
                vec4 leaf = texture(portrait,uv);
                float edge = 1.0-smoothstep(0.27,0.5,length(UV-0.5));
                float fade = smoothstep(0.0,0.42,remaining)*(1.0-smoothstep(2.0,2.45,remaining));
                ALBEDO = mix(leaf.rgb,vec3(0.07,0.6,0.85),0.19);
                ALPHA = leaf.a*edge*fade*0.68;
            }
            """ } };
        _mirror.SetShaderParameter("portrait",_view.GetTexture());
        _surface = new MeshInstance3D { Name="Reflection", Mesh=new PlaneMesh { Size=new(1.48f,1.24f), Material=_mirror },
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        owner.AddChild(_surface);
    }

    internal void Update(float remaining,Vector3 nose)
    {
        _surface.Visible = remaining>0;
        if (remaining<=0) return;
        _surface.Position = new(.43f+Mathf.Clamp(nose.X*.13f,-.27f,.27f),.296f,.98f);
        _camera.GlobalPosition = _head.GlobalPosition + new Vector3(0,.21f,3);
        _mirror.SetShaderParameter("remaining",remaining);
        _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
}
