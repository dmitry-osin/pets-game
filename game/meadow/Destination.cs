using Godot;

namespace Pets;

// A single patch of grass and four-point glints anchored to the selected ground.
public partial class Destination : MeshInstance3D
{
    private readonly ImmediateMesh _patch = new();
    private float _time;

    public override void _Ready() => Mesh = _patch;

    public void ShowAt(Vector3 point)
    {
        GlobalPosition = point;
        GetNode<MeadowAudio>("../MeadowAudio").PlayAt("spark", point);
        _time = 0;
        Show();
        DrawPatch();
    }

    public override void _Process(double delta)
    {
        if (!Visible)
            return;

        _time += (float)delta;
        DrawPatch();
    }

    private void DrawPatch()
    {
        _patch.ClearSurfaces();
        _patch.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        var y = Vector3.Up * 0.016f;
        float radius = 0.27f + 0.022f * Mathf.Sin(_time * 4);
        _patch.SurfaceSetColor(new Color(0xffb821ffu));
        for (int i = 0; i < 32; i++)
        {
            var a = Vector3.Right.Rotated(Vector3.Up, i * Mathf.Tau / 32);
            var b = Vector3.Right.Rotated(Vector3.Up, (i + 1) * Mathf.Tau / 32);
            Triangle(y + a * radius, y + b * radius, y + b * (radius + 0.044f));
            Triangle(y + a * radius, y + b * (radius + 0.044f), y + a * (radius + 0.044f));
        }

        for (int i = -3; i <= 3; i++)
        {
            var root = new Vector3(i * 0.044f, 0.01f, Mathf.Cos(i * 3) * 0.08f);
            float sway = Mathf.Sin(6 * _time + i * 0.55f);
            var tip = new Vector3(0.055f * i + 0.085f * sway, 0.33f - Mathf.Abs(i) * 0.042f, 0);
            _patch.SurfaceSetColor(new Color(i % 2 == 0 ? 0x519b32ffu : 0x82bd30ffu));
            Triangle(root - Vector3.Right * 0.05f, root + Vector3.Right * 0.05f, root + tip);
        }

        for (int i = 0; i < 6; i++)
        {
            float phase = (_time * 0.78f + i / 6f) % 1;
            var center = new Vector3(0.28f * Mathf.Sin(i * 4 + phase), 0.17f + 0.65f * phase, 0.12f);
            float size = Mathf.Sin(phase * Mathf.Pi) * (i % 2 == 0 ? 0.14f : 0.083f);
            Star(center, size, new Color(0xffa91bffu));
            Star(center + Vector3.Back * 0.01f, size * 0.63f, new Color(0xfff9b0ffu));
        }
        _patch.SurfaceEnd();
    }

    private void Star(Vector3 center, float size, Color color)
    {
        _patch.SurfaceSetColor(color);
        var side = Vector3.Right * size;
        var up = new Vector3(0, 1.15f, -0.5f) * size;
        for (int i = 0; i < 4; i++)
        {
            var corner = center + (side + up) * 0.24f;
            Triangle(center, center + side, corner);
            Triangle(center, corner, center + up);
            (side, up) = (up, -side);
        }
    }

    private void Triangle(Vector3 a, Vector3 b, Vector3 c)
    {
        _patch.SurfaceAddVertex(a);
        _patch.SurfaceAddVertex(b);
        _patch.SurfaceAddVertex(c);
    }
}
