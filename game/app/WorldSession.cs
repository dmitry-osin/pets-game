using Godot;
using Pets.Rules;
using System;

namespace Pets;

internal sealed class WorldSession(HandView hand, Windows.DisplayController display)
{
    private readonly SessionEpoch _epochs = new();
    private WorldStage? _current;
    private Action? _detach;
    private WorldSnapshot _state = null!;
    private WorldClock _clock = null!;
    internal CareDay Care { get; private set; } = null!;
    internal LaunchState Launch { get; } = new();
    internal Storage.StoryStore? Stories { get; init; }
    internal Storage.ArtStore? Art { get; init; }
    internal DraftSnapshot? Draft { get; set; }
    internal bool AudioPending { get; private set; }
    internal WorldSnapshot State => _state;

    internal static Storage.OpenResult SeedEgg(Storage.OpenResult opened, AudioLevels audio)
    {
        if (opened is not { Status: LoadStatus.Empty, Store: { CanCreateEgg: true } store }) return opened;
        var random = System.Random.Shared;
        var state = Birth.Create(Guid.NewGuid(), (LeafColor)random.Next(3), (FruitKind)random.Next(14),
            BallId.Original, (FavoriteActivity)random.Next(4), audio) with { Revision = 1 };
        if (store.Commit(state) == Storage.WriteResult.Success) return opened with { State = state };
        store.Dispose();
        return new(LoadStatus.Denied);
    }

    private bool InStoryScene => _state.Life is { Egg: not null } or { Visitors.Branch: >0 } or
        { Visitors.Reading: >0 } or
        { Phase: LifePhase.Naming or >= LifePhase.Cocoon and <= LifePhase.StoryEnd };

    internal void OfferEgg()
    {
        var random = Random.Shared;
        ChangeLife(world =>
        {
            var next = world.Life!.NextGeneration;
            var toy = (BallId)random.Next(4);
            while (!Succession.Available(world.Life.Rewards,next,toy)) toy = (BallId)random.Next(4);
            return Succession.Offer(world,(LeafColor)random.Next(3),(FruitKind)random.Next(14),
                toy,(FavoriteActivity)random.Next(4));
        });
    }

    internal void SaveBeforeChange()
    {
        if (_state.Life?.Phase==LifePhase.Living && _current?.Easel.CaptureDraft()!=null)
            PublishRequested?.Invoke(FinishChoice.Book);
    }

    internal void ChangeLife(Func<WorldSnapshot,WorldSnapshot> change)
    {
        var before = InStoryScene ? _state : Sample();
        var next = change(before);
        if (next == before) return;
        _state = StoryCatalog.Transition(before,next);
        SaveRequested?.Invoke(SaveReason.Result);
    }

    internal void Initialize(WorldSnapshot? existing, SettingsData settings)
    {
        _state = Launch.Open(existing, settings);
        _clock = new(_state.ActiveSeconds);
        if (Launch.Mode != EntryMode.Start) _current!.Light.Apply(_clock.ActiveSeconds, WorldMode.Intro);
    }

    // One step per running frame. Presentation and storage keep their own clocks.
    internal void Advance(double seconds)
    {
        if (Launch.Mode != EntryMode.Play || InStoryScene || _current is not { } world) return;
        if (world.Bed.State.Covered)
        {
            AdvanceNight(world, seconds);
            return;
        }
        var mode = world.CurrentMode;
        double step = _clock.Advance(seconds, mode);
        if (step == 0) return;
        world.ActiveSeconds = _clock.ActiveSeconds;
        var occupation = world.CurrentOccupation;
        if (occupation==Occupation.Draw)
            world.Invitations = world.Invitations.Played(WishKind.Draw,world.ActiveSeconds);
        world.Energy.Advance(occupation, step);
        world.Prompts.Needs.Advance(occupation, step);
        world.Light.Apply(_clock.ActiveSeconds, mode);
        world.Orchard.Advance(step);
        if (world.Travel.Moving || world.Active.Food is not { } food) return;

        // A result captures immediately. Finish every timer before publishing the frame.
        world.Spring.Advance(step);
        world.Garden.Advance(step);
        bool filled = food.Cup.Sink?.Advance(step) == true;
        if (food.Cup.Advance(step) || filled) SaveRequested?.Invoke(SaveReason.Result);
    }

