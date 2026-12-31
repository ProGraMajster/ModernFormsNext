using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Animations;
using ModernFormsNext.Layout;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Provides opt-in presentation geometry for scheduler-backed layout transitions.</summary>
public partial class Control
{
    private const string LayoutTransitionAnimationKey = "Control.LayoutTransition";
    private static readonly int s_layoutTransitionProperty = PropertyStore.CreateKey();
    private static readonly int s_layoutPresentationStateProperty = PropertyStore.CreateKey();
    private int animatedLayoutSizeCommitDepth;

    /// <summary>
    /// Gets or sets the optional transition used when this control's logical bounds change.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A <see langword="null"/> value uses the nearest ancestor configuration whose
    /// <see cref="Animations.LayoutTransition.ApplyToDescendants"/> is true; without such an
    /// explicit container policy it preserves immediate layout. A local value always wins,
    /// including a disabled one. The getter returns only the local value. When a
    /// transition is configured, <see cref="Bounds"/>, <see cref="Location"/>, <see cref="Size"/>,
    /// and their scalar counterparts continue to expose the logical target. Only rendering,
    /// clipping, accessibility geometry, and hit testing observe the interpolated presentation
    /// rectangle.
    /// </para>
    /// <para>
    /// Bounds produced by Dock, Anchor, FlowLayoutPanel, and TableLayoutPanel use the same path as
    /// bounds assigned by application code. A replacement target starts from the current
    /// presentation rectangle. Layout is not rerun on animation frames.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// card.LayoutTransition = new LayoutTransition
    /// {
    ///     Duration = TimeSpan.FromMilliseconds(220),
    ///     Easing = Easings.EaseOut
    /// };
    /// card.Bounds = new Rectangle(100, 50, 400, 200);
    /// </code>
    /// </example>
    [DefaultValue(null)]
    public LayoutTransition? LayoutTransition
    {
        get => (LayoutTransition?)Properties.GetObject(s_layoutTransitionProperty);
        set
        {
            LayoutTransition? previous = LayoutTransition;
            if (ReferenceEquals(previous, value))
                return;

            if (previous is not null)
                previous.Changed -= OnLayoutTransitionConfigurationChanged;

            Properties.SetObject(s_layoutTransitionProperty, value);

            if (value is not null)
                value.Changed += OnLayoutTransitionConfigurationChanged;

            RefreshInheritedLayoutTransitionForSubtree(localConfigurationChanged: true);
        }
    }

    /// <summary>
    /// Gets the current unscaled presentation bounds used by rendering and hit testing.
    /// </summary>
    internal RectangleF PresentationBounds
    {
        get
        {
            if (Properties.GetObject(s_layoutPresentationStateProperty) is LayoutPresentationState state)
                return state.Current;

            Rectangle logical = Bounds;
            return new RectangleF(logical.X, logical.Y, logical.Width, logical.Height);
        }
    }

    internal bool HasActiveLayoutTransition
        => Properties.GetObject(s_layoutPresentationStateProperty) is LayoutPresentationState { IsAnimating: true };

    internal bool HasDistinctPresentationBounds
    {
        get
        {
            if (Properties.GetObject(s_layoutPresentationStateProperty) is not LayoutPresentationState state)
                return false;

            Rectangle logical = Bounds;
            return state.Current.X != logical.X ||
                state.Current.Y != logical.Y ||
                state.Current.Width != logical.Width ||
                state.Current.Height != logical.Height;
        }
    }

    internal bool HasDistinctPresentationSize
    {
        get
        {
            if (Properties.GetObject(s_layoutPresentationStateProperty) is not LayoutPresentationState state)
                return false;

            return state.Current.Width != Width || state.Current.Height != Height;
        }
    }

    internal void BeginAnimatedLayoutSizeCommit()
        => animatedLayoutSizeCommitDepth++;

