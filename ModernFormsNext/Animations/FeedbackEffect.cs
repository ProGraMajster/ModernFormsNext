using System.ComponentModel;
using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Animations;

/// <summary>Draws a short decorative burst or cue above a control's content without receiving input.</summary>
/// <remarks>
/// Attach through <see cref="Control.InteractionEffects"/> and call on the UI thread.
/// A host has one shared feedback slot across all attached instances. Other interaction effects
/// are independent. Provide accessible status through the application before requesting decoration.
/// </remarks>
/// <example>
/// <code>
/// var feedback = new FeedbackEffect();
/// panel.InteractionEffects.Add(feedback);
/// save.Click += (_, _) => { status.Text = "Saved"; feedback.Play(new FeedbackOptions { Text = "+1" }); };
/// </code>
/// </example>
public sealed class FeedbackEffect : InteractionEffect
{
    private Run? current;
    private WindowBase? window;

    /// <summary>Gets whether this instance owns a live burst or cue, including while paused.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsPlaying => current is { Active: true };

    /// <summary>Replaces the host's current feedback with a bounded, repeatable visual.</summary>
    /// <param name="options">Immutable settings, or null for a default burst.</param>
    /// <returns>True if playback remains active. Disabled, hidden, detached, design-time and reduced-motion hosts skip playback.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A setting exceeds its documented bounds or no visual was requested.</exception>
    /// <exception cref="ObjectDisposedException">The icon or scheduler is disposed.</exception>
    /// <remarks>Validation precedes replacement. The first frame is invalidated immediately. Playback raises no dedicated events.</remarks>
    public bool Play(FeedbackOptions? options = null)
    {
        options ??= new FeedbackOptions();
        options.Validate();
        if (!Enabled || Target is not { Enabled: true, Visible: true, IsDisposed: false } target ||
            !CanPlay(target) || !target.InteractionEffects.Contains(this) || Scheduler.Policy.ShouldCompleteImmediately)
            return false;

        var effects = target.InteractionEffects;
        var run = new Run(this, options);
        // Retire without invalidating between owners. A synchronous repaint must see only the new slot.
        effects.Feedback?.Stop();
        current = run;
        effects.Feedback = this;
        try
        {
            // Window visibility is independent of Control.Visible. Listen only during playback.
            window = target.FindWindow();
            if (window is not null)
                window.VisibleChanged += WindowVisibilityChanged;
            run.Start(Scheduler);
            if (current == run)
                InvalidateTarget();
            return current == run && run.Active;
        }
        catch
        {
            if (current == run)
                Stop();
            throw;
        }
    }

    private static bool CanPlay(Control target)
    {
        // Visible can be overridden by a preview root. Only an active window adapter or
        // SkiaControlSurface root establishes a real hosting boundary.
        for (Control? node = target; node is not null; node = node.Parent)
        {
            if (node.Site?.DesignMode == true || node.Disposing || node.IsDisposed)
                return false;
            if (node.Parent is null)
                return node.IsCommandRoutingRoot && node.IsFocusRootAvailable &&
                    node.FindWindow() is not ({ Visible: false } or { Site.DesignMode: true });
        }
        return false;
    }

    /// <summary>Stops this instance on the UI thread and invalidates its previous frame. Safe to repeat.</summary>
    public void Cancel() => CancelCore();

    /// <inheritdoc/>
    protected override void CancelCore()
    {
        if (current is null)
            return;
        Stop();
        InvalidateTarget();
    }

    private void WindowVisibilityChanged(object? sender, EventArgs e)
    {
        if (window is { Visible: false })
            Cancel();
    }

    internal void Retire() => Stop();

    private void Stop(bool completed = false)
    {
        Run? previous = current;
        current = null;
        if (Target?.InteractionEffects is { } effects && effects.Feedback == this)
            effects.Feedback = null;
        if (window is not null)
        {
            window.VisibleChanged -= WindowVisibilityChanged;
            window = null;
        }
        if (!completed)
            previous?.Handle?.Cancel();
    }

