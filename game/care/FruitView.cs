using Godot;
using Pets.Rules;

namespace Pets;

public partial class FruitView : Node3D
{
    public FruitKind Kind { get; private set; }
    public int Remaining { get; private set; }
    public bool Peeled { get; private set; }
    internal float RestHeight { get; private set; }
    internal FallingFruit? Flight { get; set; }
    private Node3D[] _rind = [];

    public void Show(FruitKind kind, int left, bool peeled)
    {
        if (GetChildCount() == 0 || Kind != kind)
        {
            foreach (Node old in GetChildren()) old.Free();
            Kind = kind;
            var model = FruitLibrary.Model(kind).Instantiate<Node3D>();
            var parts = new System.Collections.Generic.List<Node3D>();
            foreach (Node3D part in model.GetChildren())
            {
                part.Owner = null;
                model.RemoveChild(part);
                AddChild(part);
                if (part.Name.ToString().StartsWith("Peel") && part.Name != "Peeled") parts.Add(part);
            }
            model.Free();
            _rind = parts.ToArray();
        }
        Remaining = left;
        Peeled = peeled;
        RestHeight = 0;
        int taken = FruitCatalog.Get(kind).Bites - left;
        foreach (Node3D part in GetChildren())
        {
            string name = part.Name;
            part.Visible = name switch
            {
                "Whole" or "Detail" or "Glow" or "Fleck" => taken == 0,
                "Peeled" or "Slice" => taken == 0 && peeled,
                _ when name.StartsWith("Peel") => !peeled,
                _ when name.StartsWith("Bite") => name == $"Bite{taken}",
                _ => true
            };
            if (part.Visible && part is MeshInstance3D mesh)
                RestHeight = Mathf.Max(RestHeight, -(part.Transform * mesh.GetAabb()).Position.Y);
        }
    }

    // Fit a whole fruit to its branch or seed packet, including the peel.
    internal float Fit(float width)
    {
        Aabb? bounds = null;
        foreach (var child in GetChildren())
        {
            if (child is not MeshInstance3D { Visible: true } mesh) continue;
            var part = mesh.Transform * mesh.GetAabb();
            bounds = bounds?.Merge(part) ?? part;
        }
        var span = bounds.GetValueOrDefault().Size;
        return width / Mathf.Max(.1f, Mathf.Max(span.X, span.Y));
    }

    internal void OpenRind()
    {
        Show(Kind, Remaining, true);
        for (int i = 0; i < _rind.Length; i++)
        {
            var skin = _rind[i];
            skin.Show();
            float side = i is 1 or 2 ? -1 : 1;
            var away = new Vector3(.21f * side, -.12f, i < 2 ? -.14f : .14f);
            if (i == 4) away = Vector3.Up * .22f;
            if (Kind == FruitKind.Banana)
                away = new Vector3(side * .18f, -.19f, i == 0 ? .12f : -.12f);
            var tween = skin.CreateTween().SetParallel();
            tween.TweenProperty(skin,"position",away,.32);
            tween.TweenProperty(skin,"rotation:z",-.9f*side,.32);
            tween.TweenProperty(skin,"scale",Vector3.One*.02f,.21).SetDelay(.13);
            tween.Chain().TweenCallback(Callable.From(skin.Hide));
        }
    }
}
