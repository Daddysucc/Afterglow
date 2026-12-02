using System;
using System.Threading;

namespace Afterglow.PlatformInterop;

public partial class Timer : IDisposable
{
    private readonly Action _tick;
    private readonly TimeSpan _firstTickDelay;
    private TimeSpan _interval;

    private readonly object _lock = new();
    private readonly System.Threading.Timer _internalTimer;

    private bool _isActive;
    private bool _isDisposed;

    public Timer(TimeSpan firstTickDelay, TimeSpan interval, Action tick)
    {
        _firstTickDelay = firstTickDelay;
        _interval = interval;
        _tick = tick;

        _internalTimer = new System.Threading.Timer(
            _ => Tick(),
            null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan
        );
    }

    public Timer(TimeSpan interval, Action callback)
        : this(TimeSpan.Zero, interval, callback) { }

    public TimeSpan Interval => _interval;

    private void Tick()
    {
        // Prevent multiple reentry
        if (!System.Threading.Monitor.TryEnter(_lock))
            return;

        try
        {
            // Prevent executing when already disposed (race condition)
            if (_isDisposed)
                return;

            _tick();
        }
        finally
        {
            System.Threading.Monitor.Exit(_lock);
        }
    }

    public void Start()
    {
        lock (_lock)
        {
            if (_isDisposed || _isActive)
                return;

            _internalTimer.Change(_firstTickDelay, _interval);
            _isActive = true;
        }
    }

    /// <summary>
    /// Changes how often the timer ticks. If it's running, the next tick comes after the given
    /// delay, and then at the new interval.
    /// </summary>
    public void ChangeInterval(TimeSpan interval, TimeSpan nextTickDelay)
    {
        lock (_lock)
        {
            if (_isDisposed)
                return;

            _interval = interval;

            if (_isActive)
                _internalTimer.Change(nextTickDelay, interval);
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (_isDisposed || !_isActive)
                return;

            _internalTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _isActive = false;
        }
    }

    public void Dispose()
    {
        // Lock so that the timer doesn't trigger after disposing
        lock (_lock)
        {
            if (_isDisposed)
                return;

            _isActive = false;
            _isDisposed = true;
            _internalTimer.Dispose();
        }
    }
}

public partial class Timer
{
    public static IDisposable QueueDelayedAction(TimeSpan delay, Action callback)
    {
        Timer? timer = null;
        timer = new Timer(
            delay,
            Timeout.InfiniteTimeSpan,
            () =>
            {
                try
                {
                    callback();
                }
                finally
                {
                    timer?.Dispose();
                }
            }
        );
        timer.Start();

        return timer;
    }
}
