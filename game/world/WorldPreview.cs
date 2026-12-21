using Godot;
using Pets.Rules;

namespace Pets;

// Read-only projection. Neither the title nor a miniature owns a second clock or route.
internal sealed class WorldPreview
{
    internal RoutePoint Here { get; private set; }
    internal DayPhase Phase { get; private set; }
    internal MeadowPoint Ball { get; private set; }
    internal BasketSnapshot Basket { get; private set; }

    internal void Refresh(WorldSnapshot state)
    {
        Here = state.Route.Origin;
        Phase = WorldClock.PhaseAt(state.ActiveSeconds);
        Ball = state.Ball;
        Basket = state.Basket;
    }

    internal void LightWindows(Node3D cottage, bool inside = false) =>
        Windows(cottage, Phase == DayPhase.Evening ? 1.65f : 0, inside);

    internal static void Windows(Node3D cottage, float energy, bool inside = false)
    {
        var glow = cottage.GetNodeOrNull<Node3D>("WindowLight");
        if (glow == null)
        {
            if (energy <= 0) return;
            glow = new Node3D { Name = "WindowLight" };
            cottage.AddChild(glow);
            foreach (var room in new[] { Location.Bedroom, Location.Kitchen, Location.Studio })
            {
                bool top = room == Location.Bedroom;
                var center = !inside
                    ? new Vector3(top ? 0 : room == Location.Kitchen ? -6.39f : 6.39f,
                        top ? 11.21f : 4.93f, top ? 5.85f : 5.04f)
                    : cottage.GetNode<Node3D>($"Interior/{room}Set").Position + new Vector3(0,3.43f,-3.43f);
                glow.AddChild(new OmniLight3D
                {
                    Position = center, LightColor = new("ffbc48"),
                    OmniRange = (inside ? 5.4f : 4.2f) * cottage.Scale.X
                });
            }
        }
        glow.Visible = energy > 0;
        for (int i = 0; i < glow.GetChildCount(); i++)
            glow.GetChild<OmniLight3D>(i).LightEnergy = energy;
    }
}
