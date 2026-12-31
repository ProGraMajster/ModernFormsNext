using System;
using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Interactive keyless map with two fictional places across the date line.</summary>
public sealed class MapViewPanel : BasePanel
{
    /// <summary>Mounts the map, camera commands and live selection readout.</summary>
    public MapViewPanel()
    {
        var bar = Controls.Add(new Panel { Dock = DockStyle.Top, Height = 94 });
        var map = Controls.Add(new MapView
        {
            Dock = DockStyle.Fill, Provider = new SchematicMapProvider(), AccessibleName = "Island route",
            AccessibleAutomationId = "route", MaximumZoom = 12, Center = new(0, 179), Zoom = 7
        });
        bar.BringToFront();
        map.Markers.Add(new("dock", new(0, 179), "Dock", "Ferry departure", "Dock · 09:00"));
        map.Markers.Add(new("bay", new(0, -179), "Bay", "Ferry arrival", "Bay · 10:30"));
        var status = bar.Controls.Add(new Label { Bounds = new(10, 52, 450, 34), AccessibleAutomationId = "place" });
        map.SelectionChanged += (_, _) => status.AccessibleName = status.Text =
            map.SelectedMarkerId is { } id ? map.Markers[id].Label : "Select a pin or use Page Down";
        map.SelectedMarkerId = "dock";

        void Command(string text, int x, int width, Action run)
        {
            var button = bar.Controls.Add(new Button { Text = text, AccessibleAutomationId = text, Bounds = new(x, 6, width, 40) });
            button.Click += (_, _) => run();
        }
        Command("Fit pins", 10, 100, () => map.FitToMarkers(48));
        Command("Zoom in", 116, 100, () => map.Zoom++);
        Command("Zoom out", 222, 100, () => map.Zoom--);
        Command("Palette", 328, 100, () => map.MapStyle = map.MapStyle == MapStyle.Light ? MapStyle.Dark : MapStyle.Light);
    }
}
