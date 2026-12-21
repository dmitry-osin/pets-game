using System;
using System.Runtime.InteropServices;
using Godot;
using Pets.Rules;

namespace Pets.Windows;

// Listen only to our own Godot window and the current Windows session.
internal sealed class WindowEvents : IDisposable
{
    private const uint SessionChange = 0x02B1;
    private const uint PowerBroadcast = 0x0218;
    private const nuint SessionLock = 7;
    private const nuint SessionUnlock = 8;
    private const nuint Suspend = 4;
    private const nuint ResumeAutomatic = 18;
    private const nuint ResumeFromSuspend = 7;
    private const nuint ListenerId = 1;

    private readonly WindowCallback _callback;
    private nint _handle;
    private bool _registered;
    private InterruptKind? _interrupted;

    private readonly Window _window;
    private readonly Action _askExit;
    private readonly bool _autoQuit;

    public WindowEvents(Window window, Action askExit)
    {
        _window = window;
        _askExit = askExit;
        // Godot routes the window close button and Alt+F4 through the same signal.
        _autoQuit = window.GetTree().AutoAcceptQuit;
        window.GetTree().AutoAcceptQuit = false;
        window.CloseRequested += askExit;
        _callback = Observe;
        if (!OperatingSystem.IsWindows() || DisplayServer.GetName() == "headless")
            return;

        var handle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        if (handle != 0 && SetWindowSubclass(handle, _callback, ListenerId, 0))
        {
            _handle = handle;
            _registered = WTSRegisterSessionNotification(handle, 0);
        }

        if (!_registered)
        {
            RequireConfirmationOnReturn = true;
            GD.PushWarning("Windows session notifications unavailable. Resume will require confirmation.");
        }
    }

    public bool RequireConfirmationOnReturn { get; }

    public bool Minimized => _handle != 0 && _window.Mode == Window.ModeEnum.Minimized;

    public InterruptKind? TakeInterruption()
    {
        var interrupted = _interrupted;
        _interrupted = null;
        return interrupted;
    }

    private nint Observe(nint window, uint message, nuint code, nint parameter, nuint id, nuint data)
    {
        // Windows delivers these on the window thread. Apply the pause in Godot, outside the callback.
        if (message == SessionChange && code is SessionLock or SessionUnlock)
            _interrupted = InterruptKind.Lock;
        if (message == PowerBroadcast && code is Suspend or ResumeAutomatic or ResumeFromSuspend)
            _interrupted = InterruptKind.Sleep;

        return DefSubclassProc(window, message, code, parameter);
    }

    public void Dispose()
    {
        _window.CloseRequested -= _askExit;
        _window.GetTree().AutoAcceptQuit = _autoQuit;
        if (_handle == 0)
            return;

        if (_registered && !WTSUnRegisterSessionNotification(_handle))
            GD.PushWarning("Could not unregister Windows session notifications.");
        if (!RemoveWindowSubclass(_handle, _callback, ListenerId))
            GD.PushWarning("Could not detach the window listener.");
        _handle = 0;
    }

    private delegate nint WindowCallback(nint window, uint message, nuint code, nint parameter,
        nuint id, nuint data);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(nint window, WindowCallback callback, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(nint window, WindowCallback callback, nuint id);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint window, uint message, nuint code, nint parameter);

    [DllImport("wtsapi32.dll")]
    private static extern bool WTSRegisterSessionNotification(nint window, uint flags);

    [DllImport("wtsapi32.dll")]
    private static extern bool WTSUnRegisterSessionNotification(nint window);
}
