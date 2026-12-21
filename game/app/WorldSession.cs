using Godot;
using Pets.Rules;
using System;

namespace Pets;

internal sealed class WorldSession(HandView hand, Windows.DisplayController display)
{
    private readonly SessionEpoch _epochs = new();
    private Meadow? _current;
    private bool _replaced;
    private WorldSnapshot _state = WorldSnapshot.New(Guid.NewGuid());

    internal event Action<SaveReason>? SaveRequested;
    internal bool CanCapture => _state.Revision < long.MaxValue - 1;

    internal WorldSnapshot Capture()
    {
        if (!CanCapture) throw new InvalidOperationException("No valid revision remains.");
        return _state = Sample() with { Revision = _state.Revision + 1 };
    }

    private WorldSnapshot Sample()
    {
        var meadow = _current ?? throw new InvalidOperationException("No meadow is attached.");
        var position = meadow.GetNode<LeafCarry>("Target/Carry").RestPosition;
        var mode = meadow.GetNode<GreetingDirector>("Greeting").Visible ? MeadowMode.Greeting
            : meadow.GetNode<MeadowCamera>("Camera").View.Close ? MeadowMode.Close : MeadowMode.Explore;
        var snapshot = _state with
        {
            Mode = mode,
            Position = new(position.X, position.Z),
            Trail = meadow.GetNode<LeafTravel>("Target/Travel").Capture(),
            Ball = meadow.GetNode<BallBody>("Ball").Capture(),
            Basket = meadow.GetNode<BasketView>("Basket").Capture(),
            Cup = meadow.GetNode<CupView>("Cup").Capture(),
            Choice = meadow.GetNode<PointerRouter>("PointerRouter").Choice
        };
        if (!snapshot.IsValid()) throw new InvalidOperationException("Inconsistent meadow snapshot.");
        return snapshot;
    }

    // Sample the currently playable meadow at a low rate. Future activities can report
    // explicit changes without polling nodes or passing them to the writer.
    internal void ObserveChanges()
    {
        if (_current == null) return;
        var next = Sample();
        if (next == _state) return;
        var before = _state;
        _state = next;
        bool movement = next.Ball != before.Ball || next.Cup.Position != before.Cup.Position ||
            next.Basket.Oldest != before.Basket.Oldest || next.Basket.Next != before.Basket.Next ||
            next.Basket.Last != before.Basket.Last || next.Choice != before.Choice;
        SaveRequested?.Invoke(movement ? SaveReason.Burst : SaveReason.Changed);
    }

    internal long Attach(Meadow meadow, WorldSnapshot? snapshot = null)
    {
        if (snapshot != null && !snapshot.IsValid())
            throw new ArgumentException("Invalid world snapshot.", nameof(snapshot));
        long epoch = _epochs.Attach();
        _replaced |= epoch > 1;
        _current = meadow;
        var food = meadow.GetNode<FeedingView>("Feeding");
        var basket = meadow.GetNode<BasketView>("Basket");
        var cup = meadow.GetNode<CupView>("Cup");
        basket.StockChanged += RecordStock;
        cup.Refilled += RecordStock;
        food.PortionTaken += RecordPortion;
        meadow.TreeExiting += Detach;
        display.Bind(meadow);
        if (snapshot != null) Apply(meadow, snapshot);
        hand.Bind(meadow);
        return epoch;

        void RecordStock()
        {
            if (_epochs.Accepts(epoch)) SaveRequested?.Invoke(SaveReason.Result);
        }

        void RecordPortion(Activity activity, Intent gesture)
        {
            if (!_epochs.Accepts(epoch)) return;
            if (activity == Activity.Water) _state = _state with { Drank = true };
            if (activity == Activity.Apple) _state = _state with { Ate = true };
            SaveRequested?.Invoke(SaveReason.Result);
        }

        void Detach()
        {
            basket.StockChanged -= RecordStock;
            cup.Refilled -= RecordStock;
            food.PortionTaken -= RecordPortion;
            meadow.TreeExiting -= Detach;
            if (!_epochs.Detach(epoch)) return;
            hand.Unbind();
            display.Unbind();
            _current = null;
        }
    }

    internal void Finish()
    {
        if (!_replaced) return;
        // After repeated scene swaps Godot 4.8 can unload its C# bindings while
        // old resource wrappers are still pending. Drain them only at shutdown.
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    // Attach is synchronous on a fresh scene. No gesture, impulse or queued action is loaded.
    private void Apply(Meadow meadow, WorldSnapshot snapshot)
    {
        _state = snapshot;
        var pet = meadow.GetNode<Node3D>("Target");
        pet.Position = new(snapshot.Position.X, 0, snapshot.Position.Z);
        pet.GetNode<LeafTravel>("Travel").Restore(snapshot.Trail);
        meadow.GetNode<BallBody>("Ball").Restore(snapshot.Ball);
        meadow.GetNode<BasketView>("Basket").Restore(snapshot.Basket, snapshot.Choice);
        meadow.GetNode<CupView>("Cup").Restore(snapshot.Cup, snapshot.Choice);
        if (snapshot.Mode == MeadowMode.Close) meadow.GetNode<MeadowCamera>("Camera").RestoreClose();
        if (snapshot.Mode == MeadowMode.Greeting) meadow.GetNode<GreetingDirector>("Greeting").Begin();
    }

    internal void RestartMeeting()
    {
        if (_current is not { } old) return;
        var parent = old.GetParent();
        int index = old.GetIndex();
        var fresh = GD.Load<PackedScene>(old.SceneFilePath).Instantiate<Meadow>();

        // RemoveChild emits TreeExiting synchronously, before the next binding.
        parent.RemoveChild(old);
        old.QueueFree();
        parent.AddChild(fresh);
        parent.MoveChild(fresh, index);
        _state = WorldSnapshot.New(_state.ProfileId) with { Revision = _state.Revision };
        Attach(fresh);
        fresh.GetNode<GreetingDirector>("Greeting").Begin();
    }
}
