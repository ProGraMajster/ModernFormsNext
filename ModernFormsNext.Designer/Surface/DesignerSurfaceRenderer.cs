using ModernFormsNext;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Designer.Layout;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designing;
using ModernFormsNext.Drawing;
using ModernFormsNext.Rendering.Skia;
using SkiaSharp;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace ModernFormsNext.Designer.Surface;

internal sealed class DesignerSurfaceRenderer : IDisposable
{
    private readonly DesignerCoordinateMapper coordinateMapper = new();
    private readonly DesignerLayoutEngine layoutEngine = new();
    private readonly ConditionalWeakTable<DesignControlNode, PreviewFailureLog> previewFailures = new();
    private DesignDocument? activeFailureDocument;
    private readonly HashSet<string> loggedEmbeddedPreviewMessages = [];
    private readonly Dictionary<DesignControlNode, string> runtimeRenderDiagnostics = [];
    private readonly Dictionary<DesignControlNode, string> placeholderRenderDiagnostics = [];
    private DesignerEmbeddedPreviewCache? embeddedPreviewCache;
    private int embeddedPreviewToolboxVersion = -1;
    private string? embeddedPreviewProjectPath;
    private string? lastFrameDiagnostics;
    private readonly HashSet<DesignControlNode> selectedNodes = new(ReferenceEqualityComparer.Instance);
    private DesignerImagePreviewFrame? imageFrame;
    private DesignerImagePreviewFrame? retainedImageFrame;
    private bool disposed;

    public void Render(PaintEventArgs e, DesignerSession state, int width, int height, DesignBounds? marquee = null,
        IReadOnlyList<DesignerSnapGuide>? guides = null)
    {
        if (disposed)
            return;

        var outerFrame = imageFrame;
        var previousFrame = outerFrame is null ? retainedImageFrame : null;
        if (outerFrame is null)
            retainedImageFrame = null;
        var frame = new DesignerImagePreviewFrame(state.CurrentProjectPath, state.CurrentDocumentPath, previousFrame);
        imageFrame = frame;
        try
        {
            RenderCore(e, state, width, height, marquee, guides);
            if (outerFrame is null && !disposed)
            {
                frame.Complete();
                retainedImageFrame = frame;
            }
        }
        finally
        {
            imageFrame = outerFrame;
            previousFrame?.Dispose();
            if (!ReferenceEquals(frame, retainedImageFrame))
                frame.Dispose();
        }
    }

    public void Dispose()
    {
        disposed = true;
        retainedImageFrame?.Dispose();
        retainedImageFrame = null;
    }

    private void RenderCore(PaintEventArgs e, DesignerSession state, int width, int height, DesignBounds? marquee,
        IReadOnlyList<DesignerSnapGuide>? guides)
    {
        using var performance = PerformanceRecorder.Measure(PerformanceActivityKind.DesignerRender);
        if (!ReferenceEquals(activeFailureDocument, state.Document))
        {
            activeFailureDocument = state.Document;
            previewFailures.Clear();
        }
        LogFrameDiagnostics(state, width, height);
        selectedNodes.Clear();
        selectedNodes.UnionWith(state.SelectedNodes);

        var view = coordinateMapper.GetView(state, width, height);
        var formBounds = DesignerDpiCoordinateConverter.LogicalToDevice(
            new System.Drawing.Rectangle(view.FormX, view.FormY, view.FormWidth, view.FormHeight),
            e.Scaling);
        var clientBounds = DesignerDpiCoordinateConverter.LogicalToDevice(
            new System.Drawing.Rectangle(view.ClientX, view.ClientY, view.ClientWidth, view.ClientHeight),
            e.Scaling);
        var previewPaintArgs = new PaintEventArgs(
            e.Info,
            e.Canvas,
            DesignerDpiCoordinateConverter.CombineWithPreviewScale(e.Scaling, view.Scale));

        e.Canvas.FillRectangle(new System.Drawing.Rectangle(0, 0, e.LogicalToDeviceUnits(width), e.LogicalToDeviceUnits(height)), DesignerColors.Workspace);
        var layout = layoutEngine.Layout(state.Document, state.PreviewResourcePolicy);

        DrawRoot(e, previewPaintArgs, state, formBounds, clientBounds, view);

        e.Canvas.Save();
        e.Canvas.ClipRect(clientBounds.ToSKRect());
        ApplyDescendantGeometryClip(e.Canvas, state.Document.Properties, state.Document.Size.Width, state.Document.Size.Height, clientBounds,
            message => state.Log(message));

        DrawNodesInPaintOrder(
            e,
            previewPaintArgs,
            state,
            layout,
            state.Document.Controls,
            parentNode: null,
            view,
            offsetX: 0,
            offsetY: 0,
            previewStack: new HashSet<string>(StringComparer.Ordinal));

        if (guides is { Count: > 0 }) DesignerGuidePainter.Draw(e, view, guides);

        if (marquee is { } rectangle)
        {
            var bounds = DesignerDpiCoordinateConverter.LogicalToDevice(coordinateMapper.ToSurfaceBounds(rectangle, view), e.Scaling);
            using var paint = new SKPaint { Color = DesignerColors.Accent.WithAlpha(35), Style = SKPaintStyle.Fill };
            e.Canvas.DrawRect(bounds.ToSKRect(), paint);
            paint.Color = DesignerColors.Accent;
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = e.LogicalToDeviceUnits(1);
            e.Canvas.DrawRect(bounds.ToSKRect(), paint);
        }

        e.Canvas.Restore();

        if (state.SelectedNode is null)
        {
            var rootHandles = state.Document.RootKind == DesignRootKind.UserControl
                ? DesignerHitTestService.GetRootHandles()
                : [];
            DesignerSelectionAdorner.Draw(e, formBounds, rootHandles);
        }
        performance.Complete();
    }

    public bool TryMapToDocument(
        DesignerSession state,
        int width,
        int height,
        float x,
        float y,
        out DesignPoint point)
        => coordinateMapper.TryMapToDocument(state, width, height, x, y, out point);

