using Godot;
using System;
using System.Collections.Generic;

namespace Pets;

public partial class WorldStage : Node3D
{
    private readonly HashSet<LocationView> _inactive = [];
    internal event Action? Leaving;
    internal event Action<LocationView>? Entered;
    public long Session { get; internal set; }
    public long Transition { get; private set; }
    internal LocationView Active { get; private set; } = null!;
    internal Node3D Pet { get; private set; } = null!;
    internal MeadowCamera Camera { get; private set; } = null!;
    internal PointerRouter Pointer { get; private set; } = null!;
    internal MeadowAudio Audio { get; private set; } = null!;
    private LeafTravel _travel = null!;
    private LeafBall _play = null!;
    private LeafActivity _activity = null!;
    private HintView _hints = null!;

    public override void _EnterTree()
    {
        Pet = GetNode<Node3D>("Target");
        Camera = GetNode<MeadowCamera>("Camera");
        Pointer = GetNode<PointerRouter>("PointerRouter");
        Audio = GetNode<MeadowAudio>("MeadowAudio");
    }

    public override void _Ready()
    {
        _travel = Pet.GetNode<LeafTravel>("Travel");
        _play = Pet.GetNode<LeafBall>("BallPlay");
        _activity = Pet.GetNode<LeafActivity>("Activity");
        _hints = GetNode<HintView>("Wish/View");
        Pointer.GroundClicked += _travel.GoTo;
        Bind(Active ?? GetNode<LocationView>("Meadow"));
    }

    // Only the active location participates in physics, input, rendering and audio.
    // Keep the detached scene for a return trip without replaying its initialization.
    public void Activate(LocationView place)
    {
        if (place == Active || GetTree().Paused || !Pointer.CanProcess()) return;
        if (place.GetParent() != null) throw new ArgumentException("Expected a detached location.");
        Pointer.Interrupt();
        _play.Unbind();
        Active.Ball?.Settle();
        Active.Food?.Cup.ReleaseGrip();
        _activity.Unbind();
        _hints.Unbind();
        Camera.ResetView();
        _travel.Stop();
        Audio.Unbind();
        Leaving?.Invoke();
        _inactive.Add(Active);
        RemoveChild(Active);
        bool returning = _inactive.Remove(place);
        AddChild(place);
        MoveChild(place, Pointer.GetIndex());
        Bind(place);
        _travel.EnterSurface();
        if (!returning) CloseForeground.PrepareFirstFrame(place);
        Entered?.Invoke(place);
    }

    private void Bind(LocationView place)
    {
        Active = place;
        Transition++;
        Camera.Follow(Pet, place);
        Audio.Bind(place);
        _travel.Bind(place.Area, place.Ball, GetNode<Destination>("Destination"));
        Pointer.Bind(place);
        if (place.Ball is { } ball) _play.Bind(ball, Pointer, place.Food, Audio);
        _activity.Bind(Pointer, place.Food, place.Guests);
        _hints.Bind(place, _activity, Pointer);
        GetNode<Loupe>("Loupe").Bind(place);
    }

    public override void _ExitTree()
    {
        Pointer.GroundClicked -= _travel.GoTo;
        foreach (var place in _inactive)
            if (IsInstanceValid(place)) place.Free();
        _inactive.Clear();
        RequestReady();
    }
}
