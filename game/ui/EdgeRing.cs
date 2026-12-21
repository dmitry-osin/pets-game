using Godot;
using Pets.Rules;

namespace Pets;

// The hit area does not grow with the artwork. A straight sweep to the opposite
// leaf counts as leaving the first one even without an intermediate mouse event.
public partial class EdgeRing : Control
{
    private readonly EdgeTransfer _hold = new();
    private ulong _entered;
    private float _progress;
    private int _side;
    internal bool Travelling => _hold.Travelling;
    internal bool Tracking => _side != 0;
    internal int Highlight => _hold.Phase is EdgePhase.Ring or EdgePhase.Preview ? _side : 0;
    internal Vector2 Point { get; set; }

    internal int Track(Vector2 point, BaseButton previous, BaseButton next, bool left, bool right)
    {
        Point = point;
        int direction = Side(point, previous, next);
        bool allowed = direction < 0 ? left : right;
        ulong now = Time.GetTicksUsec();
        if (_side != direction || !allowed)
        {
            _hold.Update(0, false, false);
            _entered = now;
            _side = direction;
        }
        double elapsed = (now - _entered) / 1_000_000.0;
        var phase = _hold.Update(elapsed, direction != 0, allowed);
        Visible = Highlight != 0;
        if (Visible)
        {
            var leaf = direction < 0 ? previous : next;
            Size = leaf.Size;
            Position = leaf.Position;
            _progress = (float)(elapsed / EdgeTransfer.Delay);
            QueueRedraw();
        }
        return phase == EdgePhase.Confirm ? direction : 0;
    }

    internal int Side(Vector2 point, BaseButton previous, BaseButton next) =>
        Hit(previous, point, -1) ? -1 : Hit(next, point, 1) ? 1 : 0;

    private bool Hit(BaseButton leaf, Vector2 point, int direction)
    {
        if (!GetViewport().GetVisibleRect().HasPoint(point)) return false;
        var delta = point - (leaf.Position + leaf.Size * .5f);
        return direction * delta.X >= -leaf.Size.X * .55f && Mathf.Abs(delta.Y) <= leaf.Size.Y * .55f;
    }

    internal float Preview => _hold.Phase == EdgePhase.Preview ? _side * .46f : 0;
    internal void Arrive(BaseButton previous, BaseButton next)
    {
        _side = Side(Point, previous, next);
        _hold.Arrive();
        if (_side == 0) _hold.Update(0, false, false);
    }

    internal DropPolicy Release()
    {
        Hide();
        _side = 0;
        return _hold.Release();
    }

    public override void _Draw()
    {
        var center = Size * .5f;
        float radius = Size.X * .55f;
        float start = -Mathf.Pi / 2;
        float end = start + _progress * Mathf.Tau;
        DrawArc(center, radius, start, start + Mathf.Tau, 80, new Color("8c5616ad"), radius * .15f, true);
        DrawArc(center, radius, start, end, 80, new Color("ffbf23"), radius * .14f, true);
        DrawArc(center, radius, start, end, 80, new Color("fff3a3"), radius * .055f, true);
        var tip = center + Vector2.FromAngle(end) * radius;
        DrawCircle(tip, radius * .14f, new Color("ffc332"), antialiased:true);
        DrawCircle(tip, radius * .085f, new Color("fffdd7"), antialiased:true);
    }
}