    private static void DrawRoot(
        PaintEventArgs surfacePaintArgs,
        PaintEventArgs previewPaintArgs,
        DesignerSession state,
        System.Drawing.Rectangle formBounds,
        System.Drawing.Rectangle clientBounds,
        DesignerSurfaceView view)
    {
        surfacePaintArgs.Canvas.FillRectangle(formBounds, DesignerColors.FormBorder);

        if (state.Document.RootKind == DesignRootKind.UserControl)
        {
            surfacePaintArgs.Canvas.FillRectangle(clientBounds, new SKColor(245, 245, 245));
            surfacePaintArgs.Canvas.DrawRectangle(formBounds, new SKColor(123, 183, 224), surfacePaintArgs.LogicalToDeviceUnits(1));
            DesignerGridPainter.Draw(surfacePaintArgs, clientBounds, view, state.SnappingOptions);
            return;
        }

        surfacePaintArgs.Canvas.FillRectangle(
            new System.Drawing.Rectangle(formBounds.Left, formBounds.Top, formBounds.Width, surfacePaintArgs.LogicalToDeviceUnits(view.TitleHeight)),
            new SKColor(218, 232, 246));
        surfacePaintArgs.Canvas.FillRectangle(clientBounds, new SKColor(245, 245, 245));
        surfacePaintArgs.Canvas.DrawRectangle(formBounds, new SKColor(123, 183, 224), surfacePaintArgs.LogicalToDeviceUnits(1));
        DesignerGridPainter.Draw(surfacePaintArgs, clientBounds, view, state.SnappingOptions);
        surfacePaintArgs.Canvas.DrawText(
            state.Document.BaseTypeName is not null && state.Document.Properties.TryGetValue("Text", out var inheritedText)
                && inheritedText.Value is string title ? title : state.Document.FormName,
            Theme.UIFont,
            surfacePaintArgs.LogicalToDeviceUnits(Theme.FontSize),
            new System.Drawing.Rectangle(
                formBounds.Left + surfacePaintArgs.LogicalToDeviceUnits(12),
                formBounds.Top,
                formBounds.Width - surfacePaintArgs.LogicalToDeviceUnits(24),
                surfacePaintArgs.LogicalToDeviceUnits(view.TitleHeight)),
            new SKColor(15, 32, 44),
            ContentAlignment.MiddleLeft,
            maxLines: 1,
            ellipsis: true);
    }

    private void DrawNode(
        PaintEventArgs surfacePaintArgs,
        PaintEventArgs previewPaintArgs,
        DesignerSession state,
        DesignerLayoutResult layout,
        DesignControlNode node,
        DesignerSurfaceView view,
        int offsetX,
        int offsetY,
        HashSet<string> previewStack)
    {
        if (!DesignerLayoutProperties.IsVisible(node) || layout.GetVisibleBounds(state.Document, node).Width <= 0)
            return;

        var localAbsolute = layout.GetEffectiveBounds(node);
        var absolute = Offset(localAbsolute, offsetX, offsetY);
        var surfaceBounds = coordinateMapper.ToSurfaceBounds(absolute, view);
        var bounds = DesignerDpiCoordinateConverter.LogicalToDevice(surfaceBounds, surfacePaintArgs.Scaling);
        var selected = selectedNodes.Contains(node);
        var isProjectUserControl = state.IsProjectUserControlType(node.TypeName);

        if (layout.PreviewDiagnostics.TryGetValue(node, out string? previewError))
        {
            LogRuntimeRenderFailure(state, node, previewError);
            DrawPanel(previewPaintArgs, bounds);
            DrawCenteredText(previewPaintArgs, $"{node.Name} (preview deferred)", bounds, new SKColor(32, 38, 46));
            if (selected)
                DrawSelection(surfacePaintArgs, state, node, bounds);
            return; // Lazy placeholder: no table grid, runtime creation or descendant painting.
        }

        if (isProjectUserControl)
        {
            var bitmap = state.ControlRenderMode == DesignerControlRenderMode.Runtime &&
                !previewStack.Any() && layout.GetVisibleBounds(state.Document, node).Height > 0
                ? state.ExecutablePreview?.GetRaster(node, bounds.Width, bounds.Height, previewPaintArgs.Scaling)
                : null;
            if (bitmap is not null)
                surfacePaintArgs.Canvas.DrawBitmap(bitmap, bounds.ToSKRect(), new SKSamplingOptions(SKFilterMode.Nearest));
            else if (!TryDrawEmbeddedPreview(
                surfacePaintArgs,
                previewPaintArgs,
                state,
                node,
                absolute,
                bounds,
                view,
                previewStack))
            {
                LogPlaceholderRenderDiagnostics(state, node, bounds);
                DrawUnavailablePreview(previewPaintArgs, node, bounds, "runtime only");
            }
        }
        else if (ShouldUseSpecialDesignerRendering(node))
        {
            DrawSpecialContainer(surfacePaintArgs, previewPaintArgs, node, layout, view, bounds, offsetX, offsetY);
        }
        else if (state.ControlRenderMode == DesignerControlRenderMode.Runtime && !isProjectUserControl)
        {
            DrawRuntimeControl(surfacePaintArgs, previewPaintArgs, state, node, absolute, bounds);
        }
        else
        {
            LogPlaceholderRenderDiagnostics(state, node, bounds);
            DrawPlaceholder(previewPaintArgs, node, bounds);
        }

        var paintedPageTree = state.ControlRenderMode == DesignerControlRenderMode.Runtime
            && DesignerPagePreview.IsPageContainer(node) && !isProjectUserControl;
        if (paintedPageTree)
        foreach (var selectedChild in state.SelectedNodes)
        {
            if (ReferenceEquals(selectedChild, node) || layout.GetVisibleBounds(state.Document, selectedChild) is not { Width: > 0, Height: > 0 }) continue;
            for (var parent = state.FindParent(selectedChild); parent is not null; parent = state.FindParent(parent))
                if (ReferenceEquals(parent, node))
                {
                    var selectedBounds = coordinateMapper.ToSurfaceBounds(Offset(layout.GetEffectiveBounds(selectedChild), offsetX, offsetY), view);
                    DrawSelection(surfacePaintArgs, state, selectedChild,
                        DesignerDpiCoordinateConverter.LogicalToDevice(selectedBounds, surfacePaintArgs.Scaling));
                    break;
                }
        }
        if (node.Children.Count > 0 && !isProjectUserControl && !paintedPageTree)
        {
            surfacePaintArgs.Canvas.Save();
            surfacePaintArgs.Canvas.ClipRect(GetChildClipBounds(bounds).ToSKRect());
            ApplyDescendantGeometryClip(surfacePaintArgs.Canvas, node.Properties, absolute.Width, absolute.Height, bounds,
                message => LogRuntimePropertyFailure(state, node, message));

            if (DesignerSpecialContainers.IsTabControl(node))
            {
                if (DesignerSpecialContainers.GetSelectedTabPage(node) is { } page)
                    DrawNode(surfacePaintArgs, previewPaintArgs, state, layout, page, view, offsetX, offsetY, previewStack);
            }
            else
            {
                DrawNodesInPaintOrder(
                    surfacePaintArgs,
                    previewPaintArgs,
                    state,
                    layout,
                    node.Children,
                    node,
                    view,
                    offsetX,
                    offsetY,
                    previewStack);
            }

            surfacePaintArgs.Canvas.Restore();
        }

        if (selected)
            DrawSelection(surfacePaintArgs, state, node, bounds);
    }

