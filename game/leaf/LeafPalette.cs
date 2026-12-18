using System.Collections.Generic;
using Godot;

namespace Pets;

public partial class LeafPalette : Node3D
{
    [Export] public Color Body { get; set; } = new("bbe941");
    [Export] public Color Belly { get; set; } = new("ffe7ac");
    [Export] public Color Feet { get; set; } = new("ffcb4e");
    [Export] public Color Stem { get; set; } = new("90c328");
    [Export] public Color Leaves { get; set; } = new("b3dc30");
    [Export] public Color Petals { get; set; } = new("fff2cd");
    [Export] public Color Pollen { get; set; } = new("ffb411");
    [Export] public Color Iris { get; set; } = new("fdb84b");
    [Export] public Color Blush { get; set; } = new("ff7181");

    private readonly Dictionary<string, StandardMaterial3D> _materials = new();

    public override void _Ready()
    {
        foreach (MeshInstance3D part in GetNode("Model").FindChildren("*", "MeshInstance3D", true, false))
            Bind(part);

        Apply();
    }

    private void Bind(MeshInstance3D part)
    {
        for (int slot = 0; slot < part.Mesh.GetSurfaceCount(); slot++)
        {
            var source = (StandardMaterial3D)part.Mesh.SurfaceGetMaterial(slot);
            string name = source.ResourceName;
            if (name != "Glint" && ColorFor(name) is null)
                continue;

            // Multiple parts share a tint within this pet, never across scene instances.
            if (!_materials.TryGetValue(name, out var local))
            {
                local = (StandardMaterial3D)source.Duplicate();
                if (name == "Glint")
                {
                    local.EmissionEnabled = true;
                    local.Emission = new Color("fff7dc");
                }
                if (name is nameof(Body) or nameof(Belly) or nameof(Leaves))
                {
                    local.RimEnabled = true;
                    local.Rim = 0.29f;
                    local.RimTint = 0.45f;
                }
                _materials.Add(name, local);
            }
            part.SetSurfaceOverrideMaterial(slot, local);
        }
    }

    public void Apply()
    {
        foreach (var (name, material) in _materials)
            if (ColorFor(name) is Color color)
                material.AlbedoColor = color;
    }

    private Color? ColorFor(string name) => name switch
    {
        nameof(Body) => Body,
        nameof(Belly) => Belly,
        nameof(Feet) => Feet,
        nameof(Stem) => Stem,
        nameof(Leaves) => Leaves,
        nameof(Petals) => Petals,
        nameof(Pollen) => Pollen,
        nameof(Iris) => Iris,
        nameof(Blush) => Blush,
        _ => null
    };
}
