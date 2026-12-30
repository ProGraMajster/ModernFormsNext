using ModernFormsNext.Documents;

namespace ModernFormsNext;

public sealed partial class RecordComparisonView
{
    private DetailPanel? details;

    private bool OpenDetails(int index, RecordComparisonRow row)
    {
        if (details is not null || !Included(row)) return false;
        var panel = new DetailPanel(this, index, row) { Dock = DockStyle.Fill };
        details = panel;
        // Hiding the list, attaching a child and moving focus can all run application code.
        // A reset during any of them retires this exact panel before a newer one can appear.
        Controls.Add(panel);
        if (!IsCurrent()) return false;
        list.Visible = false;
        if (!IsCurrent()) return false;
        panel.Viewer.Select();
        return IsCurrent();

        bool IsCurrent() => !IsDisposed && !Disposing && ReferenceEquals(details, panel);
    }

    private void CloseDetails(bool restoreFocus)
    {
        if (details is not { } retired) return;
        details = null;
        long version = revision;
        int index = retired.Index;
        try { Controls.Remove(retired); }
        finally { retired.Dispose(); }
        if (IsDisposed || Disposing || details is not null) return;
        list.Visible = true;
        if (!restoreFocus || !Current(version) || details is not null) return;
        list.ScrollToItem(index);
        if (Current(version) && details is null) list.GetItemContainer(index)?.Select();
    }

    // Only the requested field gets a document. No Markdown, URL or image interpretation
    // occurs, and the app's strings are retained verbatim in plain inline nodes.
    private sealed class DetailPanel : Panel
    {
        private readonly RecordComparisonView review;
        internal Panel Toolbar { get; }
        internal int Index { get; }
        internal DocumentViewer Viewer { get; }

        internal DetailPanel(RecordComparisonView review, int index, RecordComparisonRow row)
        {
            this.review = review;
            Index = index;
            var labels = review.labels;
            string before = $"{labels.Before}: {labels.FullValue(row.Before)}";
            string after = $"{labels.After}: {labels.FullValue(row.After)}";
            Viewer = Controls.Add(new DocumentViewer
            {
                Dock = DockStyle.Fill,
                AccessibleName = $"{row.Label}\n{labels.Status(row.Kind)}\n{before}\n{after}",
                Document = new Document([
                    Paragraph(row.Label), Paragraph(labels.Status(row.Kind)), Paragraph(before), Paragraph(after)
                ])
            });
            Viewer.Style.ParentStyle = review.Style;
            Viewer.KeyDown += HandleKey;
            Toolbar = Controls.Add(new Panel { Dock = DockStyle.Top, Height = review.target });
            AddButton(labels.Back, labels.Back, DockStyle.Fill, Keys.Escape);
            AddButton("↑", labels.PreviousPage, DockStyle.Left, Keys.PageUp);
            AddButton("↓", labels.NextPage, DockStyle.Right, Keys.PageDown);

            static ParagraphBlock Paragraph(string text) => new([new TextInline(text)]);

            void AddButton(string text, string name, DockStyle dock, Keys key)
            {
                var button = Toolbar.Controls.Add(new Button
                {
                    Text = text, AccessibleName = name, Dock = dock, Width = 60, AutoEllipsis = true
                });
                button.Click += (_, _) => Navigate(key);
                button.KeyDown += HandleKey;
            }
        }

        private void HandleKey(object? sender, KeyEventArgs e)
        {
            if (!e.Handled && !e.Control && !e.Alt && !e.Shift)
                e.Handled = Navigate(e.KeyCode);
        }

        private bool Navigate(Keys key)
        {
            if (!ReferenceEquals(review.details, this) || IsDisposed || Disposing) return false;
            if (key == Keys.Escape)
            {
                review.CloseDetails(true);
                return true;
            }
            if (key is not (Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Up or Keys.Down))
                return false;

            // A key can arrive before first paint. Use the viewer's canonical layout and
            // overlap pages by one line so neither side of a page boundary is skipped.
            Viewer.GetDocumentLayout();
            if (!ReferenceEquals(review.details, this) || IsDisposed || Disposing) return false;
            var scroll = Viewer.VerticalScrollBar;
            int line = Math.Max(1, Viewer.LogicalToDeviceUnits(review.line));
            int page = Math.Max(1, Viewer.PaddedClientRectangle.Height - line);
            long value = key switch
            {
                Keys.Home => 0,
                Keys.End => scroll.Maximum,
                Keys.PageUp => scroll.Value - page,
                Keys.PageDown => (long)scroll.Value + page,
                Keys.Up => scroll.Value - line,
                _ => (long)scroll.Value + line
            };
            scroll.Value = (int)Math.Clamp(value, 0, scroll.Maximum);
            return true;
        }
    }
}
