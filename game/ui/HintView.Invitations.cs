using Godot;
using Pets.Rules;

namespace Pets;

public partial class HintView
{
    private readonly Texture2D _activities = GD.Load<Texture2D>("res://ui/activities.svg");
    private WishKind? _interest;
    private double _idleSince, _noticed;
    private Vector2? _lastPointer;
    private bool _accepted;
    public string Interest => _interest?.ToString() ?? "";

    internal void ResetInterest()
    {
        _idleSince = _world.ActiveSeconds;
        _interest = null;
        _activity.Considering = false;
        _gaze.HomeGlance = Vector2.Zero;
    }

    private void Depart(TravelSource source)
    {
        if (source!=TravelSource.Hint) StopGuide();
    }

    public override void _Input(InputEvent input)
    {
        if (_pointer==null || _world.Travel.InTransit) return;
        if (input is InputEventMouseMotion motion)
        {
            if (_lastPointer==motion.Position && motion.Relative==Vector2.Zero) return;
            _lastPointer = motion.Position;
        }
        else if (input is not (InputEventMouseButton {Pressed:true} or InputEventKey {Pressed:true})) return;
        ResetInterest();
    }

    private WishKind? Suggest()
    {
        double now = _world.ActiveSeconds;
        if (_world.Prompts.Showing!=null) return null;
        if (now-_idleSince<25 || now<_world.Invitations.After || _world.Invitations.Refusals>=3 ||
            Busy(null) || Guiding || _world.Prompts.Pending(now)!=null)
        {
            _interest = null;
            _activity.Considering = false;
            _gaze.HomeGlance = Vector2.Zero;
            return null;
        }
        var c = new InvitationContext(_world.Travel.State,now,now-_idleSince,_world.Energy.Band,
            _ball?.Settled ?? true,_world.Orchard.HasRipe,_world.Invitations);
        var interest = Invitation.Interest(c);
        if (_interest!=interest) _noticed = now;
        _interest = interest;
        if (_interest is not { } kind) return null;
        double age = now-_noticed;
        _activity.Considering = age<3;
        if (age<3) Look(kind,(float)age);
        else _gaze.HomeGlance = Vector2.Zero;
        return _world.Prompts.CanInvite(now) ? Invitation.Choose(c) : null;
    }

    private void Look(WishKind kind,float seconds)
    {
        var here = _world.Travel.State.Origin;
        var destination = Invitation.Destination(kind,here);
        var direction = kind==WishKind.Belly ? new Vector2(0,-.7f) : destination==here && ActivityPoint(kind) is { } point
            ? _gaze.Track(point) : new Vector2(destination.Place<here.Place ? -.65f : .65f,.38f);
        float weight = Mathf.SmoothStep(0,.35f,seconds)*(1-Mathf.SmoothStep(1.7f,2.9f,seconds));
        _gaze.HomeGlance = direction*weight;
    }

    private Vector3? ActivityPoint(WishKind kind) => kind switch
    {
        WishKind.Ball => _ball?.GlobalPosition,
        WishKind.Draw => _world.Easel.GetNode<Node3D>("Canvas").GlobalPosition,
        WishKind.Splash => _world.Active.GetNode<Node3D>("Furniture/Daisy/TapLeaf/Press").GlobalPosition,
        WishKind.Pond => _world.Spring.ToGlobal(_world.Spring.StreamEnd),
        WishKind.Flowers => _world.Active.GetNode<Node3D>("Foliage/Flowers/Sunny").GlobalPosition+Vector3.Up*.4f,
        WishKind.Fireflies => _world.Fireflies.GetNode<Node3D>("Firefly0").GlobalPosition,
        WishKind.Garden => _world.Garden.ChestPoint,
        WishKind.Harvest => _world.Orchard.FirstRipe(),
        WishKind.Belly => _head.GlobalPosition,
        _ => null
    };

    private void AcceptActivity(WishKind kind)
    {
        _accepted = true;
        _world.Invitations = _world.Invitations.Played(kind,_world.ActiveSeconds);
        var at = Invitation.Destination(kind,_world.Travel.State.Origin);
        EndInvitation();
        _outing = kind;
        _guideUntil = _world.ActiveSeconds+12;
        _world.Travel.Guide(at);
    }

    private void Played(ulong id)
    {
        WishKind? kind = id switch
        {
            _ when _ball?.GetInstanceId()==id => WishKind.Ball,
            _ when _world.Fireflies.Owns(id) => WishKind.Fireflies,
            _ when _world.Easel.GetInstanceId()==id => WishKind.Draw,
            _ when _world.Garden.GetInstanceId()==id => WishKind.Garden,
            _ when _world.Orchard.GetInstanceId()==id => WishKind.Harvest,
            _ when _world.Travel.AtSpring => WishKind.Pond,
            _ when _cup?.Sink?.Owns(id)==true => WishKind.Splash,
            _ when _world.Active is Meadow meadow && meadow.GetNode<Foliage>("Foliage").OwnsFlower(id) => WishKind.Flowers,
            _ when _world.Pet.GetInstanceId()==id => WishKind.Belly,
            _ => null
        };
        if (kind!=null || _world.Invitations.Refusals>=3)
        {
            _accepted = true;
            _world.Invitations = _world.Invitations.Played(kind,_world.ActiveSeconds);
        }
    }
}
