using System;
using System.Linq;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Renderers;
using SkiaSharp;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a tabbed container control that manages a collection of <see cref="TabPage"/> instances.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The <see cref="TabControl"/> provides a user interface for organizing content into multiple tabs,
    /// allowing only one tab page to be visible at a time.
    /// </para>
    /// <para>
    /// Internally, it uses a <see cref="TabStrip"/> control to render and manage tab headers.
    /// </para>
    /// <para>
    /// Headers use this control's effective font, line height and letter spacing, including
    /// inherited styles. Changing <see cref="Control.Font"/> or live typography metrics on the
    /// UI thread remeasures header height and page layout, then repaints. Direct style edits
    /// require the normal explicit PerformLayout and Invalidate calls. Selected captions add
    /// bold emphasis while retaining the other font flags. Fonts are borrowed, not disposed.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// var tabControl = new TabControl();
    /// tabControl.AddTab("Home");
    /// tabControl.AddClosableTab("Editor");
    /// tabControl.AddPinnedTab("Settings");
    /// </code>
    /// </example>
    public class TabControl : Control
    {
        private readonly TabStrip tab_strip;
        private TabPage? selectedPage;

        /// <summary>
        /// Initializes a new instance of the <see cref="TabControl"/> class.
        /// </summary>
        /// <remarks>
        /// This constructor initializes the internal <see cref="TabStrip"/> and connects
        /// event handlers for tab selection and closing.
        /// </remarks>
        public TabControl()
        {
            tab_strip = Controls.AddImplicitControl(new TabStrip
            {
                Dock = DockStyle.Top,
                TypographyOwner = this
            });

            tab_strip.SelectedTabChanged += TabStrip_SelectedTabChanged;
            tab_strip.TabCloseButtonClicked += TabStrip_TabCloseButtonClicked;

            TabPages = new TabPageCollection(this, tab_strip);
        }

        private void TabStrip_TabCloseButtonClicked(object? sender, TabStripItemEventArgs e)
        {
            var page = TabPages.FirstOrDefault(x => ReferenceEquals(x.TabStripItem, e.Item));
            if (page != null)
                CloseTab(page);
        }

        /// <inheritdoc/>
        protected override void OnFontChanged(EventArgs e)
        {
            tab_strip?.RefreshHeaderTypography();
            base.OnFontChanged(e);
        }

        /// <inheritdoc/>
        protected override void OnLayout(LayoutEventArgs e)
        {
            // Direct style edits follow the normal explicit PerformLayout/Invalidate convention.
            // Refresh before docking pages so their content starts below the new header height.
            tab_strip?.RefreshHeaderTypography();
            base.OnLayout(e);
        }

        internal override void OnPresentationContentMetricsChanged()
        {
            base.OnPresentationContentMetricsChanged();
            tab_strip?.RefreshHeaderTypography();
        }

        /// <summary>
        /// Gets or sets the background color of tabs.
        /// </summary>
        public SKColor? TabBackgroundColor
        {
            get => tab_strip.TabBackgroundColor;
            set => tab_strip.TabBackgroundColor = value;
        }

        /// <summary>
        /// Gets or sets the background color of the selected tab.
        /// </summary>
        public SKColor? SelectedTabBackgroundColor
        {
            get => tab_strip.SelectedTabBackgroundColor;
            set => tab_strip.SelectedTabBackgroundColor = value;
        }

        /// <summary>
        /// Gets or sets the background color of the hovered tab.
        /// </summary>
        public SKColor? HoveredTabBackgroundColor
        {
            get => tab_strip.HoveredTabBackgroundColor;
            set => tab_strip.HoveredTabBackgroundColor = value;
        }

        /// <summary>
        /// Gets or sets the background color of the tab strip area.
        /// </summary>
        public SKColor? TabStripBackgroundColor
        {
            get => tab_strip.TabStripBackgroundColor;
            set => tab_strip.TabStripBackgroundColor = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether close buttons are visible on tabs.
        /// </summary>
        public bool ShowCloseButtons
        {
            get => tab_strip.ShowCloseButtons;
            set => tab_strip.ShowCloseButtons = value;
        }

        /// <summary>
        /// Gets or sets the corner radius of tabs.
        /// </summary>
        public int TabCornerRadius
        {
            get => tab_strip.TabCornerRadius;
            set => tab_strip.TabCornerRadius = value;
        }

        /// <summary>
        /// Gets or sets the spacing between tabs.
        /// </summary>
        public int TabSpacing
        {
            get => tab_strip.TabSpacing;
            set => tab_strip.TabSpacing = value;
        }

        /// <summary>
        /// Gets or sets the minimum width of a tab.
        /// </summary>
        public int TabMinWidth
        {
            get => tab_strip.TabMinWidth;
            set => tab_strip.TabMinWidth = value;
        }

        /// <summary>
        /// Gets or sets the maximum width of a tab.
        /// </summary>
        public int TabMaxWidth
        {
            get => tab_strip.TabMaxWidth;
            set => tab_strip.TabMaxWidth = value;
        }

        /// <summary>
        /// Occurs when a tab is about to be closed.
        /// </summary>
        public event EventHandler<TabPageCancelEventArgs>? TabClosing;

        /// <summary>
        /// Occurs after a tab has been closed.
        /// </summary>
        public event EventHandler<TabPageEventArgs>? TabClosed;

        /// <summary>
        /// Attempts to close the specified tab.
        /// </summary>
        /// <param name="page">The tab page to close.</param>
        /// <returns>
        /// <see langword="true"/> if the tab was successfully closed; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Call on the UI thread. A pinned, non-closable or foreign page returns false.
        /// <see cref="TabClosing"/> can cancel removal. <see cref="TabClosed"/> follows
        /// successful removal and any selection notification. If a closing handler removes
        /// the page itself, this call returns false and does not raise a second notification.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="page"/> is null.</exception>
        public bool CloseTab(TabPage page)
        {
            if (page is null)
                throw new ArgumentNullException(nameof(page));

            if (!TabPages.Contains(page))
                return false;

            if (page.Pinned || !page.Closable)
                return false;

            var closingArgs = new TabPageCancelEventArgs(page);
            TabClosing?.Invoke(this, closingArgs);

            if (closingArgs.Cancel || !TabPages.Remove(page))
                return false;

            TabClosed?.Invoke(this, new TabPageEventArgs(page));
            return true;
        }

        /// <summary>
        /// Creates and adds a new tab.
        /// </summary>
        /// <param name="text">The page caption.</param>
        /// <param name="select">Select the page if still attached. The first page is always selected on insertion.</param>
        /// <returns>The newly created page.</returns>
        public TabPage AddTab(string text, bool select = true)
        {
            var page = new TabPage(text);
            return AppendPage(page, select);
        }

        /// <summary>
        /// Creates and adds a new closable tab.
        /// </summary>
        /// <param name="text">The page caption.</param>
        /// <param name="select">Select the page if still attached. The first page is always selected on insertion.</param>
        /// <returns>The newly created page.</returns>
        public TabPage AddClosableTab(string text, bool select = true)
        {
            var page = new TabPage(text)
            {
                Closable = true
            };

            return AppendPage(page, select);
        }

        /// <summary>
        /// Creates and adds a new pinned (non-closable) tab.
        /// </summary>
        /// <param name="text">The page caption.</param>
        /// <param name="select">Select the page if still attached. The first page is always selected on insertion.</param>
        /// <returns>The newly created page.</returns>
        public TabPage AddPinnedTab(string text, bool select = true)
        {
            var page = new TabPage(text)
            {
                Pinned = true,
                Closable = false
            };

            return AppendPage(page, select);
        }

        private TabPage AppendPage(TabPage page, bool select)
        {
            // The first insertion already selects the page. Honor any newer choice
            // made by that notification, including removal of the new page.
            bool selectAfterInsert = select && TabPages.Count != 0;
            TabPages.Add(page);
            if (selectAfterInsert && TabPages.Contains(page))
                SelectedTabPage = page;
            return page;
        }

        /// <summary>
        /// Requests closing eligible pages in reverse order, excluding the specified page
        /// and pages added during callbacks.
        /// </summary>
        /// <param name="page">The tab to keep open.</param>
        public void CloseAllTabsExcept(TabPage page)
        {
            // A closing handler can clear or reorder the remaining pages.
            foreach (var current in TabPages.Reverse().ToArray())
            {
                if (!ReferenceEquals(current, page) && !current.Pinned && current.Closable)
                    CloseTab(current);
            }
        }

        /// <summary>
        /// Gets the initially empty collection. See <see cref="TabPageCollection"/> for mutation rules.
        /// </summary>
        public TabPageCollection TabPages { get; }

        private TabPage? GetPageFromTab(TabStripItem? item)
            => TabPages.FirstOrDefault(p => p.TabStripItem == item);

        /// <summary>
        /// Raises the <see cref="SelectedIndexChanged"/> event.
        /// </summary>
        /// <param name="e">The event data. Selection and visibility have already been updated.</param>
        protected virtual void OnSelectedIndexChanged(EventArgs e)
        {
            SelectedIndexChanged?.Invoke(this, e);
            NotifyAccessibilityClients(AccessibleEvents.Selection);
            NotifyAccessibilityClients(AccessibleEvents.ValueChange);
        }

        /// <inheritdoc/>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            RenderManager.Render(this, e);
        }

        /// <summary>
        /// Gets or sets the index of the currently selected tab.
        /// </summary>
        /// <value>
        /// The selected tab index, or -1 if no tab is selected.
        /// </value>
        /// <exception cref="ArgumentOutOfRangeException">The index is below -1 or at least the page count.</exception>
        public int SelectedIndex
        {
            get => tab_strip.SelectedIndex;
            set => tab_strip.SelectedIndex = value;
        }

        /// <summary>
        /// Occurs once when the selected page changes identity, including replacement at the
        /// same index or clearing the selection. Index shifts alone are silent.
        /// </summary>
        public event EventHandler? SelectedIndexChanged;

        /// <summary>
        /// Gets or sets the currently selected tab page.
        /// </summary>
        /// <value>The active page, or null to read or request no selection.</value>
        /// <exception cref="ArgumentException">
        /// Thrown when the specified tab page is not part of this control.
        /// </exception>
        public TabPage? SelectedTabPage
        {
            get => GetPageFromTab(tab_strip.SelectedTab);
            set
            {
                if (value is null)
                {
                    tab_strip.SelectedTab = null;
                    return;
                }

                var index = TabPages.IndexOf(value);

                if (index == -1)
                    throw new ArgumentException("TabPage is not part of this TabControl");

                tab_strip.SelectedIndex = index;
            }
        }

        /// <summary>
        /// Handles changes in the selected tab within the internal <see cref="TabStrip"/>.
        /// </summary>
        private void TabStrip_SelectedTabChanged(object? sender, EventArgs e)
        {
            if (!TabPages.IsEditing)
                SynchronizeSelection();
        }

        internal void SynchronizeSelection()
        {
            // Effective visibility is false for every page when an ancestor is hidden.
            // Remember identity independently, including when the old child has been removed.
            var previous = selectedPage;
            var current = SelectedTabPage;
            if (ReferenceEquals(previous, current))
            {
                // A ControlRemoved handler may already have reinserted the same page.
                if (current != null)
                    current.Visible = true;
                return;
            }

            selectedPage = current;
            if (previous?.Parent == this)
                previous.Visible = false;

            // VisibleChanged can synchronously select or remove another page.
            if (current != null && ReferenceEquals(selectedPage, current))
                current.Visible = true;
            if (ReferenceEquals(selectedPage, current))
                OnSelectedIndexChanged(EventArgs.Empty);
        }
    }
}
