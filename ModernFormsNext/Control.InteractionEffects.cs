using System.ComponentModel;
using ModernFormsNext.Animations;
using ModernFormsNext.Layout;

namespace ModernFormsNext;

/// <summary>Provides attachable scheduler-backed interaction effects for controls.</summary>
public partial class Control
{
    private static readonly int s_interactionEffectsProperty = PropertyStore.CreateKey();
    private static readonly int s_rippleEffectProperty = PropertyStore.CreateKey();
    private static readonly int s_pressEffectProperty = PropertyStore.CreateKey();
    private static readonly int s_interactionScalesProperty = PropertyStore.CreateKey();
    private float interactionScale = 1f;
    private int interactionKeyDownRouteDepth;
    private int interactionKeyDownNotifiedDepth;
    private int interactionKeyUpRouteDepth;
    private int interactionKeyUpNotifiedDepth;
    private bool cancelingKeyboardInteraction;

    /// <summary>Gets the effects attached to this control.</summary>
    /// <remarks>
    /// <para>
    /// Each control starts with its own empty collection. Effects run only after an effect is
    /// explicitly added in code or through generated Designer code. Target-local input is sent
    /// only to that collection; child input does not bubble an effect into a parent collection.
    /// Standard focus, capture, hit testing, caret, selection, and keyboard handling always run
    /// independently and complete before an attached effect observes the input transition.
    /// </para>
    /// <para>
    /// The custom Designer edits detached descriptions and emits ordered <c>Add</c> calls. It does
    /// not attach these runtime objects while the form is being designed. Easing delegates and
    /// custom effect types that are not registered by the Designer remain code-only.
    /// </para>
    /// </remarks>
    [Browsable(true)]
    [Category("Behavior")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
    public InteractionEffectCollection InteractionEffects
    {
        get
        {
            if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection existing)
                return existing;
            var created = new InteractionEffectCollection(this);
            Properties.SetObject(s_interactionEffectsProperty, created);
            return created;
        }
    }

    /// <summary>Gets or sets the convenience ripple effect attached to this control.</summary>
    [DefaultValue(null)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public RippleEffect? Ripple
    {
        get => Properties.GetObject(s_rippleEffectProperty) as RippleEffect;
        set => SetConvenienceEffect(s_rippleEffectProperty, value);
    }

    /// <summary>Gets or sets the convenience press-scale effect attached to this control.</summary>
    [DefaultValue(null)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public PressScaleEffect? PressEffect
    {
        get => Properties.GetObject(s_pressEffectProperty) as PressScaleEffect;
        set => SetConvenienceEffect(s_pressEffectProperty, value);
    }

    internal AnimationScheduler InteractionAnimationScheduler
        => AnimationSchedulerOverride ?? AnimationScheduler.Default;

    internal float InteractionScale => interactionScale;

    internal void SetInteractionScale(InteractionEffect owner, float value)
    {
        if (Properties.GetObject(s_interactionScalesProperty) is not Dictionary<InteractionEffect, float> scales)
        {
            scales = new Dictionary<InteractionEffect, float>(ReferenceEqualityComparer.Instance);
            Properties.SetObject(s_interactionScalesProperty, scales);
        }
        scales[owner] = value;
        RecalculateInteractionScale(scales);
        Invalidate();
    }

    internal void RemoveInteractionScale(InteractionEffect owner)
    {
        if (Properties.GetObject(s_interactionScalesProperty) is not Dictionary<InteractionEffect, float> scales)
            return;
        scales.Remove(owner);
        RecalculateInteractionScale(scales);
        Invalidate();
    }

    internal void CancelInteractionAnimations(InteractionEffect effect)
    {
        if (AnimationSchedulerOverride is { } scheduler)
            scheduler.CancelAll(effect);
        else
            AnimationScheduler.CancelOwnedIfInitialized(effect);
    }

    internal void RenderInteractionEffects(InteractionEffectLayer layer, PaintEventArgs e)
    {
        if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection effects)
            effects.Render(layer, e);
    }

    internal void NotifyInteractionEffectDetached(InteractionEffect effect)
    {
        if (ReferenceEquals(Properties.GetObject(s_rippleEffectProperty), effect))
            Properties.RemoveObject(s_rippleEffectProperty);
        if (ReferenceEquals(Properties.GetObject(s_pressEffectProperty), effect))
            Properties.RemoveObject(s_pressEffectProperty);
    }

    internal void NotifyInteractionKeyUp(KeyEventArgs e)
    {
        if (interactionKeyUpRouteDepth > 0)
        {
            if (interactionKeyUpNotifiedDepth == interactionKeyUpRouteDepth)
                return;
            interactionKeyUpNotifiedDepth = interactionKeyUpRouteDepth;
        }

        SetKeyboardVisualPressed(false);
        if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection effects)
            effects.KeyUp(e);
    }

