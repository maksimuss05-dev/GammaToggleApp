namespace GammaToggleApp.Services;

public sealed class SingleInstanceManager : IDisposable
{
    private const string MutexName = @"Local\GammaToggleApp.SingleInstance";
    private const string ShowEventName = @"Local\GammaToggleApp.ShowWindow";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private RegisteredWaitHandle? _listener;
    private volatile bool _disposed;

    private SingleInstanceManager(Mutex mutex, EventWaitHandle showEvent)
    {
        _mutex = mutex;
        _showEvent = showEvent;
    }

    public static bool TryBecomePrimary(out SingleInstanceManager? manager)
    {
        manager = null;
        var mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            try
            {
                using var showEvent = EventWaitHandle.OpenExisting(ShowEventName);
                showEvent.Set();
            }
            catch
            {
                // Primary instance may still be starting.
            }

            return false;
        }

        try
        {
            var primaryShowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            manager = new SingleInstanceManager(mutex, primaryShowEvent);
            return true;
        }
        catch
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
            throw;
        }
    }

    public void ListenForShowRequests(Action showAction)
    {
        var dispatcher = System.Windows.Application.Current.Dispatcher;
        _listener = ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, _) =>
        {
            if (!_disposed)
            {
                dispatcher.BeginInvoke(() =>
                {
                    if (!_disposed)
                    {
                        showAction();
                    }
                });
            }
        }, null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _listener?.Unregister(null);
        _showEvent.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
