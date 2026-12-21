using Godot;
using Pets.Rules;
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
    internal TravelDirector Travel { get; private set; } = null!;
    private LeafTravel _travel = null!;
    private LeafBall _play = null!;
    private LeafActivity _activity = null!;
    private HintView _hints = null!;
    private LocationView _meadow = null!;
    private LocationView? _standIn;

    public override void _EnterTree()
    {
        Pet = GetNode<Node3D>("Target");
        Camera = GetNode<MeadowCamera>("Camera");
        Pointer = GetNode<PointerRouter>("PointerRouter");
        Audio = GetNode<MeadowAudio>("MeadowAudio");
        Travel = GetNode<TravelDirector>("Travel");
    }

    public override void _Ready()
    {
        _travel = Pet.GetNode<LeafTravel>("Travel");
        _play = Pet.GetNode<LeafBall>("BallPlay");
        _activity = Pet.GetNode<LeafActivity>("Activity");
        _hints = GetNode<HintView>("Wish/View");
        Pointer.GroundClicked += _travel.GoTo;
        _meadow = GetNode<LocationView>("Meadow");
        Bind(Active ?? _meadow);
    }

    // One reusable test floor until WorldLayout provides the five other locations.
    internal void ShowStandIn(Location place)
    {
        if (place == Location.Meadow)
        {
            Activate(_meadow);
            return;
        }
        _standIn ??= GD.Load<PackedScene>("res://world/PageStandIn.tscn").Instantiate<LocationView>();
        _standIn.GetNode<Sprite3D>("Scenery/Sign").Frame = (int)place;
        Activate(_standIn);
    }

    // Keep scenery alive while the camera passes through. Retargeting doesn't rebind gameplay.
    internal void BeginTravel()
    {
        ReleaseInteraction();
        Pointer.ProcessMode = ProcessModeEnum.Disabled;
        _hints.SetProcess(false);
        var loupe = GetNode<Loupe>("Loupe");
        loupe.Bind(Active);
        loupe.SetProcess(false);
    }

    internal void EndTravel()
    {
        Pointer.ProcessMode = ProcessModeEnum.Inherit;
        _hints.SetProcess(true);
        GetNode<Loupe>("Loupe").SetProcess(true);
        BindInteraction(Active);
    }

    private void ReleaseInteraction()
    {
        Pointer.Interrupt();
        _play.Unbind();
        Active.Ball?.Settle();
        Active.Food?.Cup.ReleaseGrip();
        _activity.Unbind();
        _hints.Unbind();
        Camera.ResetView();
        _travel.Stop();
    }

    // Only the active location participates in physics, input, rendering and audio.
    // Keep the detached scene for a return trip without replaying its initialization.
    public void Activate(LocationView place)
    {
        if (place == Active || GetTree().Paused || !Pointer.CanProcess()) return;
        if (place.GetParent() != null) throw new ArgumentException("Expected a detached location.");
        ReleaseInteraction();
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
        BindInteraction(place);
    }

    private void BindInteraction(LocationView place)
    {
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
