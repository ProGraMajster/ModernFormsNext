using System;
using System.Drawing;
using System.Linq;
using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Reviews a proposal over two simulated pages. No backend operation is performed.</summary>
internal sealed class QuerySelectionPanel : Panel
{
    private readonly QuerySelection selection = new("Inbox", "1", 4);
    private readonly QuerySelectionRow[] page = new QuerySelectionRow[3];
    private int pageIndex;
    private int revision = 1;

    internal Label Scope { get; } = new();
    internal CheckBox Header { get; } = new() { Text = "Select page", ThreeState = true, AutoCheck = false };
    internal CheckBox[] Items { get; } = [new(), new(), new()];
    internal Button TogglePage { get; } = new();
    internal Button All { get; } = new() { Text = "All matching" };
    internal Button Clear { get; } = new() { Text = "Clear" };
    internal Button Filter { get; } = new() { Text = "Change filter" };
    internal Button Review { get; } = new() { Text = "Review only" };
    internal Label Count { get; } = new();
    internal Label Details { get; } = new();
    internal QuerySelectionSnapshot? Proposal { get; private set; }

    internal QuerySelectionPanel()
    {
        AutoScroll = true;
        int top = 6;
        Control[] controls = [Scope, Header, .. Items, TogglePage, All, Clear, Filter, Count, Review, Details];
        foreach (var control in controls)
        {
            control.AutoSize = false;
            control.Bounds = new Rectangle(8, top, 284, 48);
            control.TabIndex = Controls.Count;
            Controls.Add(control);
            top += 52;
        }

        Header.Click += (_, _) => selection.SetPage(selection.Current, page, Header.CheckState != CheckState.Checked);
        for (int i = 0; i < Items.Length; i++)
        {
            int index = i;
            Items[i].AutoCheck = false;
            Items[i].Click += (_, _) => selection.SetPage(selection.Current, [page[index]], !Items[index].Checked);
        }

        TogglePage.Click += (_, _) =>
        {
            pageIndex = 1 - pageIndex;
            DisplayPage();
        };
        All.Click += (_, _) => selection.SelectAllMatching(selection.Current);
        Clear.Click += (_, _) => selection.Clear(selection.Current);
        Filter.Click += (_, _) =>
        {
            pageIndex = 0;
            bool unread = selection.Current.Query == "Inbox";
            selection.Reset(selection.Current, unread ? "Unread" : "Inbox", (++revision).ToString(), unread ? null : 4);
        };
        Review.Click += (_, _) =>
        {
            Proposal = selection.Current;
            string keys = Proposal.Keys.IsEmpty ? "none" : string.Join(",", Proposal.Keys.Order());
            Details.Text = Proposal.AllMatching ? $"Except: {keys}" : $"Only: {keys}";
        };
        selection.Changed += (_, _) =>
        {
            Proposal = null;
            Details.Text = "No review";
            DisplayPage();
        };
        Details.Text = "No review";
        DisplayPage();
    }

    private void DisplayPage()
    {
        var current = selection.Current;
        Scope.Text = $"{current.Query} v{current.Revision} · {pageIndex + 1}/2";
        TogglePage.Text = pageIndex == 0 ? "Next page" : "Previous page";
        for (int i = 0; i < page.Length; i++)
        {
            int id = pageIndex * 3 + i + 1;
            if (current.Query == "Unread")
                id = 2 * id - 1;
            var row = page[i] = new QuerySelectionRow(id.ToString(), id % 3 != 0);
            var item = Items[i];
            item.Text = row.IsEligible ? $"Item {id}" : $"Locked {id}";
            item.AccessibleName = item.Text;
            item.Enabled = row.IsEligible;
            item.Checked = selection.IsSelected(current, row);
        }

        var projection = selection.ProjectPage(current, page);
        Header.Enabled = projection.EligibleCount > 0;
        Header.CheckState = projection.State;
        Header.AccessibleName = $"Select page, {projection.SelectedCount} of {projection.EligibleCount} eligible";
        string total = current.EligibleTotal?.ToString() ?? "?";
        Count.Text = current.SelectedCount is long count ? $"Selected {count} / {total}" : $"All except {current.Keys.Count} / ?";
    }
}