    private static void DrawSelection(PaintEventArgs e, DesignerSession state, DesignControlNode node,
        System.Drawing.Rectangle bounds)
        => DesignerSelectionAdorner.Draw(e, bounds,
            state.SelectedNodes.Count == 1 && !node.IsInheritanceLocked ? DesignerLayoutProperties.GetResizeHandles(node) : [],
            state.SelectedNodes.Count > 1 && ReferenceEquals(state.SelectedNode, node));

    private static void ApplyDescendantGeometryClip(SKCanvas canvas, IReadOnlyDictionary<string, DesignPropertyValue> properties,
        int width, int height, System.Drawing.Rectangle destination, Action<string> diagnostic)
    {
        if (!properties.TryGetValue(nameof(Control.ClipGeometry), out var stored) || stored.Kind == DesignPropertyValueKind.Null) return;
        try
        {
            var geometry = DesignerPropertyValueEditor.FromDesignPropertyValue(stored, typeof(Geometry)) as Geometry
                ?? throw new FormatException("A preview clip requires supported geometry data.");
            using var path = SkiaGeometryConverter.CreatePath(geometry, new System.Drawing.SizeF(1, 1));
            // Children are projected individually in the canonical Designer tree. Apply the parent's
            // same local path to their composition. This node's own adorner is drawn after the scope.
            SKMatrix original = canvas.TotalMatrix;
            try
            {
                canvas.Translate(destination.Left, destination.Top);
                canvas.Scale(destination.Width / (float)Math.Max(1, width), destination.Height / (float)Math.Max(1, height));
                canvas.ClipPath(path, SKClipOperation.Intersect, true);
            }
            finally { canvas.SetMatrix(original); }
        }
        catch (Exception failure) when (failure is FormatException or ArgumentException or InvalidOperationException)
        {
            canvas.ClipRect(SKRect.Empty);
            diagnostic("ClipGeometry: " + failure.Message);
        }
    }

    private bool TryDrawEmbeddedPreview(
        PaintEventArgs surfacePaintArgs,
        PaintEventArgs previewPaintArgs,
        DesignerSession state,
        DesignControlNode instanceNode,
        DesignBounds logicalBounds,
        System.Drawing.Rectangle deviceBounds,
        DesignerSurfaceView view,
        HashSet<string> previewStack)
    {
        var cache = GetEmbeddedPreviewCache(state);

        if (!cache.TryGetPreview(
            instanceNode.TypeName,
            new DesignSize(logicalBounds.Width, logicalBounds.Height),
            out var preview,
            out var error))
        {
            LogEmbeddedPreviewMessage(
                state,
                $"fallback:{instanceNode.TypeName}:{error}",
                $"Custom UserControl preview fallback for {instanceNode.Name} ({instanceNode.TypeName}): {error}");
            return false;
        }

        if (!previewStack.Add(preview!.TypeName))
        {
            LogEmbeddedPreviewMessage(
                state,
                $"cycle:{preview.TypeName}",
                $"Custom UserControl preview cycle detected at {instanceNode.Name} ({preview.TypeName}); using placeholder fallback.");
            return false;
        }

        try
        {
            DrawEmbeddedPreviewRoot(
                surfacePaintArgs,
                previewPaintArgs,
                state,
                instanceNode,
                preview.Document,
                logicalBounds,
                deviceBounds);

            surfacePaintArgs.Canvas.Save();
            try
            {
                surfacePaintArgs.Canvas.ClipRect(deviceBounds.ToSKRect());
                ApplyDescendantGeometryClip(surfacePaintArgs.Canvas, preview.Document.Properties, preview.Document.Size.Width, preview.Document.Size.Height, deviceBounds,
                    message => LogRuntimePropertyFailure(state, instanceNode, message));
                DrawNodesInPaintOrder(
                    surfacePaintArgs,
                    previewPaintArgs,
                    state,
                    preview.Layout,
                    preview.Document.Controls,
                    parentNode: null,
                    view,
                    logicalBounds.X,
                    logicalBounds.Y,
                    previewStack);
            }
            finally
            {
                surfacePaintArgs.Canvas.Restore();
            }

            LogEmbeddedPreviewMessage(
                state,
                $"success:{preview.TypeName}:{preview.DocumentPath}",
                $"Rendered safe custom UserControl preview for {instanceNode.Name} ({preview.TypeName}) " +
                $"from {preview.DocumentPath}; root children={preview.Document.Controls.Count}.");
            return true;
        }
        finally
        {
            previewStack.Remove(preview.TypeName);
        }
    }

    private void DrawEmbeddedPreviewRoot(
        PaintEventArgs surfacePaintArgs,
        PaintEventArgs previewPaintArgs,
        DesignerSession state,
        DesignControlNode instanceNode,
        DesignDocument previewDocument,
        DesignBounds logicalBounds,
        System.Drawing.Rectangle deviceBounds)
    {
        if (state.ControlRenderMode != DesignerControlRenderMode.Runtime)
        {
            DrawPanel(previewPaintArgs, deviceBounds);
            return;
        }

        var rootNode = new DesignControlNode
        {
            TypeName = typeof(UserControl).FullName!,
            Name = instanceNode.Name,
            Bounds = new DesignBounds(0, 0, logicalBounds.Width, logicalBounds.Height),
            Properties = new SortedDictionary<string, DesignPropertyValue>(
                previewDocument.Properties,
                StringComparer.Ordinal)
        };

        // Parent-authored instance properties run after the custom control's generated defaults at
        // runtime, so they also override root defaults in the data-only preview projection.
        foreach (var property in instanceNode.Properties)
            rootNode.Properties[property.Key] = property.Value;

        DrawRuntimeControl(
            surfacePaintArgs,
            previewPaintArgs,
            state,
            rootNode,
            logicalBounds,
            deviceBounds);
    }

