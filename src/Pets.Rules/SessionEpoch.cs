namespace Pets.Rules;

public sealed class SessionEpoch
{
    private long _serial;
    private long _active;

    public long Attach() => _active = ++_serial;

    public bool Accepts(long epoch) => epoch != 0 && epoch == _active;

    public bool Detach(long epoch)
    {
        if (!Accepts(epoch)) return false;
        _active = 0;
        return true;
    }
}
