using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Two independent selectors sharing the same local projection of synthetic work orders.</summary>
public sealed class LiveCollectionViewPanel : BasePanel
{
    private readonly ObservableCollection<Order> orders = new(Enumerable.Range(1, 12).Select(i => new Order(i, i)));
    private readonly LiveCollectionView<Order, int> projection;
    internal readonly CollectionView List;
    internal readonly CarouselView Pages;

    /// <summary>Starts in source order, without a filter. Only priority changes trigger live refreshes.</summary>
    public LiveCollectionViewPanel()
    {
        projection = new(orders, order => order.Number, [nameof(Order.Priority)]);
        List = Controls.Add(new CollectionView
        {
            Dock = DockStyle.Fill, ItemsSource = projection, SelectedIndex = 0, ItemSize = new(240, 48),
            AccessibleAutomationId = "orders.list", AccessibleName = "Work orders"
        });
        Pages = Controls.Add(new CarouselView
        {
            Dock = DockStyle.Bottom, Height = 80, ItemsSource = projection,
            AccessibleAutomationId = "orders.pages", AccessibleName = "Browse the same work orders"
        });
        var tools = Controls.Add(new Panel { Dock = DockStyle.Top, Height = 108 });
        tools.BringToFront();
        Pages.BringToFront();

        void Add(int column, int row, string id, string title, Action action)
        {
            var button = tools.Controls.Add(new Button
            {
                Bounds = new(6 + column * 122, 4 + row * 52, 118, 48), Text = title,
                AccessibleName = title, AccessibleAutomationId = "orders." + id
            });
            button.Click += (_, _) =>
            {
                action();
                if (List.SelectedIndex >= 0) List.ScrollToItem(List.SelectedIndex);
            };
        }

        Add(0, 0, "sort", "High first", () => projection.SetSort(LiveSort<Order>.By(x => x.Priority, descending: true)));
        Add(1, 0, "clear", "Clear sort", () => projection.SetSort());
        Add(2, 0, "filter", "Odd / all", () => projection.Filter = projection.Filter is null ? x => x.Number % 2 == 1 : null);
        Add(0, 1, "raise", "Raise list", () =>
        {
            if (List.SelectedItem is Order selected) selected.Raise();
        });
        Add(1, 1, "batch", "Raise all", () =>
        {
            using var batch = projection.DeferRefresh();
            foreach (var order in orders)
            {
                using var change = projection.DeferRefresh();
                order.Raise();
            }
        });
        Add(2, 1, "match", "Match list", () => Pages.SelectedIndex = List.SelectedIndex);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        try { base.Dispose(disposing); }
        finally { if (disposing) projection.Dispose(); }
    }

    private sealed class Order(int number, int priority) : INotifyPropertyChanged
    {
        internal int Number { get; } = number;
        internal int Priority { get; private set; } = priority;
        public event PropertyChangedEventHandler? PropertyChanged;
        internal void Raise()
        {
            Priority += 20;
            PropertyChanged?.Invoke(this, new(nameof(Priority)));
        }
        public override string ToString() => $"Order {Number} • priority {Priority}";
    }
}
