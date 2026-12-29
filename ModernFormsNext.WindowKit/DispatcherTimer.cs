using System;
using ModernFormsNext.WindowKit.Reactive;

namespace ModernFormsNext.WindowKit.Threading;

/// <summary>Raises synchronous ticks on the UI dispatcher at a specified priority.</summary>
/// <remarks>
/// A successful tick schedules the next interval unless the handler stopped or restarted the timer.
/// A synchronous exception stops the current schedule and propagates to the dispatcher operation.
/// Call <see cref="Start"/> after failure to try again. Stop timers when their owner no longer needs them.
/// </remarks>
/// <example>
/// <code>
/// var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
/// timer.Tick += (_, _) => timer.Stop();
/// timer.Start();
/// </code>
/// </example>
public partial class DispatcherTimer
{
    /// <summary>Creates a stopped timer with a zero interval and background priority.</summary>
    public DispatcherTimer() : this(DispatcherPriority.Background)
    {
    }

    /// <summary>Creates a stopped UI timer with a zero interval.</summary>
    /// <param name="priority">The priority for dispatching ticks.</param>
    /// <exception cref="ArgumentException">The priority is inactive or outside the supported range.</exception>
    public DispatcherTimer(DispatcherPriority priority) : this(Threading.Dispatcher.UIThread, priority,
        TimeSpan.FromMilliseconds(0))
    {
    }

    /// <summary>Creates a stopped timer on the supplied dispatcher.</summary>
    internal DispatcherTimer(DispatcherPriority priority, Dispatcher dispatcher) : this(dispatcher, priority,
        TimeSpan.FromMilliseconds(0))
    {
    }

    /// <summary>Subscribes a handler and starts the UI timer immediately.</summary>
    /// <param name="interval">The delay before each tick, including the first.</param>
    /// <param name="priority">The priority for dispatching ticks.</param>
    /// <param name="callback">The synchronous <see cref="Tick"/> handler.</param>
    /// <exception cref="ArgumentNullException"><paramref name="callback"/> is null.</exception>
    /// <exception cref="ArgumentException">The priority is inactive or outside the supported range.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The delay is outside the <see cref="Interval"/> range.</exception>
    public DispatcherTimer(TimeSpan interval, DispatcherPriority priority, EventHandler callback)
        : this(Threading.Dispatcher.UIThread, priority, interval)
    {
        if (callback == null)
        {
            throw new ArgumentNullException("callback");
        }

        Tick += callback;
        Start();
    }

    /// <summary>
    ///     Gets the dispatcher this timer is associated with.
    /// </summary>
    /// <value>The dispatcher that invokes the handlers.</value>
    public Dispatcher Dispatcher
    {
        get { return _dispatcher; }
    }

    /// <summary>
    ///     Gets or sets whether the timer is running.
    /// </summary>
    /// <value>True while running, including during a tick. False after a failed tick unless explicitly restarted.</value>
    public bool IsEnabled
    {
        get { return _isEnabled; }

        set
        {
            lock (_instanceLock)
            {
                if (!value && _isEnabled)
                {
                    Stop();
                }
                else if (value && !_isEnabled)
                {
                    Start();
                }
            }
        }
    }

    /// <summary>
    ///     Gets or sets the time between timer ticks.
    /// </summary>
    /// <value>Zero through <see cref="int.MaxValue"/> milliseconds. The default is zero.</value>
    /// <remarks>Delays use whole milliseconds. Zero can queue work immediately. Changes update a waiting deadline.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The delay is negative or exceeds the maximum.</exception>
    public TimeSpan Interval
    {
        get { return _interval; }

        set
        {
            bool updateOSTimer = false;

            if (value.TotalMilliseconds < 0)
                throw new ArgumentOutOfRangeException("value",
                    "TimeSpan period must be greater than or equal to zero.");

            if (value.TotalMilliseconds > Int32.MaxValue)
                throw new ArgumentOutOfRangeException("value",
                    "TimeSpan period must be less than or equal to Int32.MaxValue.");

            lock (_instanceLock)
            {
                _interval = value;

                if (_isEnabled)
                {
                    DueTimeInMs = _dispatcher.Now + (long)_interval.TotalMilliseconds;
                    updateOSTimer = true;
                }
            }

            if (updateOSTimer)
            {
                _dispatcher.RescheduleTimers();
            }
        }
    }

    /// <summary>
    ///     Starts a stopped timer, including after failure. Does nothing while enabled.
    /// </summary>
    public void Start()
    {
        lock (_instanceLock)
        {
            if (!_isEnabled)
            {
                _isEnabled = true;

                Restart();
            }
        }
    }

    /// <summary>
    ///     Cancels a pending tick without interrupting an executing handler.
    /// </summary>
    public void Stop()
    {
        bool updateOSTimer = false;

        lock (_instanceLock)
        {
            if (_isEnabled)
            {
                _isEnabled = false;
                updateOSTimer = true;

                // If the operation is in the queue, abort it.
                if (_operation != null)
                {
                    _operation.Abort();
                    _operation = null;
                }
            }
        }

        if (updateOSTimer)
        {
            _dispatcher.RemoveTimer(this);
        }
    }
    