    internal void EndAnimatedLayoutSizeCommit()
    {
        if (animatedLayoutSizeCommitDepth <= 0)
            throw new InvalidOperationException("An animated layout size commit was not active.");

        animatedLayoutSizeCommitDepth--;
    }

    internal RectangleF ScaledPresentationBounds
    {
        get
        {
            RectangleF bounds = PresentationBounds;
            SizeF factor = ScaleFactor;
            return new RectangleF(
                bounds.X * factor.Width,
                bounds.Y * factor.Height,
                bounds.Width * factor.Width,
                bounds.Height * factor.Height);
        }
    }

    internal bool PresentationContains(Point parentPoint)
    {
        if (!TryParentPresentationPointToClient(parentPoint, out PointF clientPoint))
            return false;

        return HitTestClient(clientPoint);
    }

    /// <summary>
    /// Determines whether a presentation-space point mapped into this control hits its content.
    /// </summary>
    /// <param name="clientPoint">The point in the same scaled client coordinate space used by the control's back buffer.</param>
    /// <returns><see langword="true"/> when the point should target this control.</returns>
    /// <remarks>
    /// The default implementation tests the rectangular client area. Vector controls override this
    /// hook to test their rendered geometry. The owning presentation pipeline has already inverted
    /// layout and render transforms before this method is called.
    /// </remarks>
    internal virtual bool HitTestClient(PointF clientPoint)
        => clientPoint.X >= 0f && clientPoint.Y >= 0f &&
            clientPoint.X < ScaledWidth && clientPoint.Y < ScaledHeight && GeometryClipContains(clientPoint);

    internal Point ParentPresentationPointToClient(Point parentPoint)
    {
        if (!TryParentPresentationPointToClient(parentPoint, out PointF clientPoint))
            return Point.Empty;

        return new Point((int)MathF.Floor(clientPoint.X), (int)MathF.Floor(clientPoint.Y));
    }

    internal Point ClientPointToParentPresentation(Point clientPoint)
    {
        PointF result = ClientPointToParentPresentation(new PointF(clientPoint.X, clientPoint.Y));
        return new Point(
            (int)MathF.Round(result.X, MidpointRounding.AwayFromZero),
            (int)MathF.Round(result.Y, MidpointRounding.AwayFromZero));
    }

    // IME caret corners use the same presentation transform without rounding each ancestor.
    internal PointF ClientPointToParentPresentation(PointF clientPoint)
    {
        // Ordinary buffers are composed at the integer ScaledLeft/Top origin, without
        // stretching to fractional presentation bounds. Match that exact paint path;
        // rounding the logical origin again shifts accessibility and input at fractional DPI.
        if (!HasRenderTransform && !HasDistinctPresentationBounds)
            return new PointF(ScaledLeft + clientPoint.X, ScaledTop + clientPoint.Y);

        RectangleF presentation = ScaledPresentationBounds;
        int targetWidth = ScaledWidth;
        int targetHeight = ScaledHeight;
        float x = targetWidth > 0 ? clientPoint.X * presentation.Width / targetWidth : 0f;
        float y = targetHeight > 0 ? clientPoint.Y * presentation.Height / targetHeight : 0f;

        float centerX = presentation.Width / 2f;
        float centerY = presentation.Height / 2f;
        x = (x - centerX) * EffectiveScaleX;
        y = (y - centerY) * EffectiveScaleY;

        float radians = EffectiveRotation * (MathF.PI / 180f);
        float cosine = MathF.Cos(radians);
        float sine = MathF.Sin(radians);
        float rotatedX = (x * cosine) - (y * sine);
        float rotatedY = (x * sine) + (y * cosine);
        x = presentation.X + (EffectiveTranslationX * ScaleFactor.Width) + centerX + rotatedX;
        y = presentation.Y + (EffectiveTranslationY * ScaleFactor.Height) + centerY + rotatedY;

        return new PointF(x, y);
    }