    private void AdvanceNight(WorldStage world, double seconds)
    {
        if (seconds <= 0) return;
        var director = world.Bed.Director;
        var stage = director.Advance(seconds);
        // Long frames may cross multiple checkpoints. Never credit surplus time to the new day.
        while (world.Bed.State.Stage != stage)
        {
            var before = Sample();
            _state = StoryCatalog.Transition(before,Night.Complete(before));
            switch (_state.Bed.Stage)
            {
                case NightStage.Moon:
                    foreach (var fruit in before.Basket.Outside)
                        world.Stock.Return(fruit.Id);
                    foreach (var location in world.Layout.Addresses)
                        world.Layout.Resolve(location).Food!.Basket.Reconcile();
                    world.SyncBaskets();
                    break;
                case NightStage.Waking:
                    world.AgeDay = _state.Life != null ? _state.Pet.Day : 0;
                    _clock = new();
                    world.ActiveSeconds = 0;
                    world.GetNode<HintView>("Wish/View").Morning();
                    world.Light.Sunrise();
                    world.Orchard.Restore(_state.Orchard);
                    world.RestoreEnergy(0);
                    world.Bed.Care = Care = new CareDay(world.Session);
                    world.Prompts = new(Care, world.Energy);
                    break;
            }
            world.Bed.Checkpoint(_state.Bed);
            if (_state.Bed.Covered) SaveRequested?.Invoke(SaveReason.Result);
        }
        director.Present();
    }

    internal void RememberHelp(Guidance value)
    {
        if(_state.Life is not {} life || value==life.Guidance || !Launch.CanSave) return;
        _state=_state with { Life=life with { Guidance=value } };
        SaveRequested?.Invoke(SaveReason.Burst);
    }

    internal void ChangeAudio(SettingsData settings)
    {
        if (Launch.Mode is EntryMode.Replay or EntryMode.Error) return;
        var life=_state.Life;
        if(life!=null && settings.Events is {} events)
            life=life with { Speech=events.Speech,Music=events.Music,Narration=events.Mode };
        _state = _state with { Audio = settings.Audio, Life=life };
        AudioPending = true;
        SaveRequested?.Invoke(SaveReason.Burst);
    }

    internal event Action<SaveReason>? SaveRequested;
    internal event Action<FinishChoice>? PublishRequested;

    internal WorldSnapshot Publication(FinishChoice choice)
    {
        var result = _state.Catalog.Publish(_state.Draft!.Id, choice);
        var published = _state with { Revision = _state.Revision + 1, Catalog = result.Catalog, Draft = null };
        published = StoryCatalog.Transition(_state,published);
        if (!result.Place) return published;
        // Publication and the pending placement share one durable checkpoint.
        var rooms = new RoomPictures(published.Pictures);
        rooms.Begin(result.Original!.Value,true);
        return published with { Album=new(true,true,result.Original), Pictures=rooms.State };
    }

    internal void Published(WorldSnapshot committed, FinishChoice choice)
    {
        var result = _state.Catalog.Publish(_state.Draft!.Id, choice);
        _state = committed;
        Draft = null;
        _current!.Easel.Published(result);
        if (!result.Place) return;
        _current.Album.Restore(committed.Album,committed.Pictures);
        _current.Album.Resume();
    }
    internal bool CanCapture => _state.Revision < long.MaxValue - 1;

    internal WorldSnapshot Capture()
    {
        if (!CanCapture) throw new InvalidOperationException("No valid revision remains.");
        var source = Launch.CanSave ? Sample() : Launch.Mode == EntryMode.Start && AudioPending
            ? _state : throw new InvalidOperationException("Presentation cannot publish a world.");
        if (Launch.CanSave) Draft = _current!.Easel.CaptureDraft();
        AudioPending = false;
        return _state = StoryCatalog.Transition(_state,source) with { Revision = _state.Revision + 1 };
    }

