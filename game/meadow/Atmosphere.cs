using Godot;

namespace Pets;

public partial class Atmosphere : Node3D
{
    private static readonly StringName Drift = "drift";
    private Node3D _clouds = null!;
    private MeshInstance3D _grass = null!;
    private double _time;

    public override void _Ready()
    {
        _clouds = GetNode<Node3D>("Clouds");
        _grass = GetNode<MeshInstance3D>("Grass");
    }

    public override void _Process(double delta)
    {
        // Keep both motions on the meadow clock so a pause freezes the light too.
        _time += delta;
        _clouds.Position = Vector3.Right * (float)(1.6 * System.Math.Sin(_time * 0.055));
        _grass.SetInstanceShaderParameter(Drift, (float)(0.12 * System.Math.Sin(_time * 0.61)));
    }
}
