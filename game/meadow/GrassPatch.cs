using Godot;

namespace Pets;

// A jittered grid lets each paw affect only its neighbours. The shader handles recovery.
internal sealed class GrassPatch
{
    private const float Step = 0.213f;
    private const int Columns = 65, Rows = 49;
    private readonly Vector2[] _roots = new Vector2[Columns * Rows];
    private readonly MultiMesh _blades = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        UseCustomData = true,
        InstanceCount = Columns * Rows
    };

    public GrassPatch(MultiMeshInstance3D patch, Mesh mesh)
    {
        var random = new RandomNumberGenerator { Seed = 2107 };
        _blades.Mesh = mesh;
        for (int i = 0; i < _roots.Length; i++)
        {
            float x = i % Columns - Columns / 2 + random.RandfRange(-0.49f, 0.49f);
            float z = i / Columns - Rows / 2 + random.RandfRange(-0.49f, 0.49f);
            var p = _roots[i] = new Vector2(x, z) * Step;
            float edge = Mathf.SmoothStep(0.65f, 1, new Vector2(p.X / 4.65f, p.Y / 2.8f).Length());
            var basis = new Basis(Vector3.Up, random.RandfRange(0, Mathf.Tau));
            float clump = Mathf.Sin(3.2f * p.X + p.Y) * Mathf.Cos(4.5f * p.Y - p.X);
            float size = random.RandfRange(0.36f, 0.93f) + 0.31f * edge + clump * 0.23f;
            float border = Mathf.Max(Mathf.Abs(p.X) / 6.7f, Mathf.Abs(p.Y) / 5);
            size *= 1 - 0.94f * Mathf.SmoothStep(0.78f, 1.04f, border);
            _blades.SetInstanceTransform(i, new Transform3D(basis.Scaled(Vector3.One * size), new(p.X, 0, p.Y)));
        }
        patch.Multimesh = _blades;
    }

    public void Bend(Vector2 point, float radius, float time)
    {
        var center = point / Step + new Vector2(Columns / 2, Rows / 2);
        int range = Mathf.CeilToInt(radius / Step + 0.5f);
        int x = Mathf.RoundToInt(center.X), z = Mathf.RoundToInt(center.Y);
        for (int row = Mathf.Max(0, z - range); row <= Mathf.Min(Rows - 1, z + range); row++)
        for (int col = Mathf.Max(0, x - range); col <= Mathf.Min(Columns - 1, x + range); col++)
        {
            int index = row * Columns + col;
            var offset = _roots[index] - point;
            if (offset.LengthSquared() >= radius * radius)
                continue;

            float amount = 1 - Mathf.SmoothStep(radius * 0.45f, radius, offset.Length());
            var direction = offset.IsZeroApprox() ? Vector2.Right : offset.Normalized();
            _blades.SetInstanceCustomData(index, new(direction.X, direction.Y, amount, time));
        }
    }
}
