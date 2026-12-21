using System;

namespace Pets.Rules;

public enum LoadStatus { Denied, Locked, Invalid, Unsupported, Empty, Success }
public enum EntryMode { Error, New, Start, Replay, Intro, Play }

public sealed class LaunchState
{
    private bool _introPending;
    public EntryMode Mode { get; private set; }
    public bool CanSave => Mode is EntryMode.New or EntryMode.Intro or EntryMode.Play;

    public EntryMode Select(LoadStatus status, bool introPending)
    {
        _introPending = introPending || status == LoadStatus.Empty;
        return Mode = status switch
        {
            LoadStatus.Empty => EntryMode.New,
            LoadStatus.Success => EntryMode.Start,
            _ => EntryMode.Error
        };
    }

    public WorldSnapshot Open(WorldSnapshot? existing, SettingsData settings) =>
        existing ?? (Mode == EntryMode.New
            ? WorldSnapshot.New(Guid.NewGuid()) with { Audio = settings.Audio }
            : throw new InvalidOperationException("Cannot create a replacement world."));

    public void Replay()
    {
        if (Mode == EntryMode.Start) Mode = EntryMode.Replay;
    }

    public void ReturnToStart()
    {
        if (Mode != EntryMode.Error) Mode = EntryMode.Start;
    }

    public EntryMode Continue()
    {
        if (Mode == EntryMode.Start) Mode = _introPending ? EntryMode.Intro : EntryMode.Play;
        return Mode;
    }

    public EntryMode FinishGreeting()
    {
        if (Mode == EntryMode.Replay) Mode = EntryMode.Start;
        else if (Mode is EntryMode.Intro or EntryMode.New)
        {
            _introPending = false;
            Mode = EntryMode.Play;
        }
        return Mode;
    }
}