    private DesignerEmbeddedPreviewCache GetEmbeddedPreviewCache(DesignerSession state)
    {
        var projectPath = state.CurrentProjectPath;

        if (embeddedPreviewCache is null
            || embeddedPreviewToolboxVersion != state.ToolboxVersion
            || !ReferenceEquals(embeddedPreviewCache.ResourcePolicy, state.PreviewResourcePolicy)
            || !string.Equals(embeddedPreviewProjectPath, projectPath, StringComparison.OrdinalIgnoreCase))
        {
            embeddedPreviewProjectPath = projectPath;
            embeddedPreviewToolboxVersion = state.ToolboxVersion;
            embeddedPreviewCache = new DesignerEmbeddedPreviewCache(projectPath, state.ProjectUserControls, state.PreviewResourcePolicy);
            loggedEmbeddedPreviewMessages.Clear();
        }

        return embeddedPreviewCache;
    }

    private void LogEmbeddedPreviewMessage(
        DesignerSession state,
        string key,
        string message)
    {
        if (loggedEmbeddedPreviewMessages.Add(key))
            state.Log(message);
    }

    private static void DrawPlaceholder(PaintEventArgs e, DesignControlNode node, System.Drawing.Rectangle bounds)
    {
        switch (node.TypeName)
        {
            case "Panel":
                DrawPanel(e, bounds);
                break;
            case "Label":
                DrawLabel(e, node, bounds);
                break;
            case "TextBox":
            case "RichTextBox":
                DrawTextBox(e, node, bounds);
                break;
            case "Button":
                DrawButton(e, node, bounds);
                break;
            default:
                DrawUnknown(e, node, bounds);
                break;
        }
    }

    private static bool ShouldUseSpecialDesignerRendering(DesignControlNode node)
        => DesignerSpecialContainers.IsSplitContainer(node)
        || DesignerSpecialContainers.IsTabControl(node)
        || DesignerSpecialContainers.IsFlowLayoutPanel(node)
        || DesignerSpecialContainers.IsTableLayoutPanel(node)
        || DesignerSpecialContainers.IsTabPage(node)
        || DesignerSpecialContainers.IsSplitPanel(node);

    private void DrawSpecialContainer(
        PaintEventArgs surfacePaintArgs,
        PaintEventArgs previewPaintArgs,
        DesignControlNode node,
        DesignerLayoutResult layout,
        DesignerSurfaceView view,
        System.Drawing.Rectangle bounds,
        int offsetX,
        int offsetY)
    {
        if (DesignerSpecialContainers.IsSplitContainer(node))
        {
            DrawPanel(previewPaintArgs, bounds);
            var logicalSplitterBounds = Offset(
                DesignerSpecialContainers.GetSplitterBounds(node, layout.GetEffectiveBounds(node)),
                offsetX,
                offsetY);
            var splitter = coordinateMapper.ToSurfaceBounds(logicalSplitterBounds, view);
            var deviceSplitterBounds = DesignerDpiCoordinateConverter.LogicalToDevice(splitter, surfacePaintArgs.Scaling);
            surfacePaintArgs.Canvas.FillRectangle(deviceSplitterBounds, new SKColor(190, 190, 190));
            surfacePaintArgs.Canvas.DrawRectangle(deviceSplitterBounds, new SKColor(115, 115, 115));
            return;
        }

        if (DesignerSpecialContainers.IsTabControl(node))
        {
            DrawTabControl(previewPaintArgs, node, bounds);
            return;
        }

        if (DesignerSpecialContainers.IsTableLayoutPanel(node))
        {
            DrawPanel(previewPaintArgs, bounds);
            DrawTableGrid(previewPaintArgs, node, bounds);
            return;
        }

        if (DesignerSpecialContainers.IsFlowLayoutPanel(node)
            || DesignerSpecialContainers.IsSplitPanel(node)
            || DesignerSpecialContainers.IsTabPage(node))
        {
            DrawPanel(previewPaintArgs, bounds);
        }
    }

    private void DrawNodesInPaintOrder(
        PaintEventArgs surfacePaintArgs,
        PaintEventArgs previewPaintArgs,
        DesignerSession state,
        DesignerLayoutResult layout,
        DesignControlCollection nodes,
        DesignControlNode? parentNode,
        DesignerSurfaceView view,
        int offsetX,
        int offsetY,
        HashSet<string> previewStack)
    {
        // Ordinary document collections are front-to-back, so paint them from the last element to
        // index zero. Sequential containers retain runtime collection order and therefore paint
        // forward. This is deliberately container-aware rather than a global reverse operation.
        if (parentNode is not null && PreservesSequentialChildOrder(parentNode))
        {
            for (var index = 0; index < nodes.Count; index++)
                DrawNode(surfacePaintArgs, previewPaintArgs, state, layout, nodes[index], view, offsetX, offsetY, previewStack);

            return;
        }

        for (var index = nodes.Count - 1; index >= 0; index--)
            DrawNode(surfacePaintArgs, previewPaintArgs, state, layout, nodes[index], view, offsetX, offsetY, previewStack);
    }

    private static bool PreservesSequentialChildOrder(DesignControlNode node)
        => DesignerSpecialContainers.IsFlowLayoutPanel(node)
        || DesignerSpecialContainers.IsTableLayoutPanel(node)
        || DesignerSpecialContainers.IsTabControl(node);

    private static void DrawTabControl(PaintEventArgs e, DesignControlNode node, System.Drawing.Rectangle bounds)
    {
        e.Canvas.FillRectangle(bounds, new SKColor(245, 245, 245));
        e.Canvas.DrawRectangle(bounds, new SKColor(115, 115, 115));

        var headerHeight = e.LogicalToDeviceUnits(24);
        var x = bounds.Left + e.LogicalToDeviceUnits(4);
        var selectedIndex = DesignerSpecialContainers.GetSelectedTabIndex(node);

        for (var index = 0; index < node.Children.Count; index++)
        {
            var page = node.Children[index];

            if (!DesignerSpecialContainers.IsTabPage(page))
                continue;

            var text = GetText(page, page.Name);
            var tabWidth = e.LogicalToDeviceUnits(Math.Clamp(48 + (text.Length * 6), 64, 140));
            var tabBounds = new System.Drawing.Rectangle(x, bounds.Top + e.LogicalToDeviceUnits(2), tabWidth, headerHeight);
            var selected = index == selectedIndex;

            e.Canvas.FillRectangle(tabBounds, selected ? new SKColor(255, 255, 255) : new SKColor(230, 230, 230));
            e.Canvas.DrawRectangle(tabBounds, new SKColor(115, 115, 115));
            e.Canvas.DrawText(
                text,
                Theme.UIFont,
                e.LogicalToDeviceUnits(Theme.FontSize),
                new System.Drawing.Rectangle(tabBounds.Left + e.LogicalToDeviceUnits(6), tabBounds.Top, Math.Max(1, tabBounds.Width - e.LogicalToDeviceUnits(12)), tabBounds.Height),
                new SKColor(20, 20, 20),
                ContentAlignment.MiddleLeft,
                maxLines: 1,
                ellipsis: true);

            x += tabWidth;
        }
    }

