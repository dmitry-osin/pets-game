using Godot;
using System.Collections.Generic;

namespace Pets;

// Keep imported resources pristine. Each world shares one finish per source,
// including fruit that appears later or changes its bite stage.
internal sealed class DaySurfaces
{
    private readonly Dictionary<StandardMaterial3D, StandardMaterial3D> _copies = [];
    private readonly List<Finish> _finishes = [];
    private readonly HashSet<ShaderMaterial> _plush = [];
    private static readonly StringName Rim = "rim_strength";
    private WorldStage? _world;
    private float _dusk;

    private readonly record struct Finish(StandardMaterial3D Material, float Day, float Evening, float Specular)
    {
        public void Apply(float dusk)
        {
            if (Day != Evening)
                Material.Roughness = Mathf.Lerp(Day,Evening,dusk);
            Material.MetallicSpecular = Specular * Mathf.Lerp(.635f,.52f,dusk);
        }
    }

    internal void Bind(WorldStage world)
    {
        _world = world;
        foreach (var root in new Node[] { world.Pet, world.Layout, world.GetNode("Meadow") })
        foreach (MeshInstance3D part in root.FindChildren("*","MeshInstance3D",true,false))
            BindPart(part,initial:true);
        world.GetTree().NodeAdded += Added;
    }

    internal void Unbind()
    {
        if (_world == null) return;
        _world.GetTree().NodeAdded -= Added;
        _world = null;
    }

    private void Added(Node node)
    {
        if (node is MeshInstance3D part && _world != null && _world.IsAncestorOf(part)
            && part.GetViewport() == _world.GetViewport())
            BindPart(part,initial:false);
    }

    private void BindPart(MeshInstance3D part, bool initial)
    {
        if (part.Mesh == null || part.Name == "Soil") return; // Wetness owns its roughness.
        int count = part.Mesh.GetSurfaceCount();
        for (int i = 0; i < count; i++)
        {
            var source = part.GetActiveMaterial(i);
            if (source is ShaderMaterial shader && initial &&
                shader.Shader?.ResourcePath == "res://leaf/LeafPalette.gdshader" &&
                shader.GetShaderParameter(Rim).AsSingle() > 0 && _plush.Add(shader))
                shader.SetShaderParameter(Rim,.054f);
            if (source is not StandardMaterial3D paint) continue;
            bool local = paint.ResourcePath.Length == 0;
            if (local && !initial) continue;
            if (!_copies.TryGetValue(paint,out var finish))
            {
                if (!Opaque(paint)) continue;
                // Existing local overrides include ripening fruit. Preserve their live albedo.
                finish = local ? paint : (StandardMaterial3D)paint.Duplicate();
                _copies.Add(paint,finish);
                // A reattached WorldStage already has these overrides on its meshes.
                if (!local) _copies.Add(finish,finish);
                float r = paint.Roughness;
                float evening = Mathf.Max(r,r < .39f ? .64f : .86f);
                float day = (Mathf.Max(r,r < .39f ? .52f : .73f) + evening) * .5f;
                var entry = new Finish(finish,day,evening,paint.MetallicSpecular);
                entry.Apply(_dusk);
                _finishes.Add(entry);
            }
            if (finish == paint) continue;
            if (part.MaterialOverride != null) part.MaterialOverride = finish;
            else part.SetSurfaceOverrideMaterial(i,finish);
        }
    }

    private static bool Opaque(StandardMaterial3D paint)
    {
        if (paint.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded ||
            paint.Transparency != BaseMaterial3D.TransparencyEnum.Disabled ||
            paint.EmissionEnabled || paint.Metallic > .25f) return false;
        string id = paint.ResourceName.ToLowerInvariant();
        return !id.Contains("glass") && !id.Contains("eye") && !id.Contains("dew")
            && !id.Contains("water") && !id.Contains("glint") && !id.Contains("stream");
    }

    internal void SetDusk(float dusk)
    {
        if (dusk == _dusk) return;
        _dusk = dusk;
        foreach (var finish in _finishes) finish.Apply(dusk);
        foreach (var shader in _plush) shader.SetShaderParameter(Rim,Mathf.Lerp(.054f,.0384f,dusk));
    }
}
