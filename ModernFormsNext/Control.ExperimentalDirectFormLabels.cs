using ModernFormsNext.Diagnostics;
using ModernFormsNext.Renderers;
using SkiaSharp;

namespace ModernFormsNext;

public partial class Control
{
    internal const string ExperimentalDirectFormLabelsSwitch = "ModernFormsNext.Experimental.DirectFormLabels";

    private bool TryComposeDirectFormLabels(Control client, PaintEventArgs frame, float offsetX, float offsetY)
    {
        if (this is not ControlAdapter { ParentForm: Form form } || form.GetType() != typeof(Form) ||
            !ReferenceEquals(form.Controls, client.Controls) || frame.Scaling != 1d ||
            frame.Canvas.TotalMatrix != SKMatrix.Identity || !frame.Canvas.IsClipRect ||
            frame.Info.ColorType is not (SKColorType.Bgra8888 or SKColorType.Rgba8888) ||
            frame.Info.AlphaType is not (SKAlphaType.Opaque or SKAlphaType.Premul) ||
            frame.Info.ColorSpace is not null || !client.CanComposeWithoutIsolation())
            return false;

        // A stock Form has already painted the background on the frame. The stock client area
        // normally clears its private transparent bitmap and draws its children over that buffer.
        // Remove that group only when every participating child can fully cover its own pixels.
        var children = client.Controls.GetAllControls().ToArray();
        LabelRenderer? renderer = null;
        foreach (var child in children) {
            if (!child.Visible || child.Width <= 0 || child.Height <= 0)
                continue;
            if (!child.IsDirectFormLabel())
                return false;
            renderer ??= RenderManager.GetRenderer<LabelRenderer>(child);
            if (renderer?.GetType() != typeof(LabelRenderer))
                return false;
        }
        if (renderer is null)
            return false;

        // Dispose any legacy backing left by earlier ineligible frames. If the scene later
        // requires isolation, the existing bitmap path repaints both the client and the labels.
        client.FreeBackBuffer();
        var canvas = frame.Canvas;
        canvas.Save();
        try {
            canvas.Translate(offsetX + client.ScaledLeft, offsetY + client.ScaledTop);
            canvas.ClipRect(new SKRect(0, 0, client.ScaledWidth, client.ScaledHeight));
            foreach (var child in children) {
                if (!IsVisibleForPainting(child))
                    continue;
                if (child.Width <= 0 || child.Height <= 0) {
                    PerformanceRecorder.Count(PerformanceCounterKind.ZeroSizeControlsSkipped, control: child);
                    continue;
                }

                var label = (Label)child;
                label.FreeBackBuffer();
                var bounds = SKRect.Create(label.ScaledLeft, label.ScaledTop, label.ScaledWidth, label.ScaledHeight);
                var clip = canvas.LocalClipBounds;
                if (bounds.Right <= clip.Left || bounds.Left >= clip.Right ||
                    bounds.Bottom <= clip.Top || bounds.Top >= clip.Bottom)
                    continue;

                using var measurement = PerformanceRecorder.Measure(PerformanceActivityKind.Render, label);
                canvas.Save();
                try {
                    canvas.ClipRect(bounds);
                    canvas.Translate(bounds.Left, bounds.Top);
                    var info = new SKImageInfo(label.ScaledWidth, label.ScaledHeight,
                        SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                    var paint = new PaintEventArgs(info, canvas, frame.Scaling);

                    // Both painters work in local device pixels. The rectangular opaque
                    // background guard makes the clipped clear equivalent to the bitmap draw.
                    label.RaisePaintBackground(paint);
                    label.RaisePaint(paint);
                    label.lastCompositedArea = label.DevicePresentationArea;
                    PerformanceRecorder.Count(PerformanceCounterKind.ControlsComposited, control: label);
                    measurement.Complete();
                } finally {
                    canvas.Restore();
                }
            }
        } finally {
            canvas.Restore();
        }

        client.lastCompositedArea = client.DevicePresentationArea;
        return true;
    }

    private bool CanComposeWithoutIsolation()
        => Created && !IsDisposed && DeviceDpi == DpiHelper.LogicalDpi && ScaledWidth > 0 && ScaledHeight > 0 &&
            ClipGeometry is null && ShadowLocalArea.IsEmpty && !HasDistinctPresentationBounds &&
            EffectiveOpacity == 1f && EffectiveRotation == 0f && EffectiveScaleX == 1f && EffectiveScaleY == 1f &&
            EffectiveTranslationX == 0f && EffectiveTranslationY == 0f && !ShouldSerializeInteractionEffects();

    private bool IsDirectFormLabel()
        => this is Label { Image: null, ImageList: null } && GetType() == typeof(Label) &&
            CanComposeWithoutIsolation() && !behaviors.HasFlag(ControlBehaviors.Transparent) &&
            !Controls.GetAllControls().Any() && EffectiveTextBrush is null &&
            EffectiveBackgroundBrush is null && EffectiveBorderBrush is null &&
            CurrentStyle.GetBackgroundColor().Alpha == byte.MaxValue &&
            CurrentStyle.Border.GetWidth() == 0 && CurrentStyle.Border.GetRadius() == 0;
}
