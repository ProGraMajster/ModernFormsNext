using ModernFormsNext.Diagnostics;
using ModernFormsNext.Renderers;
using ModernFormsNext.WindowKit.Rendering;
using SkiaSharp;
using Phase = ModernFormsNext.WindowKit.Rendering.CompositionQualification.Phase;

namespace ModernFormsNext;

public partial class Control
{
    internal const string ExperimentalDirectFormLabelsSwitch = "ModernFormsNext.Experimental.DirectFormLabels";

    private bool TryComposeDirectFormClient(Control client, PaintEventArgs frame, float offsetX, float offsetY)
    {
        if (this is not ControlAdapter { ParentForm: Form form } || !form.OwnsCompositionClient(client))
            return RejectComposition(Phase.UnsupportedForm);
        if (frame.Scaling != 1d)
            return RejectComposition(Phase.UnsupportedDpi);
        if (frame.Canvas.TotalMatrix != SKMatrix.Identity || !frame.Canvas.IsClipRect ||
            frame.Info.ColorType is not (SKColorType.Bgra8888 or SKColorType.Rgba8888) ||
            frame.Info.AlphaType is not (SKAlphaType.Opaque or SKAlphaType.Premul) ||
            frame.Info.ColorSpace is not null)
            return RejectComposition(Phase.UnsupportedCanvas);
        if (!client.CanComposeWithoutIsolation())
            return RejectComposition(Phase.UnsupportedClient);

        // The native probe found small byte differences when Ganesh blends glyph edges
        // directly. Keep that content on the raster path while allowing adjacent
        // qualified opaque layers to draw directly into the active target.
        var diagnostics = form.RenderingDiagnostics;
        bool software = diagnostics.ActiveMode == RenderingMode.Software ||
            diagnostics.RequestedMode == RenderingMode.Software;
        bool directText = software && frame.Info.ColorType == SKImageInfo.PlatformColorType;
        List<Control> directLayers;
        using (CompositionQualification.Measure(Phase.LayerList, allocations: true))
            directLayers = new List<Control>();
        using (CompositionQualification.Measure(Phase.LayerSelection)) {
            if (!client.TrySelectDirectLayers(directLayers, directText, out bool hasLayer))
                return false;
            if (!hasLayer || (!software && directLayers.Count == 0))
                return RejectComposition(Phase.NoDirectLayer);
        }

        // The Form has already run its own paint hooks. Each projected layer completely
        // covers its local rectangle, so the transparent client group needs no backing.
        client.FreeBackBuffer();
        var canvas = frame.Canvas;
        canvas.Save();
        try {
            canvas.Translate(offsetX + client.ScaledLeft, offsetY + client.ScaledTop);
            HashSet<Control> layers;
            using (CompositionQualification.Measure(Phase.LayerSet, allocations: true))
                layers = new HashSet<Control>(directLayers, ReferenceEqualityComparer.Instance);
            client.PaintDirectChildren(frame, layers);
        } finally {
            canvas.Restore();
        }

        client.lastCompositedArea = client.DevicePresentationArea;
        CompositionQualification.Count(Phase.MixedApplied);
        return true;
    }

    private static bool RejectComposition(Phase reason)
    {
        CompositionQualification.Count(reason);
        return false;
    }

    private bool TrySelectDirectLayers(List<Control> directLayers, bool directText, out bool hasLayer)
    {
        hasLayer = false;
        foreach (var child in Controls.GetAllControls()) {
            CompositionQualification.Count(Phase.ChildVisited);
            if (!child.Visible || child.Width <= 0 || child.Height <= 0)
                continue;

            hasLayer = true;
            var type = child.GetType();
            if (!HasStockCompositionPainter(child))
                return RejectComposition(Phase.UnsupportedPainter);
            if (!child.HasOpaqueRectangularBacking())
                return RejectComposition(Phase.NonOpaqueLayer);

            if (type == typeof(Panel)) {
                int firstChildLayer = directLayers.Count;
                if (!((Panel)child).AutoScroll && child.TrySelectDirectLayers(directLayers, directText, out _)) {
                    directLayers.Add(child);
                } else {
                    directLayers.RemoveRange(firstChildLayer, directLayers.Count - firstChildLayer);
                    // This stock Panel has an opaque local background. Preserve its
                    // complete existing raster output when a trusted descendant needs
                    // isolation. A custom painter may reenter or mutate sibling state.
                    if (!child.CanIsolateStockSubtree())
                        return RejectComposition(Phase.UnsupportedIsolation);
                }
                continue;
            }

            if (type == typeof(CollectionView)) {
                if (!CanComposeCollectionShell((CollectionView)child))
                    return false;
                // The canonical rows remain ordinary bitmap owners. The viewport and
                // its children no longer rasterize into an additional full-view bitmap.
                directLayers.Add(child);
                continue;
            }

            // Restrict independent raster layers to exact trusted stock leaves. A custom
            // painter could expose transparent pixels or change the composition while painting.
            if (child.Controls.GetAllControls().Any())
                return RejectComposition(Phase.UnsupportedLeaf);

            if (type == typeof(Label)) {
                var label = (Label)child;
                if (label.Image is null && label.ImageList is null && child.EffectiveTextBrush is null &&
                    (directText || string.IsNullOrWhiteSpace(label.Text)))
                    directLayers.Add(child);
            }
        }

        return true;
    }

