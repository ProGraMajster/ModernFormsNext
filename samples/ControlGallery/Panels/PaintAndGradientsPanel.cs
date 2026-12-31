using System;
using System.Numerics;
using ModernFormsNext;
using ModernFormsNext.Drawing;
using Color = System.Drawing.Color;
using PointF = System.Drawing.PointF;

namespace ControlGallery.Panels;

/// <summary>
/// Provides a manual visual test surface for solid, gradient, transformed, and resource-backed brushes.
/// </summary>
public sealed class PaintAndGradientsPanel : Panel
{
    private static readonly ResourceProperty<Control, Brush?> BackgroundResource = new(
        nameof(Control.BackgroundBrush), static control => control.BackgroundBrush,
        static (control, value) => control.BackgroundBrush = value);
    private const string DynamicBrushKey = "ControlGallery.Paint.Dynamic";
    private readonly LinearGradientBrush dynamicBrush;
    private readonly Panel dynamicCard;
    private bool alternateState;

    /// <summary>
    /// Initializes a new instance of the <see cref="PaintAndGradientsPanel"/> class.
    /// </summary>
    public PaintAndGradientsPanel()
    {
        AutoScroll = true;

        Controls.Add(new Label
        {
            Left = 24,
            Top = 18,
            Width = 720,
            Height = 30,
            Text = "Paint and gradients",
            Font = new Font("Segoe UI", 16)
        });
        Controls.Add(new Label
        {
            Left = 24,
            Top = 52,
            Width = 760,
            Height = 42,
            Multiline = true,
            Text = "Relative coordinates follow each control's bounds. The bottom card uses a dynamic resource; mutate or replace it without reassigning BackgroundBrush."
        });

        AddCard(24, 108, "Solid + opacity", new SolidColorBrush(Color.CornflowerBlue) { Opacity = 0.72f });
        AddCard(280, 108, "Linear / Reflect", CreateLinearGradient(GradientSpreadMode.Reflect));
        AddCard(536, 108, "Radial + focal origin", CreateRadialGradient());
        AddCard(24, 248, "Sweep", CreateSweepGradient());
        AddCard(280, 248, "Transform", CreateTransformedGradient());

        dynamicBrush = CreateDynamicGradient();
        Resources[DynamicBrushKey] = dynamicBrush;
        dynamicCard = AddCard(536, 248, "Dynamic resource", brush: null);
        dynamicCard.SetResourceReference(BackgroundResource, DynamicBrushKey);

        var mutateButton = Controls.Add(new Button
        {
            Left = 536,
            Top = 390,
            Width = 118,
            Height = 32,
            Text = "Mutate stops"
        });
        mutateButton.Click += (_, _) => MutateDynamicBrush();

        var replaceButton = Controls.Add(new Button
        {
            Left = 662,
            Top = 390,
            Width = 118,
            Height = 32,
            Text = "Replace resource"
        });
        replaceButton.Click += (_, _) => ReplaceDynamicResource();

        Controls.Add(new Label
        {
            Left = 24,
            Top = 446,
            Width = 756,
            Height = 72,
            Multiline = true,
            Text = "Manual checks: resize the gallery, verify smooth gradients and stable relative geometry, then use both buttons. Changes should repaint immediately without flashes, stale shaders, or a second DPI scale."
        });

        AddEllipseEditor();
    }

    private void AddEllipseEditor()
    {
        var glow = CreateRadialGradient();
        var shape = Controls.Add(new Ellipse
        {
            Bounds = new(24, 532, 380, 180), Fill = glow, AccessibleName = "Radial gradient preview"
        });
        var mode = Controls.Add(new ComboBox
        {
            Bounds = new(432, 526, 330, 34), AccessibleName = "Gradient mapping"
        });
        mode.Items.AddRange(new object[] { "Relative to bounds (%)", "Absolute (logical units)" });
        mode.SelectedIndex = 0;

        TrackBar Slider(string caption, int top, int value, int maximum)
        {
            var label = Controls.Add(new Label { Bounds = new(432, top, 136, 36) });
            var slider = Controls.Add(new TrackBar
            {
                Bounds = new(570, top, 200, 40), AccessibleName = caption,
                Maximum = maximum, Value = value, TickStyle = TickStyle.None
            });
            label.Text = $"{caption} {value}";
            slider.ValueChanged += (_, _) => label.Text = $"{caption} {slider.Value}";
            return slider;
        }

        var x = Slider("Radius X", 574, 50, 200);
        var y = Slider("Radius Y", 622, 40, 150);
        var width = Slider("Width", 670, 380, 380);
        width.Minimum = 180;
        void UpdateGlow()
        {
            bool absolute = mode.SelectedIndex == 1;
            glow.CenterPoint = absolute ? new PointF(140, 90) : new PointF(.5f, .5f);
            glow.GradientOrigin = absolute ? new PointF(120, 80) : new PointF(.4f, .4f);
            if (absolute)
                glow.SetRadii(x.Value, y.Value, RadialGradientMappingMode.Absolute);
            else
                glow.SetRadii(x.Value / 100f, y.Value / 100f);
        }

        width.ValueChanged += (_, _) => shape.Width = width.Value;
        x.ValueChanged += (_, _) => UpdateGlow();
        y.ValueChanged += (_, _) => UpdateGlow();
        mode.SelectedIndexChanged += (_, _) => UpdateGlow();
        UpdateGlow();
    }