    private bool TryParentPresentationPointToClient(Point parentPoint, out PointF clientPoint)
    {
        if (!HasRenderTransform && !HasDistinctPresentationBounds)
        {
            clientPoint = new PointF(parentPoint.X - ScaledLeft, parentPoint.Y - ScaledTop);
            return ScaledWidth > 0 && ScaledHeight > 0;
        }

        RectangleF presentation = ScaledPresentationBounds;
        int targetWidth = ScaledWidth;
        int targetHeight = ScaledHeight;
        if (presentation.Width <= 0f || presentation.Height <= 0f || targetWidth <= 0 || targetHeight <= 0)
        {
            clientPoint = default;
            return false;
        }

        float scaleX = EffectiveScaleX;
        float scaleY = EffectiveScaleY;
        if (!float.IsFinite(scaleX) || !float.IsFinite(scaleY) ||
            MathF.Abs(scaleX) <= 0.000001f || MathF.Abs(scaleY) <= 0.000001f)
        {
            clientPoint = default;
            return false;
        }

        float drawX = presentation.X + (EffectiveTranslationX * ScaleFactor.Width);
        float drawY = presentation.Y + (EffectiveTranslationY * ScaleFactor.Height);
        float centerX = presentation.Width / 2f;
        float centerY = presentation.Height / 2f;
        float x = parentPoint.X - drawX - centerX;
        float y = parentPoint.Y - drawY - centerY;

        // DrawBackBuffer applies rotation after scale. Invert those operations in reverse order
        // so pointer routing observes the exact same presentation geometry as composition.
        float radians = EffectiveRotation * (MathF.PI / 180f);
        float cosine = MathF.Cos(radians);
        float sine = MathF.Sin(radians);
        float unrotatedX = (x * cosine) + (y * sine);
        float unrotatedY = (-x * sine) + (y * cosine);
        float presentationX = (unrotatedX / scaleX) + centerX;
        float presentationY = (unrotatedY / scaleY) + centerY;

        clientPoint = new PointF(
            presentationX * targetWidth / presentation.Width,
            presentationY * targetHeight / presentation.Height);
        return float.IsFinite(clientPoint.X) && float.IsFinite(clientPoint.Y);
    }

    private bool HasRenderTransform =>
            EffectiveOpacity < 0.999f ||
            Math.Abs(EffectiveRotation) > 0.0001f ||
            Math.Abs(EffectiveScaleX - 1f) > 0.0001f ||
            Math.Abs(EffectiveScaleY - 1f) > 0.0001f ||
            Math.Abs(EffectiveTranslationX) > 0.0001f ||
            Math.Abs(EffectiveTranslationY) > 0.0001f;

    internal void DrawBackBuffer(SKCanvas canvas, SKBitmap buffer, float parentOffsetX = 0f, float parentOffsetY = 0f)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(buffer);
        SKPath? clip = GetGeometryClipPath();
        if (clip is null) { DrawBackBufferCore(canvas, buffer, parentOffsetX, parentOffsetY); return; }