    private static void DrawTableGrid(PaintEventArgs e, DesignControlNode node, System.Drawing.Rectangle bounds)
    {
        var columns = Math.Max(1, DesignerSpecialContainers.GetInt(node, DesignerSpecialContainers.ColumnCountPropertyName, 2));
        var rows = Math.Max(1, DesignerSpecialContainers.GetInt(node, DesignerSpecialContainers.RowCountPropertyName, 2));

        using var paint = new SKPaint
        {
            Color = new SKColor(165, 165, 165),
            StrokeWidth = Math.Max(1, e.LogicalToDeviceUnits(1)),
            IsAntialias = false,
            PathEffect = SKPathEffect.CreateDash(
                new[] { (float)Math.Max(1, e.LogicalToDeviceUnits(3)), (float)Math.Max(1, e.LogicalToDeviceUnits(3)) },
                0)
        };

        for (var column = 1; column < columns; column++)
        {
            var x = bounds.Left + (int)((long)bounds.Width * column / columns);
            e.Canvas.DrawLine(x, bounds.Top, x, bounds.Bottom, paint);
        }

        for (var row = 1; row < rows; row++)
        {
            var y = bounds.Top + (int)((long)bounds.Height * row / rows);
            e.Canvas.DrawLine(bounds.Left, y, bounds.Right, y, paint);
        }
    }

    private void DrawRuntimeControl(
        PaintEventArgs surfacePaintArgs,
        PaintEventArgs previewPaintArgs,
        DesignerSession state,
        DesignControlNode node,
        DesignBounds logicalBounds,
        System.Drawing.Rectangle deviceBounds)
    {
        if (DesignerPagePreview.IsPageContainer(node))
        {
            var size = new System.Drawing.Size(Math.Max(1, logicalBounds.Width), Math.Max(1, logicalBounds.Height));
            var pagePreview = DesignerPagePreview.TryCreate(node, size, out var pageError,
                resourcePolicy: state.PreviewResourcePolicy, imageFrame: imageFrame,
                assetDiagnostic: (child, message) => LogRuntimePropertyFailure(state, child, message));
            if (pagePreview is not null)
            {
                try
                {
                    RuntimeControlPainter.TryPaint(surfacePaintArgs, pagePreview.Root, size,
                        deviceBounds, out _, out pageError);
                }
                finally
                {
                    LogRuntimeCleanup(state, node, pagePreview.TryDispose());
                }
            }
            if (pageError is not null)
            {
                LogRuntimeRenderFailure(state, node, pageError);
                DrawUnavailablePreview(previewPaintArgs, node, deviceBounds, "preview unavailable");
            }
            else
            {
                ClearRuntimeRenderFailure(node);
            }
            return; // The production paint pass already includes authored and implicit children.
        }

        string stage = "Construct";
        Control? control = null;
        var canvas = surfacePaintArgs.Canvas;
        int saveCount = canvas.SaveCount;
        try
        {
            if (ResolveFrameworkControlType(node.TypeName) is not { } controlType
                || !typeof(Control).IsAssignableFrom(controlType))
            {
                LogRuntimeRenderFailure(state, node, $"Could not safely create framework control for type '{node.TypeName}'.");
                DrawUnavailablePreview(previewPaintArgs, node, deviceBounds, "preview unavailable");
                return;
            }

            // A known framework subclass must obey table admission even if it uses a
            // different metadata name and is painted through the individual-control path.
            if (typeof(TableLayoutPanel).IsAssignableFrom(controlType)
                && !DesignerTablePreviewAdmission.TryValidate([node], state.PreviewResourcePolicy, out string? tableError))
            {
                LogRuntimeRenderFailure(state, node, tableError!);
                DrawUnavailablePreview(previewPaintArgs, node, deviceBounds, "preview deferred");
                return;
            }
            control = (Control)Activator.CreateInstance(controlType)!;
            stage = "Apply properties";
            DesignerPreviewControl.Prepare(control);
            control.Name = node.Name;
            var logicalSize = new System.Drawing.Size(Math.Max(1, logicalBounds.Width), Math.Max(1, logicalBounds.Height));
            control.Bounds = new System.Drawing.Rectangle(System.Drawing.Point.Empty, logicalSize);
            var propertyErrors = new List<string>();
            var appliedPropertyCount = ApplyPreviewProperties(control, node, propertyErrors, includeLayout: false, imageFrame: imageFrame);
            ApplyDesignTimePreviewState(control, node);
            if (propertyErrors.Count > 0)
                LogRuntimePropertyFailure(state, node, string.Join(" | ", propertyErrors),
                    string.Join(" | ", propertyErrors.Select(DesignerPreviewControl.FailureSignature)));
            else if (previewFailures.TryGetValue(node, out var previous))
                previous.Property = null;

            stage = "Paint";
            canvas.Save();
            canvas.ClipRect(deviceBounds.ToSKRect());
            if (!RuntimeControlPainter.TryPaint(surfacePaintArgs, control, logicalSize, deviceBounds, out var diagnostics, out var error))
            {
                LogRuntimeRenderFailure(state, node, error ?? "Unknown renderer failure.");
                DrawUnavailablePreview(previewPaintArgs, node, deviceBounds, "preview unavailable");
            }
            else
            {
                ClearRuntimeRenderFailure(node);
                LogRuntimeRenderDiagnostics(state, node, control, diagnostics, appliedPropertyCount, propertyErrors.Count);
            }
        }
        catch (Exception exception)
        {
            LogRuntimeRenderFailure(state, node, DesignerPreviewControl.Failure(stage, exception));
            DrawUnavailablePreview(previewPaintArgs, node, deviceBounds, "preview unavailable");
        }
        finally
        {
            canvas.RestoreToCount(saveCount);
            if (control is not null)
                LogRuntimeCleanup(state, node, DesignerPreviewControl.Dispose(control));
        }
    }

