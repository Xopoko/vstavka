using System.Security.Principal;

namespace Vstavka.Platform.Windows;

/// <summary>Local Windows builds keep their file lock and signal the process holding it.</summary>
public sealed class WindowsPreviewSignals : IDisposable
{
    private readonly EventWaitHandle _open;
    private readonly EventWaitHandle _update;
    private readonly RegisteredWaitHandle _openWait;
    private readonly RegisteredWaitHandle _updateWait;

    public WindowsPreviewSignals(Action open, Action prepareUpdate) : this(SessionName(), open, prepareUpdate) { }

    internal WindowsPreviewSignals(string name, Action open, Action prepareUpdate)
    {
        _open = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Open");
        _update = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".PrepareUpdate");
        _openWait = ThreadPool.RegisterWaitForSingleObject(_open, (_, _) => open(), null, Timeout.Infinite, false);
        _updateWait = ThreadPool.RegisterWaitForSingleObject(_update, (_, _) => prepareUpdate(), null, Timeout.Infinite, false);
    }

    private static string SessionName()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException();
        using var identity = WindowsIdentity.GetCurrent();
        return $@"Local\Vstavka.Preview.{identity.User!.Value}";
    }

    public static bool RequestOpen() => RequestOpen(SessionName());

    internal static bool RequestOpen(string name)
    {
        if (!OperatingSystem.IsWindows() || !EventWaitHandle.TryOpenExisting(name + ".Open", out var signal))
            return false;
        using (signal)
            return signal.Set();
    }

    public void Dispose()
    {
        _openWait.Unregister(null);
        _updateWait.Unregister(null);
        _open.Dispose();
        _update.Dispose();
    }
}
