using System.Drawing;
using System.Runtime.CompilerServices;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public partial class Control
{
    public partial class ControlAccessibleObject
    {
        private ConditionalWeakTable<object, StatusPeer>? statusPeers;

        private IEnumerable<AccessibleObject> GetStatusItems(StatusBar bar)
        {
            if (!bar.CanExposeStatus()) yield break;
            statusPeers ??= new();
            foreach (var slot in bar.Arrange().Slots) {
                var key = slot.Item.Attachment;
                if (!statusPeers.TryGetValue(key, out var peer) || peer.Path != bar.PathIdentity) {
                    peer = new StatusPeer(this, bar, slot.Item, key);
                    statusPeers.AddOrUpdate(key, peer);
                }
                yield return peer;
            }
        }

        // Key by attachment, not ID or item reference. Removing and re-adding the same
        // instance must never revive a stale native provider for a previous attachment.
        private sealed class StatusPeer(ControlAccessibleObject root, StatusBar owner, StatusBarItem item, object token)
            : LogicalItemAccessibleObject(root, owner)
        {
            internal object Path { get; } = owner.PathIdentity;
            private readonly WeakReference<StatusBarItem> reference = new(item);
            private StatusBar? Bar => OwnerControl as StatusBar;
            private StatusBarItem? Current => Bar is { Retired: false, Visible: true } bar
                && reference.TryGetTarget(out var value) && value.Owner == bar && value.Attachment == token
                && bar.CanExposeStatus() && Path == bar.PathIdentity
                && bar.Arrange().Slots.Any(s => s.Item == value) ? value : null;

            public override AccessibleObject? Parent => Current == null ? null : Root;
            public override AccessibilityView View => Current == null ? AccessibilityView.Hidden : base.View;
            public override string? AutomationId { get => Current?.Id; set { } }
            public override string? Name {
                get => Current is not { } entry ? null : Bar!.IsMore(entry) ? entry.ToolTipText
                    : string.IsNullOrWhiteSpace(entry.Text) ? entry.Id : entry.Text;
                set { }
            }
            public override string? Help => Current?.ToolTipText;
            public override string? Value { get => Current?.Progress?.ToString(); set { } }
            public override AccessibleRangeValue? RangeValue => Current?.Indicator?.AccessibilityObject.RangeValue;
            public override string? DefaultAction => Current is { Actionable: true } ? "Press" : null;
            public override AccessibleRole Role => Current switch {
                { Separator: true } => AccessibleRole.Separator,
                { Actionable: true } => AccessibleRole.PushButton,
                { Progress: not null } => AccessibleRole.ProgressBar,
                _ => AccessibleRole.StaticText
            };
            public override AccessibleControlType ControlType => Role switch {
                AccessibleRole.Separator => AccessibleControlType.Separator,
                AccessibleRole.PushButton => AccessibleControlType.Button,
                AccessibleRole.ProgressBar => AccessibleControlType.ProgressBar,
                _ => AccessibleControlType.Text
            };
            public override Rectangle Bounds => Current is { } entry && Bar is { } bar
                ? ToScreenBounds(bar, bar.Arrange().Slots.FirstOrDefault(s => s.Item == entry).Bounds) : Rectangle.Empty;
            public override AccessibleStates State {
                get {
                    if (Current is not { } entry) return GetCommonState(false, true);
                    var state = GetCommonState(true, Bounds.IsEmpty) & ~AccessibleStates.Selectable;
                    if (!entry.EffectiveEnabled) state |= AccessibleStates.Unavailable;
                    if (!entry.Actionable) state |= AccessibleStates.ReadOnly;
                    else if (entry.EffectiveEnabled && Bar!.CanSelect) state |= AccessibleStates.Focusable;
                    if (Bar!.Focused && Bar.CurrentItem == entry) state |= AccessibleStates.Focused;
                    return state;
                }
            }
            public override AccessibleActions SupportedActions
                => Current is { Actionable: true, EffectiveEnabled: true } entry && IsOwnerAvailable && !Bounds.IsEmpty
                    && (!Bar!.IsMore(entry) || Bar.FindForm() != null)
                    ? AccessibleActions.Invoke | (Bar.CanSelect ? AccessibleActions.Focus : 0) : AccessibleActions.None;

            public override bool PerformAction(AccessibleActions action, object? parameter = null)
            {
                if (parameter != null || !IsSingleAction(action) || (SupportedActions & action) == 0
                    || Current is not { } entry || Bar is not { } bar) return false;
                return action == AccessibleActions.Focus ? bar.FocusItem(entry) && Current == entry
                    : bar.InvokeItem(entry, permitted: () => Current == entry && IsOwnerAvailable);
            }

            public override void DoDefaultAction() => PerformAction(AccessibleActions.Invoke);
            public override void Select(AccessibleSelection flags)
            {
                if ((flags & AccessibleSelection.TakeFocus) != 0) PerformAction(AccessibleActions.Focus);
            }
        }
    }
}