    internal static Type? ResolveFrameworkControlType(string typeName)
    {
        // Preview rendering resolves types only from the already-loaded framework assembly. Using
        // Type.GetType for an assembly-qualified project type could load user binaries before the
        // custom UserControl boundary is recognized, which would violate the data-only contract.
        if (string.IsNullOrWhiteSpace(typeName)) return null;
        var normalized = typeName.Trim();
        if (normalized.StartsWith("global::", StringComparison.Ordinal)) normalized = normalized[8..];
        // Only exact metadata identifiers reach reflection: no assembly-qualified generic
        // arguments, arrays, embedded NUL truncation or other CLR type-name expressions.
        if (!normalized.Split('.').All(DesignDocumentValidator.IsValidCSharpIdentifier)) return null;
        // The navigation presenter owns its runtime chrome. An authored node cannot construct it.
        if (normalized is nameof(NavigationHeader) or "ModernFormsNext.NavigationHeader") return null;
        var frameworkAssembly = typeof(Control).Assembly;
        return frameworkAssembly.GetType(normalized, throwOnError: false)
            ?? frameworkAssembly.GetType($"ModernFormsNext.{normalized}", throwOnError: false);
    }

    internal static int ApplyPreviewProperties(Control control, DesignControlNode node, List<string> propertyErrors, bool includeLayout,
        bool ignoreUnknownProperties = false, DesignerImagePreviewFrame? imageFrame = null,
        Action<string>? assetDiagnostic = null)
    {
        var appliedCount = 0;
        if (control.GetType() == typeof(NavigationPage))
            ((NavigationPage)control).EnableNavigationBarPreview();
        else if (control.GetType() == typeof(AppShell))
            ((AppShell)control).EnableNavigationBarPreview();
        foreach (var property in node.Properties)
        {
            var propertyPath = NormalizeRuntimePropertyPath(property.Key);

            if (control is TableLayoutPanel table && property.Key is "RowStyles" or "ColumnStyles")
            {
                if (property.Value.Kind != DesignPropertyValueKind.String
                    || !TableTrackDesignValue.TryRead(property.Value.Value as string, out var tracks))
                {
                    propertyErrors.Add(TableTrackDesignValue.Format);
                    continue;
                }
                foreach (var track in tracks)
                {
                    var mode = Enum.Parse<SizeType>(track.Mode);
                    if (property.Key == "RowStyles")
                        table.RowStyles.Add(new RowStyle(mode, track.Size, track.Minimum, track.Maximum));
                    else
                        table.ColumnStyles.Add(new ColumnStyle(mode, track.Size, track.Minimum, track.Maximum));
                }
                appliedCount++;
                continue;
            }

            // Keep the design context installed for the entire detached instance lifetime.
            if (propertyPath is nameof(Control.Site) || propertyPath.StartsWith("Site.", StringComparison.Ordinal))
            {
                propertyErrors.Add("Site is managed by the Designer.");
                continue;
            }

            // Recipe playback belongs to the opt-in editor sample. A normal surface frame
            // neither applies this metadata through reflection nor parses or schedules it.
            if (propertyPath == AnimationRecipeDesignValue.PropertyName)
                continue;

            if (propertyPath == DesignerProjectAssets.ImageProperty)
            {
                // Layout and baseline projections do not load assets. Only the
                // painting projection receives a frame with an I/O budget.
                if (imageFrame is null)
                    continue;
                string? error = ModernFormsNext.Drawing.ProjectAssets.SupportsImage(control)
                    ? imageFrame.Apply(control, property.Value)
                    : "A project image must target a supported control.";
                if (error is null)
                    appliedCount++;
                else if (assetDiagnostic is not null)
                    assetDiagnostic(error);
                else
                    propertyErrors.Add(error);
                continue;
            }

            if (control is PictureBox && propertyPath == nameof(PictureBox.ImageLocation) && assetDiagnostic is not null)
            {
                if (property.Value.Kind != DesignPropertyValueKind.Null)
                    assetDiagnostic(LegacyImagePreviewDiagnostic);
                continue;
            }

            if (propertyPath == LayoutTransitionDesignValue.PropertyName)
            {
                // Static previews validate the closed metadata but never install motion policies.
                // This also applies to production page trees containing created descendants.
                if (LayoutTransitionDesignValue.TryRead(property.Value, out _, out _, out _, out _, out var transitionError))
                    appliedCount++;
                else
                    propertyErrors.Add($"{property.Key}: {transitionError}");
                continue;
            }

            if (propertyPath == VisualStateTransitionDesignValue.PropertyName)
            {
                // Validate and retain authored motion metadata without scheduling animations in
                // a static preview. Generated runtime code installs the selected brush policy.
                if (VisualStateTransitionDesignValue.TryRead(property.Value, out _, out var transitionError))
                    appliedCount++;
                else
                    propertyErrors.Add($"{property.Key}: {transitionError}");
                continue;
            }

            if (!includeLayout && IsDesignerAuthoredLayoutProperty(propertyPath))
                continue;
            if (propertyPath is DesignNodeRoleNames.RolePropertyName or DesignNodeRoleNames.DisplayNamePropertyName or DesignNodeRoleNames.DisplayTypePropertyName
                || propertyPath is "TableColumn" or "TableRow" or "TableColumnSpan" or "TableRowSpan")
                continue;
            if (includeLayout && control is TabbedPage && propertyPath == "SelectedIndex")
                continue;
            if (control is NavigationPage or AppShell && propertyPath.StartsWith("NavigationBar", StringComparison.Ordinal)
                && !DesignPageContainers.IsNavigationBarProperty(propertyPath))
            {
                propertyErrors.Add($"{propertyPath}: unsupported navigation header metadata.");
                continue;
            }
            var rootProperty = control.GetType().GetProperty(propertyPath.Split('.')[0], BindingFlags.Instance | BindingFlags.Public);
            if (ignoreUnknownProperties && rootProperty is null)
                continue;
            if (rootProperty is not null && DesignerPagePropertyValidator.HideProperty(control.GetType(), rootProperty)
                && propertyPath != "Text")
                continue;

            if (propertyPath.Contains('.', StringComparison.Ordinal))
            {
                try
                {
                    if (ApplyNestedProperty(control, propertyPath, property.Value, out var error))
                        appliedCount++;
                    else
                        propertyErrors.Add($"{property.Key}: {error}");
                }
                catch (Exception exception)
                {
                    propertyErrors.Add($"{property.Key}: {DesignerPreviewControl.Failure("Read preview property", exception)}");
                }
                continue;
            }

            if (ApplyProperty(control, propertyPath, property.Value, out var propertyError))
                appliedCount++;
            else
                propertyErrors.Add($"{property.Key}: {propertyError}");
        }

        return appliedCount;
    }