    private WorldSnapshot Sample()
    {
        var world = _current ?? throw new InvalidOperationException("No stage is attached.");
        if (InStoryScene) return _state;
        // The travelling pose is relative to the moving camera, never a saved landing.
        var link = world.Easel.Link;
        var cup = new CupSnapshot(world.Water.Remaining, null, world.KitchenFood.Cup.Sink!.Docked);
        if (world.Travel.InTransit || world.Travel.Moving || world.Active != world.Layout.Resolve(world.Travel.Current))
            return _state with
            {
                Skills = world.Skills.State, Invitations = world.Invitations, Pictures = world.Album.Pictures.State, Album = world.Album.State, Draft = link, ActiveSeconds = _clock.ActiveSeconds, Fatigue = world.Fatigue, Prompts = world.Prompts.State,
                Bed = new(world.Bed.State.LampOn), Route = world.Travel.State,
                Can = world.Spring.Can.Home.State, Garden = world.Garden.State, Orchard = world.Orchard.State, HouseSeen = world.House.Seen, Mode = MeadowMode.Explore,
                Basket = world.Stock.CaptureAtRest() with { Reserved = null }, Cup = cup,
                Choice = MeadowChoice.None, Transfer = world.Transfer.Pending
            };
        // The studio seat is a presentation pose outside the walkable floor.
        var position = world.Easel.Opened ? world.Easel.Floor :
            world.Bed.Occupied ? world.Bed.Foot : world.GetNode<LeafCarry>("Target/Carry").RestPosition;
        var mode = world.GetNode<GreetingDirector>("Greeting").Visible ? MeadowMode.Greeting
            : world.Camera.View.Close ? MeadowMode.Close : MeadowMode.Explore;
        var snapshot = _state with
        {
            ActiveSeconds = _clock.ActiveSeconds,
            Fatigue = world.Fatigue,
            Invitations = world.Invitations,
            Skills = world.Skills.State,
            Prompts = world.Prompts.State,
            Route = world.Travel.State,
            Draft = link,
            Pictures = world.Album.Pictures.State,
            Album = world.Album.State,
            Can = world.Spring.Can.Home.State, Garden = world.Garden.State, Orchard = world.Orchard.State, HouseSeen = world.House.Seen,
            Mode = mode,
            Position = new(position.X, position.Z),
            Bed = world.Bed.State,
            Trail = world.Easel.Opened ? world.Easel.FloorPose :
                world.Bed.Occupied ? null : world.GetNode<LeafTravel>("Target/Travel").Capture(),
            Ball = world.Active.Ball?.Capture() ?? _state.Ball,
            Basket = world.Active.Food?.Basket.Capture() ?? world.Stock.CaptureAtRest(),
            Cup = world.Active.Food?.Cup is { Visible: true } view ? view.Capture() : cup,
            Choice = world.Pointer.Choice, Transfer = MeadowChoice.None
        };
        if (!snapshot.IsValid()) throw new InvalidOperationException("Inconsistent meadow snapshot.");
        return snapshot;
    }

    // Sample the currently playable meadow at a low rate. Future activities can report
    // explicit changes without polling nodes or passing them to the writer.
    internal void ObserveChanges()
    {
        if (_current == null || !Launch.CanSave) return;
        var next = Sample();
        if (next == _state) return;
        var before = _state;
        _state = StoryCatalog.Transition(before,next);
        bool movement = next.Ball != before.Ball || next.Cup != before.Cup ||
            next.Can != before.Can || next.Basket != before.Basket || next.Choice != before.Choice;
        SaveRequested?.Invoke(movement ? SaveReason.Burst : SaveReason.Changed);
    }

