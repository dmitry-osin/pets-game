using System.Collections.Generic;
using Godot;

namespace Pets;

// Reuse the gameplay skeleton, its animation library and the original picking volumes.
internal sealed class LeafAges
{
    private readonly Skeleton3D _rig;
    private readonly MeshInstance3D[] _original;
    private readonly uint[] _layers;
    private readonly Node3D _mouth;
    private readonly Vector3 _rest;
    private readonly Dictionary<int, MeshInstance3D> _models = [];
    private readonly LeafPalette _leaf;
    private int _current = 7;
    private float _light;

    public LeafAges(LeafPalette leaf, Node3D model)
    {
        _leaf = leaf;
        _rig = (Skeleton3D)model.FindChild("Skeleton3D",true,false);
        _mouth = (Node3D)model.FindChild("Mouth",true,false);
        _rest = _mouth.Position;
        var list = new List<MeshInstance3D>();
        foreach (MeshInstance3D mesh in model.FindChildren("*","MeshInstance3D",true,false))
            list.Add(mesh);
        _original = list.ToArray();
        _layers = list.ConvertAll(m => m.Layers).ToArray();
    }

    private MeshInstance3D Load(int day)
    {
        if (_models.TryGetValue(day, out var cached)) return cached;
        var source = GD.Load<PackedScene>($"res://leaf/age{day}.glb").Instantiate<Node3D>();
        var part = (MeshInstance3D)source.FindChild("LeafDay*",true,false);
        var skin = new MeshInstance3D {
            Name = "Coat" + day, Mesh = part.Mesh, Skin = part.Skin, Skeleton = ".."
        };
        var mat = (StandardMaterial3D)part.Mesh.SurfaceGetMaterial(0);
        var shader = new ShaderMaterial { Shader = GD.Load<Shader>("res://leaf/Coat.gdshader") };
        shader.SetShaderParameter("base_map",mat.AlbedoTexture);
        shader.SetShaderParameter("normals",mat.NormalTexture);
        ApplyPalette(shader);
        // Projected root and leaf heights on the immutable Surface UVs of bind_study.py.
        shader.SetShaderParameter("antenna", day switch
        {
            1 => new Vector2(1.076f, 1.105f),
            4 => new Vector2(1.296f, 1.365f),
            _ => new Vector2(1.625f, 1.707f)
        });
        shader.SetShaderParameter("newborn", day == 1);
        var sample = (MeshInstance3D)_rig.FindChild("SoftFaceL",true,false);
        var velvet = (StandardMaterial3D)sample.Mesh.SurfaceGetMaterial(0);
        shader.SetShaderParameter("velvet_albedo_map", velvet.AlbedoTexture);
        shader.SetShaderParameter("velvet_normal_map", velvet.NormalTexture);
        shader.SetShaderParameter("velvet_orm", velvet.RoughnessTexture);
        // Match the source atlas density once per form, never slide the nap during growth.
        shader.SetShaderParameter("velvet_scale", Rules.Growth.At(day).Body.Size * 1.09f);
        skin.MaterialOverride = shader;
        source.Free();
        _rig.AddChild(skin);
        _models.Add(day,skin);
        _leaf.GetNodeOrNull<LeafFace>("Face")?.BindAge(skin);
        return skin;
    }

    private void ApplyPalette(ShaderMaterial shader)
    {
        shader.SetShaderParameter("paint", _leaf.Body);
        shader.SetShaderParameter("leaves", _leaf.Leaves);
        shader.SetShaderParameter("stem", _leaf.Stem);
        shader.SetShaderParameter("spring_coat", _leaf.SpringCoat);
    }

    internal void Tint()
    {
        foreach (var mesh in _models.Values)
            ApplyPalette((ShaderMaterial)mesh.MaterialOverride);
    }

    private void Light(int day, float value)
    {
        if (day == 7)
        {
            foreach (var mesh in _original)
                mesh.SetInstanceShaderParameter("age_light", value);
        }
        else
            _models[day].SetInstanceShaderParameter("age_light", value);
        _light = value;
    }

    private Vector3 Mouth(int day)
    {
        if (day == 7) return _rest;
        // Lip centres in the same rig space as bind_study.py (Y up in Godot).
        Vector3 lips = day switch
        {
            1 => new(-.559f,.754f,.865f),
            4 => new(-.422f,.828f,1.048f),
            _ => new(-.380f,.836f,.977f)
        };
        return _rig.GetBoneGlobalRest(_rig.FindBone("Skull")).AffineInverse() * lips;
    }

    internal void Show(Rules.Growth growth, float reveal, LeafGrowthPose pose)
    {
        int day = growth.Stage * 3 - 2;
        float light = 0;
        if (growth.Magic && reveal < 1)
        {
            // A single, luminous silhouette avoids a second pair of eyes at the cut.
            light = 1 - Mathf.SmoothStep(.07f,.46f,Mathf.Abs(reveal-.5f));
            if (reveal < .5f) day -= 3;
        }
        if (_current != day)
        {
            if (_light > 0) Light(_current, 0);
            if (_current != 7) _models[_current].Visible = false;
            for (int i=0; i<_original.Length; i++)
                _original[i].Layers = day == 7 ? _layers[i] : 0;
            if (day != 7) Load(day).Visible = true;
            pose.WavePaw = day == 7 ? null : (MeshInstance3D)_rig.FindChild("Foot01L",true,false);
            _mouth.Position = Mouth(day);
            _current = day;
        }
        if (_light != light) Light(day,light);
    }
}
