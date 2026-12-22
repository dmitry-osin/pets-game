using Godot;
using Pets.Rules;

namespace Pets;

public partial class BasketView
{
    private TrayView? _tray;
    private TrayOffer _offer;
    private int _sample, _hidden;
    private Vector3 _plate;

    internal bool Magic => _sample != 0 && _chosen == _sample && _offer.Source == TraySource.Magic;
    internal bool PendingTrayFruit => _sample != 0 && _chosen == _sample && !Magic;

    // Looking at the map must not pick a fruit. Claim it only on a confirmed departure.
    internal void PrepareTransfer()
    {
        if (!PendingTrayFruit) return;
        ExtractSample();
        var beside = GetParent<LocationView>().Stage.Pet.GlobalPosition + new Vector3(1,0,1);
        _home = Landing(beside) + Vector3.Up * Chosen.RestHeight;
    }

    internal bool RefreshTray { get; private set; }

    internal void BindTray(TrayView tray, Vector3 seat)
    {
        _tray = tray;
        _willow.Position = seat;
        for (int i=0; i<_anchors.Length; i++) _anchors[i] += seat;
    }

    internal void ShowTray(TrayOffer offer, Vector3 seat)
    {
        RefreshTray = false;
        if (_sample != 0 && offer == _offer) return;
        ClearSample();
        _offer = offer;
        if (offer.Source == TraySource.Basket)
        {
            Refresh(true);
            return;
        }
        _willow.Hide();
        // Keep the original in its location until use. Hide a same-room projection.
        foreach (var (id, guid) in _loose)
            if (guid == offer.Id)
            {
                _hidden = id;
                _fruit[id].Hide();
                break;
            }
        _sample = Create(offer.Kind, offer.Remaining, offer.Peeled, seat);
        var fruit = _fruit[_sample];
        _plate = seat + Vector3.Up * fruit.RestHeight;
        fruit.Position = _plate;
        if (offer.Source == TraySource.Magic) _glow.Burst(0,_plate);
    }

    private void ClearSample()
    {
        if (_sample != 0) RemoveFruit(_sample);
        if (_fruit.TryGetValue(_hidden,out var hidden)) hidden.Show();
        _hidden = _sample = 0;
    }

    internal void HideTray()
    {
        Cancel();
        ClearSample();
        _willow.Hide();
        for (int i=0; i<3; i++) ClearSeat(i);
        RefreshTray = false;
    }

    private bool ExtractSample()
    {
        if (Magic) return false;
        var id = _tray!.Take(_offer);
        if (_hidden != 0) RemoveFruit(_hidden);
        _loose.Add(_chosen,id);
        _hidden = _sample = 0;
        RefreshTray = true;
        return true;
    }
}