    internal long Attach(LocationView place, WorldSnapshot? snapshot = null)
    {
        if (snapshot != null && !snapshot.IsValid())
            throw new ArgumentException("Invalid world snapshot.", nameof(snapshot));
        var world = place.Stage;
        long epoch = world.Session = _epochs.Attach();
        Care = new CareDay(epoch, snapshot?.Ate ?? false, snapshot?.Drank ?? false);
        _current = world;
        world.Snapshot = Sample;
        world.AgeDay = snapshot?.Life == null ? 0 : snapshot.Pet.Day;
        world.Readiness = snapshot?.Life?.Readiness ?? default;
        world.ChangeOffered = () =>
        {
            if (!_epochs.Accepts(epoch) || _state.Life is not { Readiness.Pending:true } life) return;
            world.Readiness = life.Readiness.Show();
            _state = _state with { Life = life with { Readiness = world.Readiness } };
            SaveRequested?.Invoke(SaveReason.Result);
        };
        bool Record(int action,int detail)
        {
            if (!_epochs.Accepts(epoch) || Launch.Mode!=EntryMode.Play ||
                _state.Life is not {Phase:LifePhase.Living} life || world.Travel.InTransit) return false;
            var p=life.Preferences;
            int matches=(action==6+(int)p.Food ? 1 : 0)+(action==32+(int)p.Toy ? 1 : 0);
            if (action is 21 && p.Activity==FavoriteActivity.Petting ||
                action is 26 && p.Activity==FavoriteActivity.Drawing ||
                action is >=27 and <=31 && p.Activity==FavoriteActivity.Gardening ||
                action is >=32 and <=35 && p.Activity==FavoriteActivity.Ball) matches++;
            if(matches>0) world.Celebrate?.Invoke(matches);
            var next=StoryCatalog.Record(_state with { ActiveSeconds=world.ActiveSeconds,
                Route=world.Travel.State },action,detail);
            if (next.Life==life) return false;
            _state = _state with { Life=next.Life };
            return true;
        }
        world.ReportResult = (action,detail) =>
        {
            if (Record(action,detail)) SaveRequested?.Invoke(SaveReason.Result);
        };
        var touch = world.Pet.GetNode<TouchZones>("Touch");
        void Petting() => world.ReportResult(21,0);
        void Tickle(int variant) => world.ReportResult(22,variant);
        touch.Stroked += Petting;
        touch.Tickled += Tickle;
        bool restoring = snapshot != null;
        Action? disconnect = null;
        var hints = world.GetNode<HintView>("Wish/View");
        _detach = Detach;
        world.TreeExiting += Detach;
        world.Leaving += Leave;
        world.Entered += Connect;
        world.Travel.Stopped += FirstStop;
        world.Travel.Changed += RecordRoute;
        world.House.Revealed += RecordRoute;
        world.Garden.Changed += RecordRoute;
        world.Orchard.Changed += RecordRoute;
        world.Spring.Changed += RecordRoute;
        world.Bed.Care = Care;
        display.Bind(world);
        if (snapshot != null) world.Light.Apply(snapshot.ActiveSeconds, WorldMode.Location);
        else if (Launch.Mode == EntryMode.Replay) world.Light.Apply(0, WorldMode.Replay);
        if (snapshot != null) Restore(snapshot);
        world.ActiveSeconds = snapshot?.ActiveSeconds ?? 0;
        world.Prompts = new(Care, world.Energy, snapshot?.Prompts ?? default);
        world.Invitations = snapshot?.Invitations ?? default;
        if (snapshot != null) world.Skills.Restore(snapshot.Skills);
        hints.ResetInterest();
        Connect(place);
        hand.Bind(world);
        world.Album.Store = Art;
        world.Map.Preview.Art = Art;
        world.Map.Preview.Walls(snapshot?.Pictures ?? default);
        if (snapshot != null)
        {
            // Travel.Restore raises Changed synchronously, before the bed and choices are bound.
            if (snapshot.Draft is { } link) world.Easel.Restore(link,Draft);
            world.Album.Restore(snapshot.Album,snapshot.Pictures);
            world.Travel.Restore(snapshot.Route, snapshot.Transfer);
            world.Bed.Restore(snapshot.Bed);
            world.Active.Food?.Basket.RestoreChoice(snapshot.Choice);
            if (snapshot.Cup.Portions == 0 && !snapshot.Bed.Covered)
                world.GetNode<HintView>("Wish/View").InviteTap();
            if (snapshot.Mode == MeadowMode.Close) world.Camera.RestoreClose();
            if (snapshot.Draft?.AtEasel == true) world.Easel.Open();
            world.Album.Resume();
            restoring = false;
            if (snapshot.Route.InTransit) RecordRoute();
        }
        world.Album.Changed += RecordRoute;
        world.Album.FavoritesChanged += RecordFavorites;
        world.Easel.Changed += RecordArt;
        world.Easel.PublishRequested += Publish;
        world.Bed.Changed += RecordRoute;
        world.GetNode<WorldHud>("../WorldHud").Bind(world);
        return epoch;

        void Publish(FinishChoice choice)
        {
            if (_epochs.Accepts(epoch) && Launch.CanSave) PublishRequested?.Invoke(choice);
        }

        void RecordArt(SaveReason reason)
        {
            if (_epochs.Accepts(epoch) && Launch.CanSave) SaveRequested?.Invoke(reason);
        }

        void RecordFavorites(ArtworkCatalog catalog)
        {
            if (_epochs.Accepts(epoch) && Launch.CanSave) _state = _state with { Catalog = catalog };
        }

        void FirstStop(Location location, bool spring, bool firstVisit)
        {
            if (firstVisit && location == Location.Meadow && !spring &&
                _state.Life is { Native:true } && _state.Pet.Day == 1) hints.InviteHome();
        }

        void RecordRoute()
        {
            if (!restoring && _epochs.Accepts(epoch) && Launch.Mode == EntryMode.Play)
                SaveRequested?.Invoke(SaveReason.Result);
        }

        void Connect(LocationView location)
        {
            if (location.Food is not { } food) return;
            long transition = world.Transition;
            bool Active() => _epochs.Accepts(epoch) && transition == world.Transition && Launch.CanSave;
            void RecordStock()
            {
                if (Active()) SaveRequested?.Invoke(SaveReason.Result);
            }

            void RecordPortion(Serving portion, Intent gesture, FruitKind? kind,int before)
            {
                if (!Active() || !world.Prompts.Record(portion, world.ActiveSeconds)) return;
                // The spring shares its location. Signal order changes when the input layer rebinds.
                hints.CompletePortion(portion,gesture);
                if (kind.HasValue) Record(6+(int)kind.Value,before);
                else if (portion.Kind==ServingKind.Sip) Record(20,0);
                if (_state.Life is { } life)
                {
                    world.Readiness = life.Readiness.AfterCare(_state.Pet.Day,Care);
                    _state = _state with { Life = life with { Readiness = world.Readiness } };
                }
                _state = _state with { Ate = Care.Ate, Drank = Care.Drank };
                SaveRequested?.Invoke(SaveReason.Result);
            }

            food.Basket.StockChanged += RecordStock;
            if (food.Cup.Sink != null) food.Cup.Sink.Changed += RecordStock;
            food.PortionTaken += RecordPortion;
            disconnect = () =>
            {
                food.Basket.StockChanged -= RecordStock;
                if (food.Cup.Sink != null) food.Cup.Sink.Changed -= RecordStock;
                food.PortionTaken -= RecordPortion;
            };
        }

        void Leave()
        {
            if (!restoring && _epochs.Accepts(epoch) && _state.Life is { Visitors: { } visitors } life &&
                world.Active == world.Layout.Resolve(Location.Grove))
                _state = _state with { Life = life with { Visitors = visitors.Leave() } };
            if (!restoring && !world.Travel.InTransit && _epochs.Accepts(epoch) && Launch.CanSave) SaveRequested?.Invoke(SaveReason.Boundary);
            disconnect?.Invoke();
            disconnect = null;
        }

        void Detach()
        {
            disconnect?.Invoke();
            world.TreeExiting -= Detach;
            touch.Stroked -= Petting;
            touch.Tickled -= Tickle;
            world.ReportResult = null;
            world.ChangeOffered = null;
            world.Leaving -= Leave;
            world.Entered -= Connect;
            world.Travel.Stopped -= FirstStop;
            world.Travel.Changed -= RecordRoute;
            world.House.Revealed -= RecordRoute;
            world.Garden.Changed -= RecordRoute;
            world.Orchard.Changed -= RecordRoute;
            world.Spring.Changed -= RecordRoute;
            world.Easel.PublishRequested -= Publish;
            world.Album.Changed -= RecordRoute;
            world.Album.FavoritesChanged -= RecordFavorites;
            world.Easel.Changed -= RecordArt;
            world.Bed.Changed -= RecordRoute;
            if (!_epochs.Detach(epoch)) return;
            _detach = null;
            hand.Unbind();
            display.Unbind();
            _current = null;
        }
    }

