using Godot;
using Pets.Rules;

namespace Pets;

// Pivot the root at ground level. Each branch trails the trunk around its authored fork.
internal sealed class BranchMotion(Node3D root, TreeCrop[] slots)
{
    private float _angle, _velocity, _target, _lag;
    private bool _held, _moving;

    internal void Follow(float dx)
    {
        _moving = _held = true;
        _target = Mathf.Clamp(-dx*1.05f,-.155f,.155f);
    }

    internal void Release(ShakeKind? kind)
    {
        _held = false;
        _moving = true;
        _target = 0;
        float kick = kind switch { ShakeKind.Click => 1.85f, ShakeKind.Pull => 1.1f, ShakeKind.Rock => 2.45f, _ => 0 };
        _velocity = _angle>0 ? -kick : kick;
    }

    internal void Advance(float dt)
    {
        if (!_moving) return;
        // Bound integration after a long render frame.
        for (float left = Mathf.Min(dt,.25f);left>0;left-=1f/120)
        {
            float h = Mathf.Min(left,1f/120);
            _velocity += ((_target-_angle)*325-(_held ? 31 : 8)*_velocity)*h;
            _angle += _velocity*h;
            _lag += (_angle-_lag)*10*h;
        }
        if (!_held && Mathf.Abs(_angle)+Mathf.Abs(_lag)+Mathf.Abs(_velocity)<.001f)
        {
            _moving = false;
            _angle = _lag = _velocity = 0;
        }
        root.Rotation = Vector3.Back*_angle;
        for (int i=0;i<slots.Length;i++) slots[i].Bend((_lag-_angle)*(1.1f+.24f*(i%3)));
    }
}
