namespace Pets.Rules;

public sealed class PauseState
{
    private const long AutoResumeLimitMs = 30_000;
    private long? _lostAt;
    private bool _manual;
    private bool _needsConfirmation;

    public bool IsPaused => _lostAt.HasValue || _manual || _needsConfirmation;

    public void LoseFocus(long ms) => _lostAt ??= ms;

    public void Return(long ms, bool locked)
    {
        if (locked || (_lostAt is long start && ms - start >= AutoResumeLimitMs))
            _needsConfirmation = true;

        _lostAt = null;
    }

    public void Manual(bool paused) => _manual = paused;

    public void Resume()
    {
        if (_lostAt.HasValue)
            return;

        _needsConfirmation = false;
        _manual = false;
    }
}
