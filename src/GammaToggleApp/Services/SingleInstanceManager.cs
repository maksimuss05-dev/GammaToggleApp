namespace GammaToggleApp.Services;

public sealed class SingleInstanceManager : IDisposable
{
    private const string MutexName = @"Local\GammaToggleApp.SingleInstance";
    private const string ShowEventName = @"Local\GammaToggleApp.ShowWindow";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private readonly CancellationTokenSource _listenCts = new();
    private bool _disposed;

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

        var primaryShowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        manager = new SingleInstanceManager(mutex, primaryShowEvent);
        return true;
    }

    public void ListenForShowRequests(Action showAction)
    {
        Task.Run(() =>
        {
            while (!_listenCts.IsCancellationRequested)
            {
                try
                {
                    if (!_showEvent.WaitOne(TimeSpan.FromMilliseconds(250)))
                    {
                        continue;
                    }

                    System.Windows.Application.Current.Dispatcher.Invoke(showAction);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        }, _listenCts.Token);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _listenCts.Cancel();
        _showEvent.Dispose();
        _mutex.Dispose();
        _disposed = true;
    }
}
