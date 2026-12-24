using System.Collections.Generic;
using Godot;

namespace Pets;

public partial class LeafPalette : Node3D
{
    private static readonly Color DefaultBody = new("bbe941");
    [Export] public Color Body { get; set; } = DefaultBody;
    private static readonly Color DefaultBelly = new("ffe7ac");
    [Export] public Color Belly { get; set; } = DefaultBelly;
    private static readonly Color DefaultFeet = new("ffcb4e");
    [Export] public Color Feet { get; set; } = DefaultFeet;
    private static readonly Color DefaultStem = new("90c328");
    [Export] public Color Stem { get; set; } = DefaultStem;
    private static readonly Color DefaultLeaves = new("b3dc30");
    [Export] public Color Leaves { get; set; } = DefaultLeaves;
    private static readonly Color DefaultPetals = new("fff2cd");
    [Export] public Color Petals { get; set; } = DefaultPetals;
    private static readonly Color DefaultPollen = new("ffb411");
    [Export] public Color Pollen { get; set; } = DefaultPollen;
    private static readonly Color DefaultIris = new("fdb84b");
    [Export] public Color Iris { get; set; } = DefaultIris;
    private static readonly Color DefaultBlush = new("ff7181");
    [Export] public Color Blush { get; set; } = DefaultBlush;

    private readonly Dictionary<(bool Textured, bool Face, bool Feet), ShaderMaterial> _materials = new();

    public override void _Ready()
    {
        var shader = GD.Load<Shader>("res://leaf/LeafPalette.gdshader");
        var weights = GD.Load<Texture2D>("res://leaf/palette.png");
        foreach (MeshInstance3D part in GetNode("Model").FindChildren("*", "MeshInstance3D", true, false))
        {
            for (int slot = 0; slot < part.Mesh.GetSurfaceCount(); slot++)
            {
                var source = (StandardMaterial3D)part.Mesh.SurfaceGetMaterial(slot);
                if (source.ResourceName is not ("LeafSpring" or "Fleece"))
                    continue;

                string name = part.Name;
                var key = (source.AlbedoTexture != null, name.StartsWith("SoftFace"), name.StartsWith("Foot"));
                if (!_materials.TryGetValue(key, out var local))
                {
                    local = Bind(source, shader, weights, key);
                    _materials.Add(key, local);
                }
                part.SetSurfaceOverrideMaterial(slot, local);
            }
        }
        Apply();
    }

    private static ShaderMaterial Bind(StandardMaterial3D source, Shader shader, Texture2D weights,
        (bool Textured, bool Face, bool Feet) role)
    {
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("textured", role.Textured);
        material.SetShaderParameter("face", role.Face);
        material.SetShaderParameter("feet", role.Feet);
        material.SetShaderParameter("eye_light", role.Face && role.Textured ? 0.55f : 0f);
        material.SetShaderParameter("rim_strength", role.Feet ? 0f : 0.12f);
        if (role.Textured)
        {
            material.SetShaderParameter("weights", weights);
            material.SetShaderParameter("albedo_map", source.AlbedoTexture);
            material.SetShaderParameter("normal_map", source.NormalTexture);
            material.SetShaderParameter("orm", source.RoughnessTexture);
        }
        return material;
    }

    internal void SetVariant(Rules.LeafColor color)
    {
        (Body,Leaves,Stem) = color switch
        {
            Rules.LeafColor.Summer => (new Color("56ce99"),new Color("64df8a"),new Color("279e70")),
            Rules.LeafColor.Autumn => (new Color("ffbe51"),new Color("ff9951"),new Color("b87633")),
            _ => (DefaultBody,DefaultLeaves,DefaultStem)
        };
        Apply();
    }

    public void Apply()
    {
        SetTint(nameof(Body), Body, DefaultBody);
        SetTint(nameof(Belly), Belly, DefaultBelly);
        SetTint(nameof(Feet), Feet, DefaultFeet);
        SetTint(nameof(Stem), Stem, DefaultStem);
        SetTint(nameof(Leaves), Leaves, DefaultLeaves);
        SetTint(nameof(Petals), Petals, DefaultPetals);
        SetTint(nameof(Pollen), Pollen, DefaultPollen);
        SetTint(nameof(Iris), Iris, DefaultIris);
        SetTint(nameof(Blush), Blush, DefaultBlush);
    }

    private void SetTint(string name, Color color, Color original)
    {
        color.A = color.IsEqualApprox(original) ? 0f : 1f;
        foreach (var material in _materials.Values)
            material.SetShaderParameter(name, color);
    }
}