    private static bool IsDesignerAuthoredLayoutProperty(string path)
    {
        var root = path.Split('.', 2)[0];

        // The designer surface has already resolved authored bounds into the logical size used
        // by the detached preview control. Reapplying X/Y/Bounds here moves the temporary control
        // inside its isolated bitmap or bypasses the uniform preview+DPI canvas transform.
        return root is
            "Bounds" or
            "Location" or
            "Size" or
            "X" or
            "Y" or
            "Left" or
            "Top" or
            "Right" or
            "Bottom" or
            "Width" or
            "Height" or
            "Dock" or
            "Anchor" or
            "Margin" or
            "MinimumSize" or
            "MaximumSize";
    }

    private static void ApplyDesignTimePreviewState(Control control, DesignControlNode node)
    {
        if (string.IsNullOrWhiteSpace(control.Text) && UsesTextPreview(control))
            control.Text = node.Name;

        if (control is ComboBox comboBox && comboBox.Items.Count == 0)
        {
            var previewText = GetText(node, control.Text);

            if (string.IsNullOrWhiteSpace(previewText))
                previewText = node.Name;

            comboBox.Items.Add(previewText);
            comboBox.SelectedIndex = 0;
        }
        else if (control is ListBox listBox && listBox.Items.Count == 0)
        {
            var previewText = GetText(node, node.Name);

            if (!string.IsNullOrWhiteSpace(previewText))
                listBox.Items.Add(previewText);
        }
        else if (control is ListView listView)
        {
            DesignerVirtualizationPreview.Populate(listView);
        }
        else if (control is CollectionView collectionView)
        {
            DesignerVirtualizationPreview.Populate(collectionView);
        }
        else if (control is CarouselView carouselView)
        {
            DesignerVirtualizationPreview.Populate(carouselView);
        }
    }

    private static bool UsesTextPreview(Control control)
        => control is Button
            or CheckBox
            or ComboBox
            or Label
            or LinkLabel
            or RadioButton
            or TextBox;

    private void LogRuntimeRenderFailure(DesignerSession state, DesignControlNode node, string message)
    {
        var history = previewFailures.GetOrCreateValue(node);
        string signature = DesignerPreviewControl.FailureSignature(message);
        if (history.Render == signature)
            return;

        history.Render = signature;
        state.Log($"Runtime rendering failed for {node.Name} ({node.TypeName}): {message}");
    }

    private void ClearRuntimeRenderFailure(DesignControlNode node)
    {
        if (previewFailures.TryGetValue(node, out var history))
            history.Render = null;
    }

    private void LogRuntimeCleanup(DesignerSession state, DesignControlNode node, string? message)
    {
        if (message is null && !previewFailures.TryGetValue(node, out _))
            return;
        var history = previewFailures.GetOrCreateValue(node);
        string? signature = message is null ? null : DesignerPreviewControl.FailureSignature(message);
        if (history.Cleanup == signature)
            return;

        history.Cleanup = signature;
        if (message is not null)
            state.Log($"Runtime preview cleanup failed for {node.Name} ({node.TypeName}): {message}");
    }

    // At most one current message per phase, for live nodes only. Replacing an instance
    // or dropping a preview projection cannot keep the old document alive through the log.
    private sealed class PreviewFailureLog
    {
        internal string? Render;
        internal string? Property;
        internal string? Cleanup;
    }

    private void LogFrameDiagnostics(DesignerSession state, int width, int height)
    {
        var signature = string.Join(
            "|",
            state.ControlRenderMode,
            width,
            height,
            state.Document.ClassName,
            state.Document.Controls.Count,
            state.EnumerateNodes().Count());

        if (string.Equals(lastFrameDiagnostics, signature, StringComparison.Ordinal))
            return;

        lastFrameDiagnostics = signature;
        state.LogDiagnostic(
            $"Surface frame: mode={state.ControlRenderMode}, viewport={width}x{height}, " +
            $"document={state.Document.ClassName}, rootControls={state.Document.Controls.Count}, totalNodes={state.EnumerateNodes().Count()}.");
    }

    private void LogPlaceholderRenderDiagnostics(DesignerSession state, DesignControlNode node, System.Drawing.Rectangle bounds)
    {
        var signature = $"{node.TypeName}|{bounds.X}|{bounds.Y}|{bounds.Width}|{bounds.Height}";

        if (placeholderRenderDiagnostics.TryGetValue(node, out var previous)
            && string.Equals(previous, signature, StringComparison.Ordinal))
        {
            return;
        }

        placeholderRenderDiagnostics[node] = signature;
        state.LogDiagnostic($"Placeholder rendered {node.Name} ({node.TypeName}) at {bounds.X},{bounds.Y},{bounds.Width}x{bounds.Height}.");
    }

    private void LogRuntimePropertyFailure(DesignerSession state, DesignControlNode node, string message, string? signature = null)
    {
        var history = previewFailures.GetOrCreateValue(node);
        signature ??= DesignerPreviewControl.FailureSignature(message);
        if (history.Property == signature)
            return;

        history.Property = signature;
        state.Log($"Runtime property skipped for {node.Name} ({node.TypeName}): {message}");
    }

    private void LogRuntimeRenderDiagnostics(
        DesignerSession state,
        DesignControlNode node,
        Control control,
        RuntimeControlPaintDiagnostics diagnostics,
        int appliedPropertyCount,
        int skippedPropertyCount)
    {
        var background = DesignerPropertyValueEditor.ToHex(control.CurrentStyle.GetBackgroundColor());
        var foreground = DesignerPropertyValueEditor.ToHex(control.CurrentStyle.GetForegroundColor());
        var signature = string.Join(
            "|",
            control.GetType().FullName,
            diagnostics.Width,
            diagnostics.Height,
            diagnostics.VisibleSampleCount,
            diagnostics.OpaqueSampleCount,
            appliedPropertyCount,
            skippedPropertyCount,
            control.Text,
            background,
            foreground,
            DesignerLayoutProperties.IsVisible(node),
            control.Enabled);

        if (runtimeRenderDiagnostics.TryGetValue(node, out var previous) && previous == signature)
            return;

        runtimeRenderDiagnostics[node] = signature;
        state.Log(
            $"Runtime rendered {node.Name} as {control.GetType().Name}: " +
            $"{diagnostics.Width}x{diagnostics.Height}, visible samples {diagnostics.VisibleSampleCount}/{diagnostics.SampleCount}, " +
            $"opaque {diagnostics.OpaqueSampleCount}, properties applied {appliedPropertyCount}, skipped {skippedPropertyCount}, " +
            $"Text='{control.Text}', BackColor={background}, ForeColor={foreground}.");
    }

