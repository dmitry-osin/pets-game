namespace Pets.Rules;

public enum ServingKind { Bite, Sip }

// The sequence belongs to the feeding interaction, never to the fruit or the save file.
public readonly record struct Serving(long Session, long Token, ServingKind Kind);

public sealed class CareDay(long session, bool ate = false, bool drank = false)
{
    private long _lastToken;

    public bool Ate { get; private set; } = ate;
    public bool Drank { get; private set; } = drank;
    public bool ReadyForBed => Ate && Drank;

    public bool Record(Serving serving) => serving.Session == session && Record(serving.Kind, serving.Token);

    public bool Record(ServingKind kind, long token)
    {
        // One monotonically increasing sequence covers both bites and sips.
        if (token <= _lastToken) return false;
        switch (kind)
        {
            case ServingKind.Bite: Ate = true; break;
            case ServingKind.Sip: Drank = true; break;
            default: return false;
        }
        _lastToken = token;
        return true;
    }
}