    private static bool HasStockCompositionPainter(Control control)
    {
        var type = control.GetType();
        Type? stockRenderer = type == typeof(Panel) ? typeof(PanelRenderer) :
            type == typeof(Label) ? typeof(LabelRenderer) :
            type == typeof(Button) ? typeof(ButtonRenderer) :
            type == typeof(PictureBox) ? typeof(PictureBoxRenderer) :
            type == typeof(CollectionView) ? typeof(ScrollableControlRenderer) : null;
        return stockRenderer is not null && RenderManager.GetRenderer<Renderer>(control)?.GetType() == stockRenderer;
    }

    private bool CanIsolateStockSubtree()
    {
        // Shape and transform isolation happens inside the original bitmap. Keep
        // native islands and user paint or effect hooks on the existing Form path.
        foreach (var child in Controls.GetAllControls()) {
            if (!child.Visible || child.Width <= 0 || child.Height <= 0)
                continue;

            if (!HasStockCompositionPainter(child) || child.ClipGeometry is not null ||
                child.ShouldSerializeInteractionEffects() || !child.CanIsolateStockSubtree())
                return false;
        }

        return true;
    }

    private static bool CanComposeCollectionShell(CollectionView view)
    {
        if (!view.VirtualizationEnabled || !view.UsesDefaultItemTemplate)
            return RejectComposition(Phase.UnqualifiedCollectionTemplate);

        foreach (var child in view.Controls.GetAllControls()) {
            CompositionQualification.Count(Phase.ChildVisited);
            if (!child.Visible || child.Width <= 0 || child.Height <= 0)
                continue;

            bool stockRow = view.OwnsDefaultCompositionRow(child) &&
                RenderManager.GetRenderer<Renderer>(child)?.GetType() == typeof(LabelRenderer);
            bool stockScrollbar = view.IsInternalScrollControl(child) &&
                (child.GetType() == typeof(VerticalScrollBar) || child.GetType() == typeof(HorizontalScrollBar)) &&
                RenderManager.GetRenderer<Renderer>(child)?.GetType() == typeof(ScrollBarRenderer);
            if ((!stockRow && !stockScrollbar) || !child.HasOpaqueRectangularBacking() ||
                child.Controls.GetAllControls().Any())
                return RejectComposition(Phase.UnqualifiedCollectionChild);
        }

        return true;
    }

    private void PaintDirectChildren(PaintEventArgs parent, HashSet<Control> layers)
    {
        var info = new SKImageInfo(ScaledWidth, ScaledHeight, parent.Info.ColorType, parent.Info.AlphaType);
        parent.Canvas.ClipRect(new SKRect(0, 0, info.Width, info.Height));
        PaintChildren(CreateDirectPaintArguments(info, parent, layers));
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
            var args = CreateDirectPaintArguments(info, parent, parent.Layers);
            RaisePaintBackground(args);
            RaisePaint(args);
            lastCompositedArea = DevicePresentationArea;
            PerformanceRecorder.Count(PerformanceCounterKind.ControlsComposited, control: this);
            measurement.Complete();
        } finally {
            canvas.Restore();
        }
    }

    private static DirectCompositionPaintEventArgs CreateDirectPaintArguments(SKImageInfo info,
        PaintEventArgs parent, HashSet<Control> layers)
    {
        using var sample = CompositionQualification.Measure(Phase.DirectPaintArguments, allocations: true);
        return new(info, parent, layers);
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
    private sealed class DirectCompositionPaintEventArgs : PaintEventArgs
    {
        internal DirectCompositionPaintEventArgs(SKImageInfo info, PaintEventArgs parent, HashSet<Control> layers)
            : base(info, parent.Canvas, parent.Scaling)
        {
            // Only a translated/clipped view of the same frame can borrow a snapshot or
            // a native texture. An independent raster paint creates its own arguments.
            CompositionSnapshots = parent.CompositionSnapshots;
            Layers = layers;
        }

        internal HashSet<Control> Layers { get; }
    }
}
