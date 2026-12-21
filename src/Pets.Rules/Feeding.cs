using System;

namespace Pets.Rules;

public sealed class Feeding
{
    private long _sequence;
    private long _portion;

    public Target Item { get; private set; }
    public bool Chewing { get; private set; }

    public void Offer(Target item)
    {
        if (item.Kind != TargetKind.Object)
            throw new ArgumentException("Expected a serving item.", nameof(item));
        Withdraw();
        Item = item;
    }

    public Serving BeginPortion(long session, ServingKind kind) => new(session, BeginPortion(), kind);

    public long BeginPortion()
    {
        if (Item == default || _portion != 0)
            throw new InvalidOperationException("No item or previous portion still active.");
        return _portion = ++_sequence;
    }

    public bool Contact(long token)
    {
        if (token == 0 || _portion != token || Chewing)
            return false;
        Chewing = true;
        return true;
    }

    public void Withdraw()
    {
        Item = default;
        if (!Chewing)
            _portion = 0;
    }

    public void Finish(long token)
    {
        if (token != _portion)
            return;
        _portion = 0;
        Chewing = false;
    }
}
