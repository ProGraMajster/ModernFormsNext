using System;
using System.ComponentModel;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext
{
    /// <summary>
    /// Implements a timer that raises an event at user-defined intervals.
    /// This timer is intended for UI-related scenarios and raises its <see cref="Tick"/>
    /// event on the UI thread.
    /// </summary>
    /// <remarks>
    /// Use this component when periodic work must be performed on the UI thread,
    /// such as updating UI state, animations, or scheduling lightweight tasks.
    ///
    /// This timer uses <see cref="DispatcherTimer"/> internally and is therefore
    /// integrated with the current UI dispatcher. Configure it on the UI thread and dispose it
    /// with its owner. A synchronous handler failure stops the current schedule.
    /// </remarks>
    /// <example>
    /// <code>
    /// var timer = new ModernFormsNext.Timer { Interval = 500 };
    /// timer.Tick += (_, _) => timer.Dispose();
    /// timer.Start();
    /// </code>
    /// </example>
    public class Timer : Component
    {
        private DispatcherTimer? dispatcherTimer;
        private int interval = 100;
        private EventHandler? onTimer;

        /// <summary>
        /// Initializes a new instance of the <see cref="Timer"/> class.
        /// </summary>
        public Timer()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Timer"/> class and adds it to the specified container.
        /// </summary>
        /// <param name="container">The component container that owns the timer.</param>
        /// <exception cref="ArgumentNullException"><paramref name="container"/> is <see langword="null"/>.</exception>
        public Timer(IContainer container) : this()
        {
            ArgumentNullException.ThrowIfNull(container);

            container.Add(this);
        }

        /// <summary>
        /// Occurs when the specified timer interval has elapsed and the timer is enabled.
        /// </summary>
        /// <remarks>
        /// Handlers run synchronously in subscription order. An exception skips later handlers and
        /// propagates to the dispatcher operation. The timer stops unless the handler explicitly
        /// called <see cref="Stop"/> then <see cref="Start"/>. The operation task is not exposed.
        /// </remarks>
        public event EventHandler Tick
        {
            add => onTimer += value;
            remove => onTimer -= value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the timer is running.
        /// </summary>
        /// <value>False initially. True while scheduled or delivering a tick.</value>
        [DefaultValue(false)]
        public bool Enabled
        {
            // A failed tick can stop the dispatcher timer after OnTick unwinds.
            get => dispatcherTimer?.IsEnabled ?? false;
            set
            {
                if (Enabled == value)
                    return;

                if (value)
                    StartTimer();
                else
                    StopTimer();
            }
        }

        /// <summary>
        /// Gets or sets the time, in milliseconds, between timer ticks.
        /// </summary>
        /// <value>1 through <see cref="int.MaxValue"/> milliseconds. Defaults to 100.</value>
        /// <remarks>Changing this value updates a waiting deadline.</remarks>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the value is less than 1.
        /// </exception>
        [DefaultValue(100)]
        public int Interval
        {
            get => interval;
            set
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

                if (interval == value)
                    return;

                interval = value;

                if (dispatcherTimer is not null)
                    dispatcherTimer.Interval = TimeSpan.FromMilliseconds(interval);
            }
        }

        /// <summary>
        /// Starts the timer, including after a failed tick. Does nothing while enabled.
        /// </summary>
        public void Start() => Enabled = true;

        /// <summary>
        /// Cancels pending ticks without interrupting an executing handler.
        /// </summary>
        public void Stop() => Enabled = false;

        /// <summary>
        /// Raises the <see cref="Tick"/> event.
        /// </summary>
        /// <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
        /// <remarks>
        /// Call the base implementation to notify subscribers. During dispatcher delivery, exceptions
        /// escaping an override follow the same stop policy as <see cref="Tick"/> handler failures.
        /// </remarks>
        protected virtual void OnTick(EventArgs e)
        {
            onTimer?.Invoke(this, e);
        }

        private void StartTimer()
        {
            if (dispatcherTimer is null)
            {
                dispatcherTimer = new DispatcherTimer();
                dispatcherTimer.Tick += DispatcherTimer_Tick;
            }

            dispatcherTimer.Interval = TimeSpan.FromMilliseconds(interval);
            dispatcherTimer.Start();
        }

        private void StopTimer()
        {
            dispatcherTimer?.Stop();
        }

        private void DispatcherTimer_Tick(object? sender, EventArgs e)
        {
            OnTick(EventArgs.Empty);
        }

        /// <summary>
        /// Stops the timer and detaches its handlers when disposing managed resources.
        /// </summary>
        /// <param name="disposing">
        /// <see langword="true"/> to release managed resources; otherwise, <see langword="false"/>.
        /// </param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopTimer();

                if (dispatcherTimer is not null)
                {
                    dispatcherTimer.Tick -= DispatcherTimer_Tick;
                    dispatcherTimer = null;
                }

                onTimer = null;
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Returns a string that represents the current timer.
        /// </summary>
        /// <returns>A string containing the type name and interval.</returns>
        public override string ToString()
        {
            return $"{base.ToString()}, Interval: {Interval}";
        }
    }
}
