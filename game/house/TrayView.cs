using Godot;
using Pets.Rules;
using System;

namespace Pets;

public partial class TrayView : Node3D
{
    internal BedTray Tray { get; } = new();
    internal CupView Mug { get; private set; } = null!;
    private WorldStage _world = null!;
    private BasketView _basket = null!;
    private Vector3 _food, _drink;
    private double _refresh;
    private Tween? _fade;
    public string Source { get; private set; } = "";

    internal void Bind(WorldStage world)
    {
        _world = world;
        _basket = GetNode<BasketView>("../Basket");
        Mug = GetNode<CupView>("../BedCup");
        _food = Position + GetNode<Node3D>("Model/FoodSeat").Position;
        _drink = Position + GetNode<Node3D>("Model/DrinkSeat").Position;
        _basket.BindTray(this, _food);
        SetProcess(false);
    }

    internal void Open()
    {
        if (Tray.IsOpen) return;
        Present(Tray.Open(_world.Snapshot()), true);
    }

    internal void Restore(TrayState state)
    {
        if (!state.Open) return;
        Tray.Restore(state);
        Present(Current(), false);
    }

    private TrayOffer Current() => Tray.Offer(_world.Stock.CaptureAtRest(),_world.Orchard.State,_world.Garden.State);

    private void Present(TrayOffer offer, bool animate)
    {
        _fade?.Kill();
        Show();
        Scale = Vector3.One;
        if (animate)
        {
            Scale = new(.93f,.86f,.93f);
            _fade = CreateTween();
            _fade.TweenProperty(this,"scale",Vector3.One,.24).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        Mug.OnTray(this, _drink);
        Display(offer);
        SetProcess(true);
    }

    private void Display(TrayOffer offer)
    {
        Source = offer.Source.ToString();
        _basket.ShowTray(offer,_food);
        _refresh = .25;
    }

    public override void _Process(double delta)
    {
        if (_basket.Choosing || _world.Pointer.CapturedId != 0 || _world.PantryPanel.Visible) return;
        _refresh -= delta;
        // A tree can ripen while the child is still using the table.
        if (_basket.RefreshTray || (_refresh <= 0 && Source == nameof(TraySource.Magic))) Display(Current());
    }

    // Only the first extraction reaches the original slot. Further bites use the loose id.
    internal Guid Take(TrayOffer offer)
    {
        var id = offer.Source switch
        {
            TraySource.Loose => offer.Id,
            TraySource.Pot => _world.Garden.PickForTray(offer.Pot,offer.Slot),
            TraySource.Tree => _world.Orchard.PickForTray(offer.Kind,offer.Slot),
            _ => Guid.Empty
        };
        if (id == Guid.Empty) throw new InvalidOperationException("The offered fruit is unavailable.");
        _world.Stock.Move(id,Location.Bedroom);
        for (int i=0; i<6; i++)
            _world.Layout.Resolve((Location)i).Food!.Basket.Reconcile();
        _world.SyncBaskets();
        return id;
    }

    internal void Close()
    {
        if (!Tray.IsOpen) return;
        SetProcess(false);
        _fade?.Kill();
        _basket.HideTray();
        Mug.ReleaseGrip();
        Mug.Hide();
        Tray.Close();
        Source = "";
        Hide();
    }
}