    internal void Finish()
    {
        // Main itself can be replaced without a WorldStage swap. Drain pending
        // wrappers before Godot 4.8 unloads C# bindings when Main exits.
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    // Attach is synchronous on a fresh scene. No gesture, impulse or queued action is loaded.
    private void Restore(WorldSnapshot snapshot)
    {
        var world = _current!;
        var place = world.Active;
        _state = snapshot;
        world.RestoreEnergy(snapshot.Fatigue);
        world.House.Seen = snapshot.HouseSeen;
        var pet = world.Pet;
        pet.Position = new(snapshot.Position.X, 0, snapshot.Position.Z);
        pet.GetNode<LeafTravel>("Travel").Restore(snapshot.Trail);
        place.Ball!.Restore(snapshot.Ball);
        world.Spring.Can.Home.Restore(snapshot.Can, snapshot.Route.Origin);
        world.Stock = Pantry.Restore(snapshot.Basket);
        world.Garden.Restore(snapshot.Garden);
        world.Orchard.Restore(snapshot.Orchard);
        world.Water = Cup.Restore(snapshot.Cup);
        world.KitchenSeen = snapshot.Route.Visited(new(Location.Kitchen));
        var cupPlace = snapshot.Cup.Position.HasValue ? snapshot.Route.Origin.Place : world.Transfer.CupHome;
        if (world.KitchenSeen) place.Area.Retire("Basket");
        if (world.KitchenSeen || !world.Water.Available) place.Area.Retire("Cup");
        foreach (var location in world.Layout.Addresses)
        {
            var food = world.Layout.Resolve(location).Food!;
            var choice = location == snapshot.Route.Origin.Place ? snapshot.Choice : MeadowChoice.None;
            food.Basket.Restore(world.KitchenSeen);
            food.Cup.Restore(snapshot.Cup, choice, location == cupPlace && snapshot.Transfer != MeadowChoice.Cup);
        }
    }

    // The title uses a fresh meadow with no gameplay. End its input and save
    // subscriptions before restoring progress into the already prepared sets.
    internal WorldStage Resume()
    {
        var world = _current ?? throw new InvalidOperationException("No title stage.");
        world.GetNode<WorldHud>("../WorldHud").Unbind();
        _detach!();
        Attach(world.Active, _state);
        return world;
    }

    internal WorldStage Replace(bool generation = false)
    {
        var old = _current ?? throw new InvalidOperationException("No stage is attached.");
        var parent = old.GetParent();
        int index = old.GetIndex();
        var fresh = GD.Load<PackedScene>(old.SceneFilePath).Instantiate<WorldStage>();

        if (old.Layout.HasGrove) fresh.GetNode<WorldLayout>("Layout").IncludeGrove();

        // RemoveChild emits TreeExiting synchronously, before the next binding.
        parent.RemoveChild(old);
        old.QueueFree();
        parent.AddChild(fresh);
        parent.MoveChild(fresh, index);
        if (generation)
        {
            fresh.PrepareOverviews(_state);
            _clock = new(_state.ActiveSeconds);
            if (_state.Draft == null) Draft = null;
        }
        Attach(fresh.Active,generation ? _state : null);
        return fresh;
    }
}
