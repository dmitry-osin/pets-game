namespace Pets.Rules;

public enum Zone { Head, Back, Side, Belly, Nose, Antenna }
public enum Response { None, Nuzzle, Stretch, Tickle, Wrinkle, Flick }
public readonly record struct Reaction(Response Kind, float Strength, bool Roll, int Variant);

public sealed class TouchState
{
    private readonly int[] _variations = new int[(int)Response.Flick + 1];
    private Response _kind;
    private int _variant;
    private bool _roll;

    public Reaction Apply(Zone zone, Intent intent, long durationMs)
    {
        if (_kind == Response.None)
        {
            _kind = Recognize(zone, intent);
            if (_kind == Response.None)
                return default;

            ref int next = ref _variations[(int)_kind];
            _variant = next;
            next = (next + 1) % 3;
        }

        if (zone == Zone.Belly && intent == Intent.Drag)
            _kind = Response.Tickle;

        if (_kind is Response.Nuzzle or Response.Stretch)
            _roll |= durationMs >= 2800;
        if (_kind == Response.Tickle)
            _roll |= zone == Zone.Belly || durationMs >= 350;

        float strength = 0.4f + 0.6f * System.Math.Clamp(durationMs / 1500f, 0, 1);
        return new(_kind, strength, _roll, _variant);
    }

    private static Response Recognize(Zone zone, Intent intent) => (zone, intent) switch
    {
        (Zone.Nose, Intent.Click) => Response.Wrinkle,
        (Zone.Antenna, Intent.Click) => Response.Flick,
        (Zone.Side or Zone.Belly, Intent.Drag) => Response.Tickle,
        (Zone.Back, Intent.Drag) => Response.Stretch,
        (_, Intent.Drag) => Response.Nuzzle,
        _ => Response.None
    };

    public void End()
    {
        _kind = Response.None;
        _roll = false;
    }
}
