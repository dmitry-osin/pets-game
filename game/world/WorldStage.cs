using Godot;
using Pets.Rules;
using System;
using System.Collections.Generic;

namespace Pets;

public partial class WorldStage : Node3D
{
    private readonly HashSet<LocationView> _inactive = [];
    internal BedView Bed { get; private set; } = null!;
    internal OrchardView Orchard { get; private set; } = null!;
    internal PotGarden Garden { get; private set; } = null!;
    internal SpringView Spring { get; private set; } = null!;
    internal Pantry Stock { get; set; } = new();
    internal Cup Water { get; set; } = new();
    internal Feeding Meal { get; } = new();
    internal bool KitchenSeen { get; set; }
    internal ItemTransfer Transfer { get; private set; } = null!;
    internal FeedingView MeadowFood => Layout.Resolve(Location.Meadow).Food!;
    internal FeedingView KitchenFood => Layout.Resolve(Location.Kitchen).Food!;
    internal event Action? Leaving;
    internal event Action<LocationView>? Entered;
    public long Session { get; internal set; }
    public long Transition { get; private set; }
    internal LocationView Active { get; private set; } = null!;
    internal System.Action<int,int>? ReportResult;
    internal System.Action<int>? Celebrate;
    internal int AgeDay { get; set; }
    internal ChangeReadiness Readiness { get; set; }
    internal Action? ChangeOffered;
    internal FruitKind FavoriteFood { get; set; } = FruitKind.Apple;
    internal Node3D Pet { get; private set; } = null!;
    internal MeadowCamera Camera { get; private set; } = null!;
    internal Easel Easel { get; private set; } = null!;
    internal Fireflies Fireflies { get; private set; } = null!;
    internal PointerRouter Pointer { get; private set; } = null!;
    internal WorldAudio Soundscape { get; private set; } = null!;
    internal WorldMode CurrentMode => Bed.State.Covered ? WorldMode.Night :
        Album.Pictures.State.Candidate != null ? WorldMode.Preview :
        Album.Opened ? WorldMode.Book :
        Map.Opened ? WorldMode.Map : House.Opened ? WorldMode.Cutaway :
        PantryPanel.Visible ? WorldMode.Basket :
        Easel.Opened ? WorldMode.Easel :
        Camera.View.Close ? WorldMode.Close :
        Travel.AtSpring ? WorldMode.Spring : WorldMode.Location;
    internal MeadowAudio Audio { get; private set; } = null!;
    internal TravelDirector Travel { get; private set; } = null!;
    private LeafTravel _travel = null!;
    private LeafBall _play = null!;
    private LeafActivity _activity = null!;
    internal Energy Energy => _activity.Energy;
    public double ActiveSeconds { get; internal set; }
    internal InvitationHistory Invitations { get; set; }
    internal PromptQueue Prompts { get; set; } = null!;
    internal void RestoreEnergy(double fatigue) => _activity.Energy = new(fatigue);
    public double Fatigue => Energy.Fatigue;
    internal Occupation CurrentOccupation
    {
        get
        {
            if (Travel.Moving) return Occupation.Move;
            if (PantryPanel.Visible) return Occupation.Normal;
            if (Easel.Opened) return Occupation.Draw;
            if (Fireflies.Watching) return Occupation.Watch;
            var current = _activity.CurrentOccupation;
            return Bed.State.InBed && current == Occupation.Normal ? Occupation.Rest : current;
        }
    }
    internal HintView Hints => _hints;
    internal System.Action<string,InputMethod>? Learned;
    internal System.Action<string>? MissedLesson;
    internal SkillMemory Skills => _hints.Memory;
    private HintView _hints = null!;
    internal Album Album { get; private set; } = null!;
    internal WorldMap Map { get; private set; } = null!;
    internal DayLight Light { get; private set; } = null!;
    internal Func<WorldSnapshot> Snapshot { get; set; } = null!;
    internal HouseView House { get; private set; } = null!;
    internal WorldLayout Layout { get; private set; } = null!;
    internal PantryPanel PantryPanel { get; private set; } = null!;

    internal bool ReceiveHarvest(System.Guid id, Vector3 plant)
    {
        var basket = Active.Food!.Basket;
        basket.Reconcile();
        SyncBaskets();
        foreach (var loose in Stock.Outside)
        {
            if (loose.Id != id) continue;
            basket.Receive(loose,plant + Vector3.Back*2.7f);
            return true;
        }
        return false;
    }

    internal void SyncBaskets(BasketView? except = null)
    {
        for (int i = 0; i < Layout.Count; i++)
        {
            var place = (Location)i;
            if (!PileView.AvailableAt(place, KitchenSeen)) continue;
            var basket = Layout.Resolve(place).Food!.Basket;
            if (basket != except) basket.Refresh(KitchenSeen);
        }
    }

