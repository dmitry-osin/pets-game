using Godot;
using Pets.Rules;
using System;

namespace Pets;

public partial class PictureFrame : Node3D
{
    private readonly StandardMaterial3D _paper = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new("fff1cb")
    };

    internal Target Target => new(TargetKind.Decoration,GetInstanceId());
    public string Artwork { get; private set; } = "";

    public override void _Ready() => GetNode<MeshInstance3D>("Paper").MaterialOverride = _paper;

    internal void Display(Guid? id, Texture2D? drawing)
    {
        Artwork = id?.ToString() ?? "";
        _paper.AlbedoTexture = drawing;
        _paper.AlbedoColor = drawing != null ? Colors.White : id == null ? new("fff1cb") : new("f2bb79");
    }

    internal bool Hit(Camera3D camera,Vector2 point)
    {
        if (!IsVisibleInTree()) return false;
        Vector3 origin = ToLocal(camera.ProjectRayOrigin(point));
        Vector3 ray = GlobalBasis.Inverse()*camera.ProjectRayNormal(point);
        if (ray.Z >= -.001f) return false;
        float t = (.25f-origin.Z)/ray.Z;
        var hit = origin+ray*t;
        return t>0 && Mathf.Abs(hit.X)<1.32f && Mathf.Abs(hit.Y)<.92f;
    }
}
