using ModernFormsNext;
using System.Drawing;
using Alignment = ModernFormsNext.ContentAlignment;

namespace ControlGallery.Panels;

internal sealed class DecorationsPanel : BasePanel
{
    internal DecorationsPanel()
    {
        Controls.Add(new Label { Text = "Account alias", Bounds = new Rectangle(20, 16, 300, 28) });
        var field = Controls.Add(new TextBox {
            Bounds = new Rectangle(20, 50, 320, 56), AccessibleName = "Account alias",
            AccessibleAutomationId = "alias", Text = "guest"
        });
        // A passive default remains transparent to caret placement.
        var marker = new Label {
            Text = "*", Size = new Size(20, 24), AccessibleAutomationId = "alias.marker",
            TextAlign = Alignment.MiddleCenter
        };
        field.Adorners.Attach("required", marker);
        var details = new Label {
            Size = new Size(228, 44), Text = "Use letters and numbers", Visible = false,
            TextAlign = Alignment.MiddleCenter, BackColor = Theme.ControlHighlightLowColor
        };
        field.Adorners.Attach("details", details, Alignment.MiddleLeft, new Point(4, 0));
        var help = new Button {
            Text = "?", Size = new Size(44, 40), AccessibleName = "Show alias help",
            AccessibleDescription = "Use letters and numbers", AccessibleAutomationId = "alias.help"
        };
        field.Adorners.Attach("help", help, offset: new Point(-24, 0), zIndex: 1,
            interactive: true, reserve: new Padding(0, 0, 72, 0));
        // The navigation tree consumes 250 logical units even on a narrow high-DPI client.
        // Keep the help target and its expanded text inside the remaining panel.
        void FitField()
        {
            field.Width = System.Math.Clamp(Width - 40, 120, 320);
            details.Width = field.Width - 92;
        }
        SizeChanged += (_, _) => FitField();
        FitField();
        help.Click += (_, _) =>
        {
            details.Visible = !details.Visible;
            help.AccessibleName = details.Visible ? "Hide alias help" : "Show alias help";
            if (!details.Visible) field.Select();
        };
        var reset = Controls.Add(new Button { Text = "Reset", Bounds = new Rectangle(20, 124, 112, 36) });
        reset.Click += (_, _) =>
        {
            details.Visible = false;
            help.AccessibleName = "Show alias help";
            field.Text = "guest";
            field.Select();
        };
    }
}
