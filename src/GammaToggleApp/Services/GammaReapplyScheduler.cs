using System.Windows.Threading;

namespace GammaToggleApp.Services;

public sealed class GammaReapplyScheduler
{
    private static readonly TimeSpan IdleInterval = TimeSpan.FromMilliseconds(2500);
    private static readonly TimeSpan BoostInterval = TimeSpan.FromMilliseconds(750);
    private static readonly TimeSpan LockInterval = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan BoostDuration = TimeSpan.FromSeconds(5);

    private readonly DispatcherTimer _timer;
    private DateTime _boostUntilUtc = DateTime.MinValue;
    private bool _gammaLockEnabled = true;

    public GammaReapplyScheduler(Action tick)
    {
        _timer = new DispatcherTimer { Interval = IdleInterval };
        _timer.Tick += (_, _) =>
        {
            UpdateInterval();
            tick();
        };
    }

    public void Start() => _timer.Start();

    public void Stop() => _timer.Stop();

    public void Boost() => _boostUntilUtc = DateTime.UtcNow.Add(BoostDuration);

    public void SetGammaLock(bool enabled)
    {
        _gammaLockEnabled = enabled;
        UpdateInterval();
    }

    private void UpdateInterval()
    {
        TimeSpan target;
        if (DateTime.UtcNow < _boostUntilUtc)
        {
            target = BoostInterval;
        }
        else if (_gammaLockEnabled)
        {
            target = LockInterval;
        }
        else
        {
            target = IdleInterval;
        }

        if (_timer.Interval != target)
        {
            _timer.Interval = target;
        }
    }
}
