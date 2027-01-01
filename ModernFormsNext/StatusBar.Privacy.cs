using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public partial class StatusBar
{
    // The popup is in another window. Check the actual bar ancestry, including custom
    // accessibility peers, instead of assuming its independent popup root is sufficient.
    private bool readingPrivacy;
    internal bool CanExposeStatus()
    {
        if (Retired || readingPrivacy || !Visible || !HasItems) return false;
        readingPrivacy = true;
        try {
            int remaining = 512;
            for (Control? current = this; current != null; current = current.Parent) {
                if (--remaining == 0 || current.Disposing || current.IsDisposed || !current.Visible ||
                    current.AccessibilityView == AccessibilityView.Hidden ||
                    current is TextBox { IsAccessibilitySensitive: true }) return false;
                var peer = current.AccessibilityObject;
                if (peer.View == AccessibilityView.Hidden || peer.IsSensitive ||
                    (peer.State & (AccessibleStates.Protected | AccessibleStates.Invisible)) != 0) return false;
            }
            return !Retired && Visible && FindWindow()?.InputBindingsClosed != true;
        } catch (Exception) {
            // A custom getter may fail during retirement. Do not expose its descendants.
            return false;
        } finally { readingPrivacy = false; }
    }

    // Peers retain only the token. The bar owns and releases the path snapshot.
    private AccessibilityControlLifetime? path;
    private object? pathIdentity;
    internal object PathIdentity {
        get {
            if (path?.IsCurrent != true) {
                path = new AccessibilityControlLifetime(this);
                pathIdentity = new();
            }
            return pathIdentity!;
        }
    }

    private sealed class Presentation(StatusBar owner) : IDisposable
    {
        private StatusBar? bar = owner;
        private readonly object path = owner.PathIdentity;
        private readonly Timer timer = new() { Interval = 100 };
        private readonly List<AccessibleObject> ancestors = [];
        private bool retired;

        internal bool Available()
        {
            if (retired || bar == null || bar.Retired) return false;
            if (!bar.CanExposeStatus() || bar?.PathIdentity != path)
                retired = true;
            return !retired;
        }

        internal void Observe()
        {
            for (Control? current = bar; current != null && !retired; current = current.Parent) {
                var peer = current.AccessibilityObject;
                ancestors.Add(peer);
                peer.ClientNotification += Check;
            }
            if (retired) return;
            // A custom peer can change silently. Accessors redact synchronously and this
            // bounded check also withdraws an already painted surface without new input.
            timer.Tick += Check;
            timer.Start();
        }

        private void Check(object? sender, EventArgs args)
        {
            var bar = this.bar;
            if (bar == null) return;
            if (Available() && (sender != timer ||
                (bar.menuPresentation == this ? bar.overflow?.Visible == true : bar.tip?.IsDisplaying == true))) return;
            if (bar.menuPresentation == this) bar.CloseOverflow();
            if (bar.tipPresentation == this) bar.ClearHover();
        }

        public void Dispose()
        {
            retired = true;
            bar = null;
            foreach (var peer in ancestors) peer.ClientNotification -= Check;
            ancestors.Clear();
            timer.Tick -= Check;
            timer.Dispose();
        }
    }

    private Presentation? menuPresentation, tipPresentation;

    private sealed class OverflowEntry : MenuItem
    {
        private readonly Presentation presentation;
        internal Action? Activate { get; set; }
        internal OverflowEntry(Presentation presentation)
        {
            this.presentation = presentation;
            Click += (_, _) => { if (CanPresent) Activate?.Invoke(); };
        }

        internal override bool CanPresent => presentation.Available();
    }
}
