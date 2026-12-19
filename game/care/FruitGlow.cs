using Godot;

namespace Pets;

internal sealed class FruitGlow
{
    private readonly float[] _life = new float[3];
    private readonly Vector3[] _seats = new Vector3[3];
    private float _phase;
    public ImmediateMesh Mesh { get; } = new();
    public Vector3? Pet { get; set; }

    public Vector3? Goal(Node3D owner, bool preview, Vector3 drop) =>
        preview ? owner.ToLocal(Pet ?? drop) : null;

    public void Burst(int slot, Vector3 center)
    {
        _seats[slot] = center;
        _life[slot] = 0.72f;
    }

    public void Draw(float dt, Vector3? fruit, Vector3? ground, Basis camera, bool hidden, float radius = 0.251f)
    {
        bool active = fruit.HasValue;
        for (int i = 0; i < _life.Length; i++)
        {
            _life[i] = Mathf.Max(0, _life[i] - dt);
            active |= _life[i] > 0;
        }
        if (Mesh.GetSurfaceCount() > 0)
            Mesh.ClearSurfaces();
        if (!active || hidden)
            return;

        _phase += dt * 5;
        float pulse = Mathf.Sin(_phase);
        Mesh.SurfaceBegin(Godot.Mesh.PrimitiveType.Triangles);
        if (fruit is Vector3 center)
        {
            Ring(center, camera.X, camera.Y, radius + pulse * 0.009f, 0xffb314ff);
            Star(center + camera * new Vector3(radius * 0.76f, radius * 0.72f, 0.08f), camera, 0.078f);
        }
        if (ground is Vector3 goal)
            Ring(goal + Vector3.Up * 0.012f, Vector3.Right, Vector3.Back, (Pet == null ? 0.32f : 0.72f) + pulse * 0.04f, 0x4adb5fff);
        for (int i = 0; i < _life.Length; i++)
            if (_life[i] > 0)
                Sparkle(_seats[i], camera, 1 - _life[i] / 0.72f);
        Mesh.SurfaceEnd();
    }

    private void Sparkle(Vector3 center, Basis camera, float progress)
    {
        for (int i = 0; i < 7; i++)
        {
            float angle = i * Mathf.Tau / 7 + progress * 0.6f;
            float radius = 0.11f + progress * (0.25f + 0.12f * (i % 2));
            var offset = new Vector3(radius * Mathf.Cos(angle), radius * Mathf.Sin(angle) + progress * 0.21f, 0.25f);
            Star(center + camera * offset, camera, Mathf.Sin(progress * Mathf.Pi) * 0.09f);
        }
    }

    private void Star(Vector3 center, Basis camera, float size)
    {
        var side = camera.X * size;
        var up = camera.Y * (size * 1.24f);
        for (int i = 0; i < 4; i++)
        {
            var corner = center + (side + up) * 0.25f;
            Mesh.SurfaceSetColor(new Color(0xffad00ffu));
            Triangle(center, center + side, corner);
            Mesh.SurfaceSetColor(new Color(0xfffbd0ffu));
            Triangle(center, corner, center + up);
            (side, up) = (up, -side);
        }
    }

    private void Ring(Vector3 center, Vector3 x, Vector3 y, float radius, uint color)
    {
        Vector3 Direction(int i) => x * Mathf.Cos(i * Mathf.Tau / 40) + y * Mathf.Sin(i * Mathf.Tau / 40);
        for (int i = 0; i < 40; i++)
        {
            Mesh.SurfaceSetColor(new Color(color));
            var a = Direction(i);
            var b = Direction(i + 1);
            Triangle(center + a * radius, center + b * radius, center + b * (radius + 0.035f));
            Triangle(center + a * radius, center + b * (radius + 0.035f), center + a * (radius + 0.035f));
            Mesh.SurfaceSetColor(new Color(0xfffacbffu));
            Triangle(center + a * radius, center + b * radius, center + b * (radius - 0.014f));
            Triangle(center + a * radius, center + b * (radius - 0.014f), center + a * (radius - 0.014f));
        }
    }

    private void Triangle(Vector3 a, Vector3 b, Vector3 c)
    {
        Mesh.SurfaceAddVertex(a);
        Mesh.SurfaceAddVertex(b);
        Mesh.SurfaceAddVertex(c);
    }
}