    private Panel AddCard(int left, int top, string caption, ModernFormsNext.Drawing.Brush? brush)
    {
        var card = Controls.Add(new Panel
        {
            Left = left,
            Top = top,
            Width = 232,
            Height = 112,
            BackgroundBrush = brush
        });
        card.Style.Border.Width = 1;
        card.Style.Border.Color = Theme.BorderMidColor;
        card.Controls.Add(new Label
        {
            Left = 10,
            Top = 76,
            Width = 210,
            Height = 25,
            Text = caption,
            BackColor = new SkiaSharp.SKColor(255, 255, 255, 210)
        });
        return card;
    }

    private static LinearGradientBrush CreateLinearGradient(GradientSpreadMode spreadMode)
    {
        var brush = new LinearGradientBrush
        {
            Start = new PointF(0f, 0f),
            End = new PointF(0.38f, 0f),
            SpreadMode = spreadMode
        };
        brush.GradientStops.AddRange([
            new GradientStop(Color.FromArgb(255, 22, 93, 173), 0f),
            new GradientStop(Color.FromArgb(255, 91, 219, 195), 0.55f),
            new GradientStop(Color.FromArgb(255, 248, 194, 74), 1f)
        ]);
        return brush;
    }

    private static RadialGradientBrush CreateRadialGradient()
    {
        var brush = new RadialGradientBrush
        {
            CenterPoint = new PointF(0.55f, 0.52f),
            GradientOrigin = new PointF(0.28f, 0.28f),
            Radius = 0.72f
        };
        brush.GradientStops.AddRange([
            new GradientStop(Color.White, 0f),
            new GradientStop(Color.DeepSkyBlue, 0.42f),
            new GradientStop(Color.MidnightBlue, 1f)
        ]);
        return brush;
    }

    private static SweepGradientBrush CreateSweepGradient()
    {
        var brush = new SweepGradientBrush
        {
            CenterPoint = new PointF(0.5f, 0.5f),
            StartAngle = -45f,
            EndAngle = 315f
        };
        brush.GradientStops.AddRange([
            new GradientStop(Color.Crimson, 0f),
            new GradientStop(Color.Gold, 0.25f),
            new GradientStop(Color.MediumSeaGreen, 0.5f),
            new GradientStop(Color.RoyalBlue, 0.75f),
            new GradientStop(Color.Crimson, 1f)
        ]);
        return brush;
    }

    private static LinearGradientBrush CreateTransformedGradient()
    {
        var brush = CreateLinearGradient(GradientSpreadMode.Repeat);
        brush.End = new PointF(0.3f, 0f);
        brush.Transform = Matrix3x2.CreateRotation(0.22f, new Vector2(116f, 56f));
        return brush;
    }

    private static LinearGradientBrush CreateDynamicGradient()
    {
        var brush = new LinearGradientBrush { Start = new PointF(0f, 0f), End = new PointF(1f, 1f) };
        brush.GradientStops.AddRange([
            new GradientStop(Color.MediumPurple, 0f),
            new GradientStop(Color.HotPink, 0.5f),
            new GradientStop(Color.Orange, 1f)
        ]);
        return brush;
    }

    private void MutateDynamicBrush()
    {
        alternateState = !alternateState;
        dynamicBrush.GradientStops[0].PaintColor = alternateState ? Color.Teal : Color.MediumPurple;
        dynamicBrush.GradientStops[1].Offset = alternateState ? 0.72f : 0.5f;
        dynamicBrush.Opacity = alternateState ? 0.68f : 1f;
    }

    private void ReplaceDynamicResource()
    {
        alternateState = !alternateState;
        Resources[DynamicBrushKey] = alternateState
            ? CreateRadialGradient()
            : CreateDynamicGradient();
    }
}
