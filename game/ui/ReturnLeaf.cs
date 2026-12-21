using Godot;
using Pets.Rules;

namespace Pets;

public partial class ReturnLeaf : TextureButton
{
    private TextureRect _mini = null!;
    private RoutePoint? _last;

    public override void _Ready()
    {
        _mini = GetNode<TextureRect>("Mini");
    }

    internal void Refresh(WorldStage world)
    {
        if (!world.Travel.CanReturn || world.Map.Opened || !GetParent<CanvasLayer>().Visible)
        {
            if (!_last.HasValue) return;
            _last = null;
            _mini.Texture = null;
            Hide();
            return;
        }
        var previous = world.Travel.State.ReturnPath[^1];
        if (previous != _last)
        {
            _mini.Texture = world.Map.Thumbnail(previous);
            _last = previous;
        }
        Show();
    }
}