    /// <summary>Repeats an action on the UI dispatcher until it returns false or throws.</summary>
    /// <param name="action">The non-null synchronous callback. Exceptions propagate to the dispatcher operation.</param>
    /// <param name="interval">The requested delay before invocation.</param>
    /// <param name="priority">The dispatch priority, normally <see cref="DispatcherPriority.Default"/>.</param>
    /// <returns>A handle to dispose to cancel pending work.</returns>
    /// <exception cref="ArgumentException">The priority is inactive or outside the supported range.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The delay is outside the <see cref="Interval"/> range.</exception>
    public static IDisposable Run(Func<bool> action, TimeSpan interval, DispatcherPriority priority = default)
    {
        var timer = new DispatcherTimer(priority) { Interval = interval };

        timer.Tick += (s, e) =>
        {
            if (!action())
            {
                timer.Stop();
            }
        };

        timer.Start();

        return Disposable.Create(() => timer.Stop());
    }
    
    /// <summary>Invokes an action at most once on the UI dispatcher, even if it throws.</summary>
    /// <param name="action">The non-null synchronous callback. Exceptions propagate to the dispatcher operation.</param>
    /// <param name="interval">The requested delay before invocation.</param>
    /// <param name="priority">The dispatch priority, normally <see cref="DispatcherPriority.Default"/>.</param>
    /// <returns>A handle to dispose to cancel pending work.</returns>
    /// <exception cref="ArgumentException">The priority is inactive or outside the supported range.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The delay is outside the <see cref="Interval"/> range.</exception>
    public static IDisposable RunOnce(
        Action action,
        TimeSpan interval,
        DispatcherPriority priority = default)
    {
        interval = (interval != TimeSpan.Zero) ? interval : TimeSpan.FromTicks(1);
            
        var timer = new DispatcherTimer(priority) { Interval = interval };

        timer.Tick += (s, e) =>
        {
            action();
            timer.Stop();
        };

        timer.Start();

        return Disposable.Create(() => timer.Stop());
    }

    /// <summary>
    ///     Occurs when the specified timer interval has elapsed and the
    ///     timer is enabled.
    /// </summary>
    /// <remarks>
    /// Handlers run in subscription order. A synchronous exception skips remaining handlers and stops
    /// the timer unless the handler already called <see cref="Stop"/> then <see cref="Start"/>.
    /// The timer does not expose the dispatcher operation task.
    /// </remarks>
    public event EventHandler? Tick;

    /// <summary>
    ///     Any data that the caller wants to pass along with the timer.
    /// </summary>
    /// <value>Application data, initially null.</value>
    public object? Tag { get; set; }


    internal DispatcherTimer(Dispatcher dispatcher, DispatcherPriority priority, TimeSpan interval)
    {
        if (dispatcher == null)
        {
            throw new ArgumentNullException("dispatcher");
        }

        DispatcherPriority.Validate(priority, "priority");
        if (priority == DispatcherPriority.Inactive)
        {
            throw new ArgumentException("Specified priority is not valid.", "priority");
        }

        if (interval.TotalMilliseconds < 0)
            throw new ArgumentOutOfRangeException("interval", "TimeSpan period must be greater than or equal to zero.");

        if (interval.TotalMilliseconds > Int32.MaxValue)
            throw new ArgumentOutOfRangeException("interval",
                "TimeSpan period must be less than or equal to Int32.MaxValue.");


        _dispatcher = dispatcher;
        _priority = priority;
        _interval = interval;
    }

    private void Restart()
    {
        lock (_instanceLock)
        {
            if (!_isEnabled || _operation != null)
            {
                // Honor a stop or a replacement already scheduled by the handler.
                return;
            }

            // BeginInvoke a new operation.
            _operation = _dispatcher.InvokeAsync(FireTick, DispatcherPriority.Inactive);

            DueTimeInMs = _dispatcher.Now + (long)_interval.TotalMilliseconds;

            if (_interval.TotalMilliseconds == 0 && _dispatcher.CheckAccess())
            {
                // shortcut - just promote the item now
                Promote();
            }
            else
            {
                _dispatcher.AddTimer(this);
            }
        }
    }

    internal void Promote() // called from Dispatcher
    {
        lock (_instanceLock)
        {
            // Simply promote the operation to it's desired priority.
            if (_operation != null)
            {
                _operation.Priority = _priority;
            }
        }
    }

    private void FireTick()
    {
        // The operation has been invoked, so forget about it.
        _operation = null;

        try
        {
            Tick?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            lock (_instanceLock)
            {
                // Promotion already removed this tick from the timer list. Stop only this
                // schedule, leaving any replacement created by Stop followed by Start intact.
                if (_operation == null)
                    _isEnabled = false;
            }

            throw;
        }

        Restart();
    }

    // This is the object we use to synchronize access.
    private object _instanceLock = new object();

    // Note: We cannot BE a dispatcher-affinity object because we can be
    // created by a worker thread.  We are still associated with a
    // dispatcher (where we post the item) but we can be accessed
    // by any thread.
    private Dispatcher _dispatcher;

    private DispatcherPriority _priority; // NOTE: should be Priority
    private TimeSpan _interval;
    private DispatcherOperation? _operation;
    private bool _isEnabled;

    // used by Dispatcher
    internal long DueTimeInMs { get; private set; }
}