    private void Advance(Run run, float progress)
    {
        if (current != run)
            return;
        run.Progress = progress;
        // A tick source can fire synchronously inside Start. Publish the first invalidation
        // from Play only after the handle is available for reentrant cancellation.
        if (run.Handle is null && progress < 1)
            return;
        if (progress >= 1)
            Stop(completed: true);
        try { InvalidateTarget(); }
        catch
        {
            if (current == run)
                Stop();
            throw;
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(InteractionEffectRenderContext context)
    {
        if (current is not { Active: true } run || Scheduler.Policy.ShouldCompleteImmediately)
            return;
        try
        {
            // Even a null custom interaction clip cannot extend decoration beyond its host.
            context.Canvas.ClipRect(new SKRect(0, 0, context.Bounds.Width, context.Bounds.Height));
            // Surface hosts already apply density to the canvas. Window buffers use device pixels.
            context.Canvas.Scale((float)context.Target.Scaling);
            run.Draw(context.Canvas, context.Target);
        }
        catch
        {
            if (current == run)
                Stop();
            throw;
        }
    }

    private readonly record struct Particle(float X, float Y, Color Color, bool Circle);

    private sealed class Run
    {
        private readonly WeakReference<FeedbackEffect> owner;
        private readonly FeedbackOptions options;
        private readonly Particle[] particles;

        internal Run(FeedbackEffect effect, FeedbackOptions options)
        {
            owner = new(effect);
            this.options = options;
            particles = new Particle[options.Count];
            uint seed = unchecked((uint)options.Seed);
            for (int i = 0; i < particles.Length; i++)
            {
                // Fixed integer sequence keeps launch geometry stable across runtimes.
                seed = unchecked(seed * 1664525u + 1013904223u);
                float fraction = (seed >> 8) / 16777216f;
                float radians = (options.Direction + (fraction - .5f) * options.Spread) * (MathF.PI / 180);
                bool circle = options.Shape == ConfettiShape.Circle || (options.Shape == ConfettiShape.Mixed && i % 2 == 0);
                particles[i] = new(MathF.Cos(radians) * options.Velocity, MathF.Sin(radians) * options.Velocity,
                    options.Palette[i % options.Palette.Count], circle);
            }
        }

        internal AnimationHandle? Handle { get; private set; }
        internal float Progress { get; set; }
        internal bool Active => Handle?.State is AnimationState.Running or AnimationState.Paused;

        internal void Start(AnimationScheduler scheduler)
        {
            // The scheduler owns only this bounded run. It cannot root the host or its window.
            try
            {
                Handle = scheduler.Start(this, "Feedback", Tick,
                    new AnimationOptions { Duration = options.Lifetime, Easing = Easings.Linear });
            }
            catch
            {
                scheduler.CancelAll(this);
                throw;
            }
        }

        private void Tick(float progress)
        {
            if (owner.TryGetTarget(out var effect))
                effect.Advance(this, progress);
            else
                Handle?.Cancel();
        }

        internal void Draw(SKCanvas canvas, Control target)
        {
            var origin = options.Origin ?? new PointF(target.Width / 2f, target.Height / 2f);
            float seconds = Progress * (float)options.Lifetime.TotalSeconds;
            float drop = options.Gravity * seconds * seconds / 2;
            using var paint = new SKPaint { IsAntialias = true };
            foreach (var particle in particles)
            {
                float x = origin.X + particle.X * seconds;
                float y = origin.Y + particle.Y * seconds + drop;
                Color color = particle.Color;
                paint.Color = new SKColor(color.R, color.G, color.B, (byte)MathF.Round(color.A * (1 - Progress)));
                if (particle.Circle)
                    canvas.DrawCircle(x, y, 3, paint);
                else
                    canvas.DrawRect(x - 4, y - 2, 8, 4, paint);
            }

            if (options.Icon is null && string.IsNullOrEmpty(options.Text))
                return;
            float travel = options.EaseOut ? Easings.CubicOut(Progress) : Progress;
            float cx = origin.X + options.Offset.X * travel;
            float cy = origin.Y + options.Offset.Y * travel;
            float opacity = options.Fade ? 1 - Progress : 1;
            float size = target.CurrentStyle.GetFontSize();
            if (options.Icon is { } icon)
            {
                ObjectDisposedException.ThrowIf(icon.Handle == IntPtr.Zero, icon);
                paint.Color = SKColors.White.WithAlpha((byte)MathF.Round(255 * opacity));
                float bottom = string.IsNullOrEmpty(options.Text) ? cy + size / 2 : cy - size / 2;
                canvas.DrawBitmap(icon, new SKRect(cx - size / 2, bottom - size, cx + size / 2, bottom),
                    new SKSamplingOptions(SKFilterMode.Linear), paint);
            }
            if (!string.IsNullOrEmpty(options.Text))
            {
                SKColor color = target.CurrentStyle.GetForegroundColor();
                paint.Color = color.WithAlpha((byte)MathF.Round(color.Alpha * opacity));
                using var font = new SKFont(target.CurrentStyle.GetFont(), size);
                float baseline = cy - (font.Metrics.Ascent + font.Metrics.Descent) / 2;
                canvas.DrawText(options.Text, cx, baseline, SKTextAlign.Center, font, paint);
            }
        }
    }
}
