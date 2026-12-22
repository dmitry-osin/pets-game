using System.Threading.Tasks;
using Godot;
using Pets.Rules;
using Pets.Storage;

namespace Pets;

// All callbacks and snapshot capture run on the scene thread. Only the queue touches
// the store during play. The launcher owns the choice of profile and storage root.
public partial class SaveCoordinator : Node
{
    private readonly SaveSchedule _schedule = new();
    private SaveNotice _notice = null!;
    private PauseController _pause = null!;
    private WorldSession? _session;
    private WorldStore? _store;
    private WriteQueue? _queue;
    private Task<WriteResult>? _write;
    private double _sampleAt;
    private MenuAction _leaving;
    private FinishChoice? _publishing;
    private WorldSnapshot? _publication;
    internal event System.Action? StartReady;
    private bool _retrying, _artReported;
    internal bool LoadFailed { get; private set; }
    internal bool Blocked => LoadFailed || _publishing.HasValue || _leaving != MenuAction.None || _notice?.Visible == true;
    private static double Now => Time.GetTicksMsec() / 1000.0;

    public override void _Ready()
    {
        _notice = GetNode<SaveNotice>("SaveNotice");
        _pause = GetNode<PauseController>("../Pause");
        _notice.ActionPressed += Respond;
        SetProcess(false);
    }

    // Called after the launcher attaches the opened snapshot. A rejected open
    // must never reach the normal exit/flush path.
    internal void Bind(WorldSession session, OpenResult opened)
    {
        if (_session != null || LoadFailed) throw new System.InvalidOperationException("Already bound.");
        _store = opened.Store;
        if (_store == null || opened.Status is not (LoadStatus.Success or LoadStatus.Empty) ||
            opened.State?.Revision >= long.MaxValue - 1)
        {
            StopSaving(opened.Status);
            return;
        }

        _session = session;
        _session.Draft = opened.Draft;
        _queue = new WriteQueue((state,draft) => _store.CommitDraft(state,draft));
        _session.SaveRequested += Request;
        _session.PublishRequested += Publish;
        var notice = _pause.GetNode<Label>("Panel/Settings/Recovered");
        notice.Visible = opened.Recovered;
        if (opened.ArtUnavailable) ReportArt();
        SetProcess(true);
    }

    private void ReportArt()
    {
        _artReported = true;
        var notice = _pause.GetNode<Label>("Panel/Settings/Recovered");
        notice.Text = (notice.Visible ? "Мир восстановлен. " : "") +
            "Взрослым. Не удалось открыть рисунок. Его файлы сохранены.";
        notice.Visible = true;
    }

    private void StopSaving(LoadStatus status)
    {
        LoadFailed = true;
        _notice.ReadError(status);
        _pause.RefreshSaveBlock();
    }

    internal bool Writing => _write != null;

    private bool MayWrite => _session != null && (_session.Launch.CanSave ||
        (_session.Launch.Mode == EntryMode.Start && _session.AudioPending));

    internal void Request(SaveReason reason)
    {
        if (!MayWrite || Blocked) return;
        double now = Now;
        _schedule.Request(reason, now);
        if (_schedule.Due(now)) Submit();
    }

    private void Submit()
    {
        if (!_session!.CanCapture)
        {
            StopSaving(LoadStatus.Invalid);
            return;
        }
        var state = _session.Capture();
        _write = _queue!.Enqueue(state, _session.Draft);
        _schedule.Submitted();
    }

    internal Task<WriteResult> FlushAsync()
    {
        if (_queue == null) return Task.FromResult(WriteResult.Closed);
        if (!MayWrite) return _write ?? Task.FromResult(WriteResult.Success);
        Request(SaveReason.Boundary);
        return LoadFailed ? Task.FromResult(WriteResult.Invalid) : _write ?? Task.FromResult(WriteResult.Failed);
    }

    private void Publish(FinishChoice choice)
    {
        if (Blocked || !MayWrite) return;
        // First make the exact draft recoverable, even on a click immediately after a stroke.
        _ = FlushAsync();
        if (LoadFailed || _session!.Draft == null) return;
        _publishing = choice;
        _pause.RefreshSaveBlock();
    }

    private void AdvancePublication(FinishChoice choice)
    {
        if (_publication == null)
        {
            if (!_session!.CanCapture)
            {
                StopSaving(LoadStatus.Invalid);
                return;
            }
            // Keep the live canvas and the previous revision until the queue confirms BOTH files and index.
            _publication = _session.Publication(choice);
            _write = _queue!.Enqueue(_publication, _session.Draft);
            return;
        }
        _session!.Published(_publication, choice);
        _publication = null;
        _publishing = null;
        _pause.RefreshSaveBlock();
    }

    internal void ConfirmExit() => Leave(MenuAction.Exit);

    internal void Leave(MenuAction destination)
    {
        if (LoadFailed)
        {
            if (destination == MenuAction.Exit) GetTree().Quit();
            return;
        }
        if (Blocked || destination == MenuAction.None) return;
        // Freeze the scene until the last snapshot (including any retry) is durable.
        _ = FlushAsync();
        if (LoadFailed) return;
        _leaving = destination;
        _pause.RefreshSaveBlock();
        if (!Writing) FinishLeaving();
    }

    private void FinishLeaving()
    {
        if (_leaving == MenuAction.Exit)
        {
            GetTree().Quit();
            return;
        }
        _leaving = MenuAction.None;
        StartReady?.Invoke();
    }

    public override void _Process(double delta)
    {
        if (!_artReported && _store?.Art.Unavailable == true) ReportArt();
        if (_write is { IsCompleted: true } completed)
        {
            _write = null;
            if (LoadFailed) return;
            if (completed.Result != WriteResult.Success)
            {
                _notice.WriteError();
                _pause.RefreshSaveBlock();
                return;
            }
            if (_retrying)
            {
                _retrying = false;
                _notice.Hide();
                if (_leaving == MenuAction.None && !_publishing.HasValue) _pause.RefreshSaveBlock();
            }
            if (_publishing is { } choice)
            {
                AdvancePublication(choice);
                return;
            }
            if (_leaving != MenuAction.None)
            {
                FinishLeaving();
                return;
            }
        }

        if (Blocked || !MayWrite) return;
        double now = Now;
        if (!GetTree().Paused && now >= _sampleAt)
        {
            _sampleAt = now + 0.1;
            _session!.ObserveChanges();
        }
        if (_schedule.Due(now)) Submit();
    }

    private void Respond()
    {
        if (LoadFailed)
        {
            ConfirmExit();
            return;
        }
        if (_write != null) return;
        _notice.Saving();
        _retrying = true;
        _write = _queue!.Retry();
    }

    public override void _ExitTree()
    {
        _notice.ActionPressed -= Respond;
        if (_session != null)
        {
            _session.SaveRequested -= Request;
            _session.PublishRequested -= Publish;
        }
        // A forced scene removal cannot receive callbacks. The worker uses no nodes.
        var store = _store;
        if (store == null) return;
        if (_write is { IsCompleted: false } pending)
            _ = pending.ContinueWith(_ => store.Dispose(), TaskScheduler.Default);
        else store.Dispose();
    }
}
