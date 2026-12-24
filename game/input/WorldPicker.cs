using System.Collections.Generic;
using Godot;
using Pets.Rules;

namespace Pets;

// Test the visible scene at press time, without waiting for a physics tick.
internal sealed class WorldPicker(MeadowCamera camera, PlayArea area)
{
    private const float Margin = 0.05f;
    private readonly record struct Region(Node3D Node, TargetKind Kind, Node[] Parts, float Padding);

    private readonly Dictionary<MeshInstance3D, (Node3D Attachment, Transform3D Bind)> _skinned = [];
    private readonly List<Region> _regions = [];
    private Target[] _hits = [];

    internal static bool OnEgg(Camera3D camera, Node3D shell, Vector2 screen)
    {
        if (!shell.IsVisibleInTree() || camera.IsPositionBehind(shell.GlobalPosition)) return false;
        var center = camera.UnprojectPosition(shell.GlobalPosition);
        var radii = new Vector2(
            center.DistanceTo(camera.UnprojectPosition(shell.GlobalPosition + camera.GlobalBasis.X * .47f)),
            center.DistanceTo(camera.UnprojectPosition(shell.GlobalPosition + camera.GlobalBasis.Y * .59f)));
        return ((screen-center)/radii).LengthSquared() <= 1;
    }

    public void Add(Node3D node, TargetKind kind, float padding = Margin)
    {
        var parts = node.FindChildren("*", "MeshInstance3D", true, false);
        Node[] meshes = node is MeshInstance3D ? [node, .. parts] : [.. parts];
        _regions.Add(new(node, kind, meshes, padding));
        _hits = new Target[_regions.Count + 2]; // Include the floor and a moving fruit.
        if (kind != TargetKind.Leaf)
            return;

        // Skinned mesh nodes stay at the skeleton origin. Follow the visible
        // bone attachments, which include changes made by pose modifiers.
        foreach (MeshInstance3D part in parts)
        {
            if (part.GetParent() is not Skeleton3D rig)
                continue;
            string name = part.Name;
            string bone = name.StartsWith("Plush") ? "Body" + name[5..] : "Skull";
            var attachment = rig.GetNode<BoneAttachment3D>(bone);
            _skinned[part] = (attachment, rig.GetBoneGlobalRest(attachment.BoneIdx).AffineInverse());
        }
    }

    private bool Hit(MeshInstance3D mesh, Region region, Vector3 start, Vector3 end)
    {
        if (!mesh.IsVisibleInTree())
            return false;

        var bounds = mesh.GetAabb();
        var padding = Vector3.One * region.Padding / mesh.GlobalBasis.Scale.Abs();
        var transform = _skinned.TryGetValue(mesh, out var skin)
            ? skin.Attachment.GlobalTransform * skin.Bind
            : mesh.GlobalTransform;
        var inverse = transform.AffineInverse();
        var localStart = inverse * start;
        var localEnd = inverse * end;
        // The GLB stores the rounded body and paws as triangle meshes.
        // Keep boxes for thin details such as curved antennae.
        var size = bounds.Size;
        bool rounded = region.Kind == TargetKind.Decoration || region.Kind == TargetKind.Leaf &&
            size[(int)size.MinAxisIndex()] >= size[(int)size.MaxAxisIndex()] * 0.5f;
        if (!rounded && region.Node is not BallBody)
            return new Aabb(bounds.Position - padding, bounds.Size + 2 * padding)
                .IntersectsSegment(localStart, localEnd);

        // A scaled sphere is an ellipsoid. Test its silhouette, including the pick margin.
        var radii = bounds.Size / 2 + padding;
        var center = bounds.GetCenter();
        var closest = Geometry3D.GetClosestPointToSegment(Vector3.Zero,
            (localStart - center) / radii, (localEnd - center) / radii);
        return closest.LengthSquared() <= 1;
    }

    public Target Pick(Vector2 screen, Target selected, out Vector3 ground, Target fruit = default)
    {
        var origin = camera.ProjectRayOrigin(screen);
        var direction = camera.ProjectRayNormal(screen);
        var end = origin + direction * camera.Far;
        System.Array.Clear(_hits);
        int count = 0;
        if (fruit.Kind != TargetKind.None)
            _hits[count++] = fruit;
        foreach (var region in _regions)
        {
            foreach (MeshInstance3D mesh in region.Parts)
            {
                if (!Hit(mesh, region, origin, end))
                    continue;

                _hits[count++] = new Target(region.Kind, region.Node.GetInstanceId());
                break;
            }
        }

        var floor = new Plane(area.GlobalBasis.Y, area.GlobalPosition);
        var point = floor.IntersectsRay(origin, direction);
        ground = point ?? Vector3.Zero;
        if (point.HasValue && OnSurface(ref ground))
            _hits[count] = new Target(TargetKind.Ground, area.GetInstanceId());

        return TargetOrder.Pick(_hits, selected);
    }

    // Only fall back to scenery on a press. It can own a swipe but never a walk.
    public Target Background => new(TargetKind.Background, area.GetInstanceId());

    private bool OnSurface(ref Vector3 point)
    {
        var local = area.ToLocal(point);
        if (area.HasForeground && local.Z > area.HalfSize.Y)
        {
            // Use the nearest open grass for clicks beyond the framing flowers.
            float width = Mathf.Lerp(area.HalfSize.X, area.OpenGrassX,
                Mathf.SmoothStep(area.HalfSize.Y, 3.6f, local.Z));
            local.X = Mathf.Clamp(local.X, -width, width);
            point = area.ToGlobal(local);
            return true;
        }
        return Mathf.Abs(local.X) <= area.HalfSize.X && Mathf.Abs(local.Z) <= area.HalfSize.Y;
    }
}