    public override void _EnterTree()
    {
        Transfer = new(this);
        Pet = GetNode<Node3D>("Target");
        Camera = GetNode<MeadowCamera>("Camera");
        Fireflies = GetNode<Fireflies>("Fireflies");
        Pointer = GetNode<PointerRouter>("PointerRouter");
        Soundscape = GetNode<WorldAudio>("WorldAudio");
        Audio = GetNode<MeadowAudio>("MeadowAudio");
        Travel = GetNode<TravelDirector>("Travel");
        Layout = GetNode<WorldLayout>("Layout");
        Easel = Layout.GetNode<Easel>("Studio/Scenery/Easel");
        Bed = Layout.GetNode<BedView>("Bedroom/Scenery/Bed");
        Orchard = Layout.GetNode<OrchardView>("Orchard/Scenery");
        Garden = Layout.GetNode<PotGarden>("Pots/Garden");
        Spring = Layout.GetNode<SpringView>("Spring");
        Album = GetNode<Album>("Album");
        Map = GetNode<WorldMap>("WorldMap");
        Light = GetNode<DayLight>("DayLight");
        House = GetNode<HouseView>("HouseView");
        PantryPanel = GetNode<PantryPanel>("PantryPanel");
    }

    public override void _Ready()
    {
        Easel.Bind(this);
        Bed.Bind(this);
        Garden.Bind(this);
        Orchard.Bind(this);
        _travel = Pet.GetNode<LeafTravel>("Travel");
        _play = Pet.GetNode<LeafBall>("BallPlay");
        _activity = Pet.GetNode<LeafActivity>("Activity");
        Prompts ??= new(new CareDay(Session), Energy);
        _hints = GetNode<HintView>("Wish/View");
        Pointer.GroundClicked += _travel.GoTo;
        Bind(Active ?? Layout.Resolve(Location.Meadow));
        Light.BindSurfaces(this);
    }

    internal ShadowLevel Detail { get; set; } = ShadowLevel.High;

    internal void PrepareOverviews(WorldSnapshot state)
    {
        Map.Prime(state);
        House.Prime();
    }

    internal void Enter(Location place)
    {
        var next = Layout.Resolve(place);
        Active.Area.AtBank = false;
        next.Area.AtBank = Travel.State.Target.Spring;
        if (next != Active)
        {
            Audio.Unbind();
            Leaving?.Invoke();
            Layout.Settle(place, Travel.State.Target.Spring);
            if (place == Location.Kitchen)
            {
                var move = FirstKitchen.Arrive(Transfer.TakingCup, KitchenSeen);
                KitchenSeen = true;
                if (move.BasketToTable)
                {
                    MeadowFood.Basket.Refresh(true);
                    KitchenFood.Basket.Refresh(true, sparkle: true);
                    MeadowFood.Cup.Hide();
                    var area = Layout.Resolve(Location.Meadow).Area;
                    area.Retire("Cup");
                    area.Retire("Basket");
                }
                if (move.CupToTable) KitchenFood.Cup.Arrive(false, true);
            }
            if (place == Location.Kitchen && !Water.Available) KitchenFood.Cup.Sink!.Highlight();
            Bind(next);
            _travel.EnterSurface();
            Entered?.Invoke(next);
        }
        else
        {
            Layout.Settle(place, Travel.State.Target.Spring);
            BindInteraction(Active);
            _travel.EnterSurface();
        }
    }

    // Keep scenery alive while the camera passes through. Retargeting doesn't rebind gameplay.
    internal void BeginTravel(bool restoring = false)
    {
        Spring.Leave();
        ReleaseInteraction();
        if (!restoring) Transfer.Leave();
        Active.ProcessMode = ProcessModeEnum.Disabled;
        Pointer.ProcessMode = ProcessModeEnum.Disabled;
        _hints.SetProcess(false);
        var loupe = GetNode<Loupe>("Loupe");
        loupe.Bind(Active);
        loupe.SetProcess(false);
    }

    internal void EndTravel(Location place)
    {
        Pointer.ProcessMode = ProcessModeEnum.Inherit;
        _hints.SetProcess(true);
        GetNode<Loupe>("Loupe").SetProcess(true);
        Enter(place);
        if (place is Location.Pots or Location.Orchard)
            Active.Food!.Basket.Refresh(KitchenSeen);
        Spring.Arrive(Travel.State.Target);
    }

    private void ReleaseInteraction()
    {
        Pointer.Interrupt();
        Fireflies.Clear();
        Bed.Leave();
        _play.Unbind();
        Active.Ball?.Settle();
        Active.Food?.Cup.ReleaseGrip();
        Active.Food?.Basket.SettleFlights();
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
