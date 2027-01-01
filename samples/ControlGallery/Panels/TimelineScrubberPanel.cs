using System;
using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Shows an application-owned mock clock and an editable timeline.</summary>
public sealed class TimelineScrubberPanel : BasePanel
{
    private readonly ModernFormsNext.Timer clock = new() { Interval = 100 };
    private readonly Label status;
    private readonly TimelineScrubber ruler;
    private int seeks;
    private bool playing, dragging, retired;

    /// <summary>Creates a two-minute mock recording without loading media.</summary>
    public TimelineScrubberPanel()
    {
        ruler = Controls.Add(new TimelineScrubber
        {
            Bounds = new(12, 12, 400, 104), AccessibleName = "Mock recording", AccessibleAutomationId = "timeline.seek",
            Maximum = TimeSpan.FromMinutes(2), SelectionEnabled = true, SnapToMarkers = true,
            Markers = [new("opening", TimeSpan.FromSeconds(15), "Opening"),
                new("cut", TimeSpan.FromSeconds(45), "Cut"), new("note", TimeSpan.FromSeconds(45), "Note"),
                new("credits", TimeSpan.FromSeconds(110), "Credits")]
        });
        ruler.SetSelection(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(80));
        var play = Controls.Add(new Button { Bounds = new(12, 128, 118, 36), Text = "Play / pause" });
        var grid = Controls.Add(new Button { Bounds = new(140, 128, 130, 36), Text = "Toggle 1s grid" });
        var reset = Controls.Add(new Button { Bounds = new(280, 128, 132, 36), Text = "Full view" });
        status = Controls.Add(new Label { Bounds = new(12, 172, 420, 96), Multiline = true });
        Controls.Add(new Label { Bounds = new(12, 276, 440, 140), Multiline = true,
            Text = "Drag above the track to seek. Drag the two lower handles to trim.\nCtrl+arrows: chapters (two at 45s). F6: change handle.\nWheel or pinch: zoom. Shift+arrows: pan. Escape: cancel." });
        play.Click += (_, _) => { playing = !playing; clock.Enabled = playing; };
        grid.Click += (_, _) => { ruler.SnapInterval = ruler.SnapInterval == TimeSpan.Zero ? TimeSpan.FromSeconds(1) : TimeSpan.Zero; ShowTime(); };
        reset.Click += (_, _) => ruler.SetViewport(ruler.Minimum, ruler.Maximum);
        ruler.DragStarted += (_, _) => dragging = true;
        ruler.DragEnded += (_, _) => { dragging = false; ShowTime(); };
        ruler.PositionChanging += (_, e) => status.Text = $"Preview {e.Time:c}";
        ruler.SeekRequested += (_, _) => { seeks++; ShowTime(); };
        ruler.SelectionChanged += (_, _) => ShowTime();
        clock.Tick += (_, _) => Advance();
        ShowTime();
    }

    internal void Advance()
    {
        if (dragging || retired) return;
        ruler.Position = ruler.Position >= ruler.SelectionEnd || ruler.Position < ruler.SelectionStart
            ? ruler.SelectionStart : TimeSpan.FromTicks(Math.Min(ruler.SelectionEnd.Ticks, ruler.Position.Ticks + TimeSpan.TicksPerMillisecond * 100));
        ShowTime();
    }

    private void ShowTime() => status.Text = $"Position {ruler.Position:c}  ·  Seeks {seeks}\n" +
        $"Loop {ruler.SelectionStart:c} – {ruler.SelectionEnd:c}\nGrid {ruler.SnapInterval:c}  {ruler.SelectedMarker?.Label}";

    /// <inheritdoc/>
    public override void UnloadPanel()
    {
        playing = false;
        clock.Stop();
        base.UnloadPanel();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) { retired = true; clock.Dispose(); }
        base.Dispose(disposing);
    }
}