    internal void CancelKeyboardInteraction()
    {
        if (IsDisposed || Disposing || cancelingKeyboardInteraction) return;
        cancelingKeyboardInteraction = true;
        List<Exception>? failures = null;
        try
        {
            try { SetKeyboardVisualPressed(false); }
            catch (Exception exception) { (failures ??= []).Add(exception); }
            try
            {
                if (!IsDisposed && Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection effects)
                    effects.KeyboardCanceled();
            }
            catch (Exception exception) { (failures ??= []).Add(exception); }
        }
        finally { cancelingKeyboardInteraction = false; }
        if (failures is { Count: 1 })
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
        if (failures is { Count: > 1 })
            throw new AggregateException("Keyboard interaction cancellation failed.", failures);
    }

    private void NotifyInteractionPointerDown(MouseEventArgs e)
    {
        if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection effects)
            effects.PointerDown(e);
    }

    private void NotifyInteractionPointerUp(MouseEventArgs e)
    {
        if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection effects)
            effects.PointerUp(e);
    }

    private void NotifyInteractionPointerCanceled(int? pointerId = null)
    {
        if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection effects)
            effects.PointerCanceled(pointerId);
    }

    private void NotifyInteractionKeyDown(KeyEventArgs e)
    {
        if (interactionKeyDownRouteDepth > 0)
        {
            if (interactionKeyDownNotifiedDepth == interactionKeyDownRouteDepth)
                return;
            interactionKeyDownNotifiedDepth = interactionKeyDownRouteDepth;
        }

        if (e.KeyCode.In(Keys.Space, Keys.Enter))
            SetKeyboardVisualPressed(true);
        if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection effects)
            effects.KeyDown(e);
    }

    private void CancelFeedback()
    {
        if (Properties.GetObject(s_interactionEffectsProperty) is not InteractionEffectCollection { Feedback: { } feedback })
            return;
        try { feedback.Cancel(); }
        catch
        {
            // A nested hide or disable can abort propagation before the next sibling.
            Control root = this;
            while (root.Parent is { } parent && (!parent.Enabled || !parent.Visible))
                root = parent;
            root.RetireFeedbackAfterFailure();
            throw;
        }
    }

    // Exceptional teardown must not re-enter a failing Invalidated handler. Retire
    // remaining sibling slots and mark cached content dirty in case the tree is reused.
    private void RetireFeedbackAfterFailure()
    {
        if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection { Feedback: { } feedback })
        {
            feedback.Retire();
            MarkRenderContentDirty();
        }
        if (Properties.GetObject(s_controlsCollectionProperty) is ControlCollection children)
            foreach (Control child in children.GetAllControls())
                child.RetireFeedbackAfterFailure();
    }

    private void NotifyInteractionEffectsDisabled()
    {
        if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection effects)
            effects.PointerCanceled(pointerId: null);
    }

    private void DisposeInteractionEffects()
    {
        if (Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection effects)
            effects.Clear();
        Properties.RemoveObject(s_interactionEffectsProperty);
        Properties.RemoveObject(s_rippleEffectProperty);
        Properties.RemoveObject(s_pressEffectProperty);
        Properties.RemoveObject(s_interactionScalesProperty);
        interactionScale = 1f;
    }

    private void SetConvenienceEffect(int propertyKey, InteractionEffect? value)
    {
        InteractionEffect? previous = Properties.GetObject(propertyKey) as InteractionEffect;
        if (ReferenceEquals(previous, value))
            return;
        if (previous is not null)
            InteractionEffects.Remove(previous);
        Properties.AddOrRemoveValue(propertyKey, value);
        if (value is not null)
            InteractionEffects.Add(value);
    }

    private bool ShouldSerializeInteractionEffects()
        => Properties.GetObject(s_interactionEffectsProperty) is InteractionEffectCollection { Count: > 0 };

    private void RecalculateInteractionScale(Dictionary<InteractionEffect, float> scales)
    {
        float result = 1f;
        foreach (float value in scales.Values)
            result *= value;
        interactionScale = result;
        NotifyNativePresentationChanged();
    }
}
