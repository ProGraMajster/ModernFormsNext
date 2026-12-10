using ModernFormsNext.Diagnostics;
using ModernFormsNext.Renderers;
using SkiaSharp;

namespace ModernFormsNext;

public partial class Control
{
    internal const string ExperimentalDirectFormLabelsSwitch = "ModernFormsNext.Experimental.DirectFormLabels";

    private bool TryComposeDirectFormClient(Control client, PaintEventArgs frame, float offsetX, float offsetY)
    {
        if (this is not ControlAdapter { ParentForm: Form form } || form.GetType() != typeof(Form) ||
            !ReferenceEquals(form.Controls, client.Controls) || frame.Scaling != 1d ||
            frame.Canvas.TotalMatrix != SKMatrix.Identity || !frame.Canvas.IsClipRect ||
            frame.Info.ColorType is not (SKColorType.Bgra8888 or SKColorType.Rgba8888) ||
            frame.Info.AlphaType is not (SKAlphaType.Opaque or SKAlphaType.Premul) ||
            frame.Info.ColorSpace is not null || !client.CanComposeWithoutIsolation())
            return false;

        // The native probe found small byte differences when Ganesh blends glyph edges
        // directly. Keep that content on the raster path while allowing adjacent
        // qualified opaque layers to draw directly into the active target.
        var diagnostics = form.RenderingDiagnostics;
        bool software = diagnostics.ActiveMode == RenderingMode.Software ||
            diagnostics.RequestedMode == RenderingMode.Software;
        bool directText = software && frame.Info.ColorType == SKImageInfo.PlatformColorType;
        var directLayers = new HashSet<Control>(ReferenceEqualityComparer.Instance);
        if (!client.TrySelectDirectLayers(directLayers, directText, out bool hasLayer) ||
            !hasLayer || (!software && directLayers.Count == 0))
            return false;

        // The stock Form has painted its background. Each projected layer completely
        // covers its local rectangle, so the transparent client group needs no backing.
        client.FreeBackBuffer();
        var canvas = frame.Canvas;
        canvas.Save();
        try {
            canvas.Translate(offsetX + client.ScaledLeft, offsetY + client.ScaledTop);
            client.PaintDirectChildren(frame, directLayers);
        } finally {
            canvas.Restore();
        }

        client.lastCompositedArea = client.DevicePresentationArea;
        return true;
    }

    private bool TrySelectDirectLayers(HashSet<Control> directLayers, bool directText, out bool hasLayer)
    {
        hasLayer = false;
        foreach (var child in Controls.GetAllControls()) {
            if (!child.Visible || child.Width <= 0 || child.Height <= 0)
                continue;

            hasLayer = true;
            var type = child.GetType();
            if (type != typeof(Panel) && type != typeof(Label) && type != typeof(Button) && type != typeof(PictureBox))
                return false;
            if (!child.HasOpaqueRectangularBacking())
                return false;

            var renderer = RenderManager.GetRenderer<Renderer>(child)?.GetType();
            if (type == typeof(Panel) && renderer == typeof(PanelRenderer)) {
                if (((Panel)child).AutoScroll || !child.TrySelectDirectLayers(directLayers, directText, out _))
                    return false;
                directLayers.Add(child);
                continue;
            }

            // Restrict independent raster layers to exact trusted stock leaves. A custom
            // painter could expose transparent pixels or change the composition while painting.
            if (child.Controls.GetAllControls().Any())
                return false;

            if (type == typeof(Label) && renderer == typeof(LabelRenderer)) {
                var label = (Label)child;
                if (label.Image is null && label.ImageList is null && child.EffectiveTextBrush is null &&
                    (directText || string.IsNullOrWhiteSpace(label.Text)))
                    directLayers.Add(child);
            } else if (!(type == typeof(Button) && renderer == typeof(ButtonRenderer)) &&
                       !(type == typeof(PictureBox) && renderer == typeof(PictureBoxRenderer))) {
                return false;
            }
        }

        return true;
    }

    private void PaintDirectChildren(PaintEventArgs parent, HashSet<Control> layers)
    {
        var info = new SKImageInfo(ScaledWidth, ScaledHeight, parent.Info.ColorType, parent.Info.AlphaType);
        parent.Canvas.ClipRect(new SKRect(0, 0, info.Width, info.Height));
        PaintChildren(new DirectCompositionPaintEventArgs(info, parent.Canvas, parent.Scaling, layers));
    }

    private void DrawDirectLayer(DirectCompositionPaintEventArgs parent, float offsetX, float offsetY)
    {
        FreeBackBuffer();
        var canvas = parent.Canvas;
        var info = new SKImageInfo(ScaledWidth, ScaledHeight, parent.Info.ColorType, parent.Info.AlphaType);
        using var measurement = PerformanceRecorder.Measure(PerformanceActivityKind.Render, this);
        canvas.Save();
        try {
            canvas.Translate(offsetX + ScaledLeft, offsetY + ScaledTop);
            canvas.ClipRect(new SKRect(0, 0, info.Width, info.Height));
            var args = new DirectCompositionPaintEventArgs(info, canvas, parent.Scaling, parent.Layers);
            RaisePaintBackground(args);
            RaisePaint(args);
            lastCompositedArea = DevicePresentationArea;
            PerformanceRecorder.Count(PerformanceCounterKind.ControlsComposited, control: this);
            measurement.Complete();
        } finally {
            canvas.Restore();
        }
    }

    private bool CanComposeWithoutIsolation()
        => Created && !IsDisposed && DeviceDpi == DpiHelper.LogicalDpi && ScaledWidth > 0 && ScaledHeight > 0 &&
            ClipGeometry is null && ShadowLocalArea.IsEmpty && !HasDistinctPresentationBounds &&
            EffectiveOpacity == 1f && EffectiveRotation == 0f && EffectiveScaleX == 1f && EffectiveScaleY == 1f &&
            EffectiveTranslationX == 0f && EffectiveTranslationY == 0f && !ShouldSerializeInteractionEffects();

    private bool HasOpaqueRectangularBacking()
        => CanComposeWithoutIsolation() && !behaviors.HasFlag(ControlBehaviors.Transparent) &&
            EffectiveBackgroundBrush is null && EffectiveBorderBrush is null &&
            CurrentStyle.GetBackgroundColor().Alpha == byte.MaxValue &&
            CurrentStyle.Border.GetWidth() == 0 && CurrentStyle.Border.GetRadius() == 0;

    // This frame-local set marks only the layers that bypass their own bitmap. The
    // normal child order, culling, callbacks and fallback are shared by PaintChildren.
    private sealed class DirectCompositionPaintEventArgs(SKImageInfo info, SKCanvas canvas,
        double scaling, HashSet<Control> layers) : PaintEventArgs(info, canvas, scaling)
    {
        internal HashSet<Control> Layers { get; } = layers;
    }
}
