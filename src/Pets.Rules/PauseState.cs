namespace Pets.Rules;

public sealed class PauseState
{
    private long? _lostAt;
    private bool _manual;
    private bool _needsConfirmation;

    public bool IsPaused => _lostAt.HasValue || _manual || _needsConfirmation;

    public void LoseFocus(long ms) => _lostAt ??= ms;

    public void Return(long ms, bool locked) =>
        Return(ms, locked ? InterruptKind.Lock : InterruptKind.Focus);

    public void Return(long ms, InterruptKind cause)
    {
        var result = ResumePolicy.Resolve(cause, ms - (_lostAt ?? ms), _manual);
        _needsConfirmation |= result == ResumeMode.Wait;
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