    private static string NormalizeRuntimePropertyPath(string path)
        => path.StartsWith("CurrentStyle.", StringComparison.Ordinal)
            ? "Style" + path["CurrentStyle".Length..]
            : path;

    private static bool ApplyNestedProperty(Control control, string path, DesignPropertyValue value, out string? error)
    {
        error = null;
        var parts = path.Split('.', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length < 2)
        {
            error = "Nested property path is empty.";
            return false;
        }

        object? current = control;

        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (current is null)
            {
                error = $"Parent value before '{parts[i]}' is null.";
                return false;
            }

            var property = current.GetType().GetProperty(parts[i], BindingFlags.Instance | BindingFlags.Public);
            if (property is null)
            {
                error = $"Property '{parts[i]}' was not found on {current.GetType().Name}.";
                return false;
            }

            current = property?.GetValue(current);
        }

        if (current is null)
        {
            error = "Nested property parent is null.";
            return false;
        }

        return ApplyProperty(current, parts[^1], value, out error);
    }

    private const string LegacyImagePreviewDiagnostic =
        "ImageLocation is available at runtime only. Select a project asset to preview an image.";

    private static bool ApplyProperty(object target, string name, DesignPropertyValue value, out string? error)
    {
        error = null;
        // The runtime setter starts I/O even on detached controls. Enforce the
        // boundary here so both direct and nested preview assignments are covered.
        if (target is PictureBox && name == nameof(PictureBox.ImageLocation))
        {
            if (value.Kind == DesignPropertyValueKind.Null)
                return true;
            error = LegacyImagePreviewDiagnostic;
            return false;
        }

        var property = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);

        if (property is null || property.SetMethod is null || !property.SetMethod.IsPublic)
        {
            error = property is null
                ? $"Property '{name}' was not found on {target.GetType().Name}."
                : $"Property '{name}' on {target.GetType().Name} is read-only.";
            return false;
        }

        try
        {
            var converted = DesignerPropertyValueEditor.FromDesignPropertyValue(value, property.PropertyType);
            property.SetValue(target, converted);
            return true;
        }
        catch (Exception ex)
        {
            // Designer documents can carry values for properties whose runtime surface is not
            // ready yet. Rendering should stay resilient and fall back to the remaining values.
            error = DesignerPreviewControl.Failure("Apply preview property", ex);
            return false;
        }
    }

    private static void DrawPanel(PaintEventArgs e, System.Drawing.Rectangle bounds)
    {
        e.Canvas.FillRectangle(bounds, new SKColor(238, 238, 238));

        using var paint = new SKPaint
        {
            Color = new SKColor(126, 126, 126),
            IsAntialias = false,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = Math.Max(1, e.LogicalToDeviceUnits(1)),
            PathEffect = SKPathEffect.CreateDash(
                new[] { (float)Math.Max(1, e.LogicalToDeviceUnits(4)), (float)Math.Max(1, e.LogicalToDeviceUnits(3)) },
                0)
        };

        e.Canvas.DrawRect(bounds.ToSKRect(), paint);
    }

    private static void DrawButton(PaintEventArgs e, DesignControlNode node, System.Drawing.Rectangle bounds)
    {
        e.Canvas.FillRectangle(bounds, new SKColor(239, 239, 239));
        e.Canvas.DrawRectangle(bounds, new SKColor(126, 126, 126));
        DrawCenteredText(e, GetText(node, node.Name), bounds, new SKColor(20, 20, 20));
    }

    private static void DrawLabel(PaintEventArgs e, DesignControlNode node, System.Drawing.Rectangle bounds)
    {
        e.Canvas.DrawText(
            GetText(node, node.Name),
            Theme.UIFont,
            e.LogicalToDeviceUnits(Theme.FontSize),
            bounds,
            new SKColor(20, 20, 20),
            ContentAlignment.MiddleLeft,
            maxLines: 1,
            ellipsis: true);
    }

    private static void DrawTextBox(PaintEventArgs e, DesignControlNode node, System.Drawing.Rectangle bounds)
    {
        e.Canvas.FillRectangle(bounds, SKColors.White);
        e.Canvas.DrawRectangle(bounds, new SKColor(122, 122, 122));
        e.Canvas.DrawText(
            GetText(node, string.Empty),
            Theme.UIFont,
            e.LogicalToDeviceUnits(Theme.FontSize),
            new System.Drawing.Rectangle(bounds.Left + e.LogicalToDeviceUnits(4), bounds.Top, Math.Max(1, bounds.Width - e.LogicalToDeviceUnits(8)), bounds.Height),
            new SKColor(20, 20, 20),
            ContentAlignment.MiddleLeft,
            maxLines: 1,
            ellipsis: true);
    }

    private static void DrawUnknown(PaintEventArgs e, DesignControlNode node, System.Drawing.Rectangle bounds)
        => DrawPreviewPlaceholder(e, node.Name, bounds);

    private static void DrawUnavailablePreview(PaintEventArgs e, DesignControlNode node, System.Drawing.Rectangle bounds,
        string reason) => DrawPreviewPlaceholder(e, $"{node.Name} ({reason})", bounds);

    private static void DrawPreviewPlaceholder(PaintEventArgs e, string text, System.Drawing.Rectangle bounds)
    {
        e.Canvas.FillRectangle(bounds, new SKColor(232, 237, 242));
        e.Canvas.DrawRectangle(bounds, new SKColor(121, 133, 148));
        DrawCenteredText(e, text, bounds, new SKColor(32, 38, 46));
    }

    private static void DrawCenteredText(PaintEventArgs e, string text, System.Drawing.Rectangle bounds, SKColor color)
    {
        e.Canvas.DrawText(
            text,
            Theme.UIFont,
            e.LogicalToDeviceUnits(Theme.FontSize),
            bounds,
            color,
            ContentAlignment.MiddleCenter,
            maxLines: 1,
            ellipsis: true);
    }

    private static string GetText(DesignControlNode node, string fallback)
        => node.Properties.TryGetValue("Text", out var value) ? value.GetString() : fallback;

    private static System.Drawing.Rectangle GetChildClipBounds(System.Drawing.Rectangle bounds)
        => bounds;

    private static DesignBounds Offset(DesignBounds bounds, int offsetX, int offsetY)
        => new(
            bounds.X + offsetX,
            bounds.Y + offsetY,
            bounds.Width,
            bounds.Height);

}
