using System.Windows.Threading;

namespace GammaToggleApp.Services;

internal sealed class GammaReapplyScheduler : IDisposable
{
    private readonly DispatcherTimer _timer;

    internal GammaReapplyScheduler(Action tick)
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background);
        _timer.Tick += (_, _) => tick();
    }

    internal void Configure(bool enabled, bool lockEnabled, bool pollForeground)
    {
        if (!enabled || (!lockEnabled && !pollForeground))
        {
            _timer.Stop();
            return;
        }

        var interval = TimeSpan.FromMilliseconds(lockEnabled ? 400 : 2500);
        if (_timer.Interval != interval)
        {
            _timer.Interval = interval;
        }
        _timer.Start();
    }

    public void Dispose() => _timer.Stop();
}
