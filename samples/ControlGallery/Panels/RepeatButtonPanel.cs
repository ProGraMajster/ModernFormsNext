using ModernFormsNext;
using Rectangle = System.Drawing.Rectangle;

namespace ControlGallery.Panels;

/// <summary>Shows a shared zoom command with independent lower and upper limits.</summary>
internal sealed class RepeatButtonPanel : Panel
{
    private readonly DelegateCommand zoom;
    private readonly Label preview;
    private int percent = 100;

    internal RepeatButtonPanel()
    {
        AutoScroll = true;
        Controls.Add(new Label
        {
            Text = "Hold either button or focus it and hold Space.",
            Bounds = new Rectangle(24, 20, 560, 56)
        });
        preview = Controls.Add(new Label
        {
            Bounds = new Rectangle(24, 164, 360, 140),
            TextAlign = ContentAlignment.MiddleCenter
        });
        zoom = new DelegateCommand(ChangeZoom,
            step => step is int delta && percent + delta is >= 50 and <= 200);
        AddButton("Zoom out", 24, -10);
        AddButton("Zoom in", 212, 10);
        UpdatePreview();
    }

    private void AddButton(string text, int left, int step)
    {
        Controls.Add(new RepeatButton
        {
            Text = text,
            Bounds = new Rectangle(left, 88, 172, 56),
            InitialDelay = 400,
            RepeatInterval = 180,
            Acceleration = 20,
            MinimumInterval = 60,
            CommandParameter = step,
            Command = zoom
        });
    }

    private void ChangeZoom(object? step)
    {
        percent += (int)step!;
        UpdatePreview();
        zoom.RaiseCanExecuteChanged();
    }

    private void UpdatePreview()
    {
        preview.Style.FontSize = 32 * percent / 100;
        preview.Text = $"{percent}%";
    }
}
