using Godot;
using Pets.Rules;

namespace Pets;

// A route confirmation owns one selection. Previews and skipped rooms never move stock.
internal sealed class ItemTransfer(WorldStage world)
{
    private TransferOrder? _order;
    private long _trip;
    private Node3D? _carried;
    private Node3D? _source;
    internal MeadowChoice Pending => _order?.Choice ?? MeadowChoice.None;
    internal bool TakingCup => Pending == MeadowChoice.Cup;
    internal Location CupHome => world.KitchenSeen || !world.Water.Available ? Location.Kitchen : Location.Meadow;

    internal bool Allowed(MeadowChoice choice, RoutePoint target)
    {
        if (choice == MeadowChoice.None) return false;
        var kind = choice == MeadowChoice.Cup ? ItemKind.Cup : ItemKind.Fruit;
        return TransferPolicy.Resolve(kind, target, world.Water.Remaining) == TransferResult.Carry;
    }

    internal void Confirm(long trip, MeadowChoice choice)
    {
        var route = world.Travel.State;
        if (_order == null && Allowed(choice, route.Target))
            _order = new TransferOrder(route.Origin.Place, choice);
        if (_order != null && _carried == null && world.Pointer.Pages?.HoldingInTransit == true)
        {
            var food = world.Active.Food!;
            _source = TakingCup ? food.Cup.Model : food.Basket.Chosen;
            _carried = (Node3D)_source.Duplicate();
            _carried.Name = "CarriedItem";
            world.AddChild(_carried);
            _carried.GlobalTransform = _source.GlobalTransform;
            _source.Hide();
        }
        _trip = trip;
        _order?.Confirm(trip, route.Target.Place);
    }

    internal void Follow(Vector2? point, float dt)
    {
        if (_carried == null) return;
        _carried.GlobalPosition = point is { } held ? world.Camera.ProjectPosition(held, 9.4f)
            : _carried.GlobalPosition.Lerp(world.Pet.GlobalPosition + new Vector3(1, .9f, .6f),
                1 - Mathf.Exp(-10 * dt));
    }

    internal void Leave()
    {
        if (world.Active.Food?.Cup is not { } cup) return;
        cup.Leave(TakingCup);
        if (!cup.Visible) return;
        if (TakingCup) cup.Hide();
        else if (world.Active != world.Layout.Resolve(CupHome))
        {
            cup.Hide();
            world.Layout.Resolve(CupHome).Food!.Cup.Arrive(false, false);
        }
    }

    internal void Commit(long trip)
    {
        if (trip != _trip || _order == null) return;
        if (_carried != null)
        {
            _source!.Show();
            _source = null;
            _carried.Hide();
            _carried.QueueFree();
            _carried = null;
        }
        var order = _order;
        _order = null;
        var food = world.Active.Food!;
        if (order.Choice == MeadowChoice.Cup)
        {
            food.Cup.Arrive(true, false);
            return;
        }

        var source = world.Layout.Resolve(world.Travel.Current).Food!.Basket;
        if (order.Commit(trip, world.Stock) is not { } fruit) return;
        source.Reconcile();
        if (source != food.Basket) food.Basket.Reconcile();
        var home = world.KitchenSeen ? world.KitchenFood : world.MeadowFood;
        home.Basket.Refresh(world.KitchenSeen);
        food.Basket.Receive(fruit, world.Pet.GlobalPosition + new Godot.Vector3(1, 0, .6f));
    }
}