        canvas.Save();
        try
        {
            // Clip at final composition, never bake it into a retained child buffer. Restoring or
            // mutating a clip must expose current child pixels without leaving stale transparent areas.
            SKMatrix original = canvas.TotalMatrix;
            PointF origin = ClientPointToParentPresentation(PointF.Empty);
            PointF x = ClientPointToParentPresentation(new PointF(1, 0));
            PointF y = ClientPointToParentPresentation(new PointF(0, 1));
            canvas.Concat(new SKMatrix(x.X - origin.X, y.X - origin.X, origin.X + parentOffsetX,
                x.Y - origin.Y, y.Y - origin.Y, origin.Y + parentOffsetY, 0, 0, 1));
            canvas.ClipPath(clip, SKClipOperation.Intersect, true);
            canvas.SetMatrix(original);
            DrawBackBufferCore(canvas, buffer, parentOffsetX, parentOffsetY);
        }
        finally { canvas.Restore(); }
    }

    private void DrawBackBufferCore(SKCanvas canvas, SKBitmap buffer, float parentOffsetX, float parentOffsetY)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(buffer);

        bool hasRenderTransform = HasRenderTransform;
        bool hasPresentationTransform = HasDistinctPresentationBounds;
        if (!hasRenderTransform && !hasPresentationTransform)
        {
            DrawShadow(canvas, parentOffsetX + ScaledLeft, parentOffsetY + ScaledTop);
            DrawClippedBackBuffer(canvas, buffer, parentOffsetX + ScaledLeft, parentOffsetY + ScaledTop);
            return;
        }

        RectangleF presentation = ScaledPresentationBounds;
        float drawX = parentOffsetX + presentation.X + (EffectiveTranslationX * ScaleFactor.Width);
        float drawY = parentOffsetY + presentation.Y + (EffectiveTranslationY * ScaleFactor.Height);
        float drawWidth = presentation.Width;
        float drawHeight = presentation.Height;

        if (!hasRenderTransform)
        {
            canvas.Save();
            try
            {
                canvas.Translate(drawX, drawY);
                canvas.Scale(drawWidth / buffer.Width, drawHeight / buffer.Height);
                DrawShadow(canvas, 0, 0);
            }
            finally { canvas.Restore(); }
            canvas.DrawBitmap(buffer, new SKRect(drawX, drawY, drawX + drawWidth, drawY + drawHeight), new SKSamplingOptions(SKFilterMode.Nearest));
            return;
        }

        using var paint = new SKPaint
        {
            IsAntialias = true,
            Color = new SKColor(255, 255, 255, (byte)(255f * EffectiveOpacity))
        };

        canvas.Save();
        canvas.Translate(drawX, drawY);
        canvas.Translate(drawWidth / 2f, drawHeight / 2f);
        canvas.RotateDegrees(EffectiveRotation);
        canvas.Scale(EffectiveScaleX, EffectiveScaleY);
        canvas.Translate(-drawWidth / 2f, -drawHeight / 2f);
        canvas.Save();
        try
        {
            if (hasPresentationTransform) canvas.Scale(drawWidth / buffer.Width, drawHeight / buffer.Height);
            DrawShadow(canvas, 0, 0);
        }
        finally { canvas.Restore(); }
        if (hasPresentationTransform)
            canvas.DrawBitmap(buffer, new SKRect(0f, 0f, drawWidth, drawHeight), new SKSamplingOptions(SKFilterMode.Nearest), paint);
        else
            canvas.DrawBitmap(buffer, 0f, 0f, new SKSamplingOptions(SKFilterMode.Nearest), paint);
        canvas.Restore();
    }

    internal void UpdateLayoutPresentationBounds(Rectangle oldLogicalBounds, Rectangle newLogicalBounds)
    {
        if (oldLogicalBounds == newLogicalBounds)
            return;

        LayoutPresentationState? state =
            Properties.GetObject(s_layoutPresentationStateProperty) as LayoutPresentationState;
        RectangleF from = state?.Current ?? new RectangleF(
            oldLogicalBounds.X,
            oldLogicalBounds.Y,
            oldLogicalBounds.Width,
            oldLogicalBounds.Height);

        LayoutTransition? transition = EffectiveLayoutTransition;
        if (!CanAnimateLayout(transition, from, newLogicalBounds))
        {
            if (state is not null)
                ResetLayoutPresentationBounds(cancelScheduledAnimation: true);
            return;
        }

        BeginLayoutPresentationTransition(from, newLogicalBounds, transition!);
    }

    internal void ResetLayoutPresentationAfterOwnerCancellation()
    {
        if (Properties.GetObject(s_layoutPresentationStateProperty) is not LayoutPresentationState state)
            return;

        state.Generation++;
        RectangleF previous = state.Current;
        Rectangle logical = Bounds;
        Properties.SetObject(s_layoutPresentationStateProperty, null);
        InvalidatePresentationChange(previous, new RectangleF(logical.X, logical.Y, logical.Width, logical.Height));
    }

    internal void DisposeLayoutTransitionConfiguration()
    {
        if (LayoutTransition is { } transition)
            transition.Changed -= OnLayoutTransitionConfigurationChanged;
        Properties.SetObject(s_layoutTransitionProperty, null);
        Properties.SetObject(s_layoutPresentationStateProperty, null);
        ClearInheritedLayoutTransition();
    }

    private bool CanAnimateLayout(LayoutTransition? transition, RectangleF from, Rectangle target)
    {
        if (transition is null || !transition.Enabled || transition.Duration <= TimeSpan.Zero)
            return false;
        if (!Created || Parent is null || !Visible || Site?.DesignMode == true)
            return false;
        // Permanent geometry contract: a zero logical buffer cannot be painted or hit-tested.
        // Enter/exit effects instead retain positive logical bounds and compose opacity/scale.
        if (from.Width <= 0f || from.Height <= 0f || target.Width <= 0 || target.Height <= 0)
            return false;
        if (HasAncestorCommittingAnimatedLayoutSize())
            return false;

        AnimationScheduler scheduler = AnimationSchedulerOverride ?? AnimationScheduler.Default;
        return !scheduler.Policy.ShouldCompleteImmediately;
    }

    private bool HasAncestorCommittingAnimatedLayoutSize()
    {
        for (Control? ancestor = Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ancestor.animatedLayoutSizeCommitDepth > 0 || ancestor.Site?.DesignMode == true)
                return true;
        }

        return false;
    }

    private void BeginLayoutPresentationTransition(
        RectangleF from,
        Rectangle target,
        LayoutTransition transition)
    {
        var targetPresentation = new RectangleF(target.X, target.Y, target.Width, target.Height);
        if (from == targetPresentation)
        {
            ResetLayoutPresentationBounds(cancelScheduledAnimation: true);
            return;
        }

        LayoutPresentationState state =
            Properties.GetObject(s_layoutPresentationStateProperty) as LayoutPresentationState ?? new();
        state.Current = from;
        state.IsAnimating = true;
        state.Configuration = transition;
        state.Duration = transition.Duration;
        state.Easing = transition.Easing;
        int generation = ++state.Generation;
        Properties.SetObject(s_layoutPresentationStateProperty, state);

        AnimationScheduler scheduler = AnimationSchedulerOverride ?? AnimationScheduler.Default;
        var options = new AnimationOptions
        {
            Duration = transition.Duration,
            // Layout evaluates the configured easing inside its update callback so a fault can
            // release presentation state before the scheduler marks the entry faulted. The shared
            // scheduler still owns timing, replacement, terminal state, and diagnostics.
            Easing = Easings.Linear,
            ReplacementMode = AnimationReplacementMode.Replace
        };

        try
        {
            scheduler.StartFrames(
                this,
                LayoutTransitionAnimationKey,
                frame =>
                {
                    if (state.Generation != generation)
                        return;

                    try
                    {
                        float easedProgress = frame.Progress switch
                        {
                            <= 0f => 0f,
                            >= 1f => 1f,
                            _ => transition.Easing(frame.Progress)
                        };
                        // Custom easing may reparent/dispose the control or replace its policy.
                        // A retired callback must not publish over the newer presentation state.
                        if (state.Generation != generation) return;
                        if (!float.IsFinite(easedProgress))
                            throw new InvalidOperationException(
                                "The layout transition easing function returned NaN or infinity.");

                        RectangleF previous = state.Current;
                        RectangleF current = frame.Progress >= 1f
                            ? targetPresentation
                            : InterpolatePresentation(from, targetPresentation, easedProgress);
                        state.Current = current;
                        if (frame.Progress >= 1f)
                        {
                            state.IsAnimating = false;
                            Properties.SetObject(s_layoutPresentationStateProperty, null);
                        }

                        if (previous != current)
                            InvalidatePresentationChange(previous, current);
                    }
                    catch
                    {
                        // A scheduler fault removes the entry but cannot know about the control's
                        // presentation cache. Release it here so a bad custom easing or invalidation
                        // handler cannot strand the control at an intermediate visual rectangle.
                        if (state.Generation == generation)
                        {
                            RectangleF previous = state.Current;
                            state.Generation++;
                            state.IsAnimating = false;
                            Properties.SetObject(s_layoutPresentationStateProperty, null);
                            try
                            {
                                if (previous != targetPresentation)
                                    InvalidatePresentationChange(previous, targetPresentation);
                            }
                            catch
                            {
                                // Preserve the original callback failure reported by the scheduler.
                            }
                        }

                        throw;
                    }
                },
                options);
        }
        catch
        {
            state.Generation++;
            state.IsAnimating = false;
            Properties.SetObject(s_layoutPresentationStateProperty, null);
            InvalidatePresentationChange(from, targetPresentation);
            throw;
        }
    }

    private void OnLayoutTransitionConfigurationChanged(object? sender, EventArgs e)
        => RefreshInheritedLayoutTransitionForSubtree(sender as LayoutTransition, localConfigurationChanged: true);

    private void ResetLayoutPresentationBounds(bool cancelScheduledAnimation)
    {
        if (Properties.GetObject(s_layoutPresentationStateProperty) is not LayoutPresentationState state)
            return;

        state.Generation++;
        if (cancelScheduledAnimation)
        {
            AnimationScheduler scheduler = AnimationSchedulerOverride ?? AnimationScheduler.Default;
            scheduler.Cancel(this, LayoutTransitionAnimationKey);
        }

        RectangleF previous = state.Current;
        Rectangle logical = Bounds;
        var current = new RectangleF(logical.X, logical.Y, logical.Width, logical.Height);
        Properties.SetObject(s_layoutPresentationStateProperty, null);
        InvalidatePresentationChange(previous, current);
    }

    private static RectangleF InterpolatePresentation(RectangleF from, RectangleF to, float progress)
    {
        var current = AnimationInterpolators.RectangleF.Interpolate(from, to, progress);
        if (progress is >= 0f and <= 1f)
            return current;

        // Preserve extrapolation independently on each channel. An inverted width must
        // not stop the X motion. Invalidation eventually converts all edges to Int32.
        RectangleF endpoint = progress < 0 ? from : to;
        if (!(current.Width >= 0 && current.Width < int.MaxValue)) current.Width = endpoint.Width;
        if (!(current.Height >= 0 && current.Height < int.MaxValue)) current.Height = endpoint.Height;
        if (!(current.Left >= int.MinValue && current.Right < int.MaxValue)) current.X = endpoint.X;
        if (!(current.Top >= int.MinValue && current.Bottom < int.MaxValue)) current.Y = endpoint.Y;
        if (current.Right >= int.MaxValue) current.Width = endpoint.Width;
        if (current.Bottom >= int.MaxValue) current.Height = endpoint.Height;
        return current;
    }

    private void InvalidatePresentationChange(RectangleF previous, RectangleF current)
    {
        NotifyNativePresentationChanged();
        Control compositionOwner = Parent ?? this;
        if (!ReferenceEquals(compositionOwner, this))
            RenderCompositionRevision++;
        compositionOwner.MarkRenderCompositionDirty();

        RectangleF union = RectangleF.Union(previous, current);
        var invalidated = Rectangle.FromLTRB(
            (int)MathF.Floor(union.Left),
            (int)MathF.Floor(union.Top),
            (int)MathF.Ceiling(union.Right),
            (int)MathF.Ceiling(union.Bottom));

        if (FindWindow() is { } window)
            Application.RequestVisualInvalidation(window);
        compositionOwner.OnInvalidated(new EventArgs<Rectangle>(invalidated));
    }

    private sealed class LayoutPresentationState
    {
        public RectangleF Current;
        public int Generation;
        public bool IsAnimating;
        public LayoutTransition? Configuration;
        public TimeSpan Duration;
        public Func<float, float>? Easing;
    }
}
