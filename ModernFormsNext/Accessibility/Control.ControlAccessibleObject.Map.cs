using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public partial class Control
{
    public partial class ControlAccessibleObject
    {
        private AccessibleObject GetMarkerObject(MapView map, MapMarker marker)
        {
            if (!map.MarkerPeers.TryGetValue(marker, out var peer))
                map.MarkerPeers.Add(marker, peer = new MarkerObject(this, map, marker));
            return peer;
        }

        private AccessibleObject? GetSelectedMarker(MapView map)
        {
            if (map.SelectedMarkerId is not { } id) return null;
            var peer = GetMarkerObject(map, map.Markers[id]);
            return peer.View == AccessibilityView.Hidden ? null : peer;
        }

        private sealed class MarkerObject(ControlAccessibleObject root, MapView owner, MapMarker marker)
            : LogicalItemAccessibleObject(root, owner)
        {
            // Retained native peers must not pin a removed marker or its borrowed icon.
            private readonly WeakReference<MapMarker> target = new(marker);

            private (MapView? Map, MapMarker? Pin) Current
            {
                get
                {
                    if (OwnerControl is not MapView map || !target.TryGetTarget(out var pin)
                        || map.MarkerPeers.GetValueOrDefault(pin) != this) return default;
                    int depth = 0;
                    for (Control? current = map; current != null; current = current.Parent)
                    {
                        if (++depth > 512 || !current.Visible || current.IsDisposed || current.Disposing) return default;
                        var peer = current.AccessibilityObject;
                        if (peer.View == AccessibilityView.Hidden || peer.IsSensitive
                            || (peer.State & (AccessibleStates.Protected | AccessibleStates.Invisible)) != 0)
                            return default;
                    }
                    // Custom ancestor metadata can run application code and replace the pin.
                    return map.Mounted && map.MarkerPeers.GetValueOrDefault(pin) == this ? (map, pin) : default;
                }
            }

            public override AccessibilityView View => Current.Pin == null ? AccessibilityView.Hidden : AccessibilityView.Control;
            public override bool IsSensitive => Current.Pin == null;
            public override AccessibleObject? Parent => Current.Pin == null ? null : Root;
            public override AccessibleControlType ControlType => AccessibleControlType.Button;
            public override AccessibleRole Role => AccessibleRole.PushButton;
            public override string? AutomationId { get => Current.Pin?.Id; set { } }
            public override string? Name { get => Current.Pin?.Label; set { } }
            public override string? Description => Current.Pin?.Description;
            public override string? Help => Current.Pin?.Callout;
            public override string? DefaultAction => Current.Pin == null ? null : "Show place";
            public override Rectangle Bounds => Current is ({ } map, { } pin)
                ? ToScreenBounds(map, map.PinBounds(pin)) : Rectangle.Empty;
            public override AccessibleStates State => Current is ({ } map, { } pin)
                ? GetCommonState(true, map.PinBounds(pin).IsEmpty)
                    | (map.SelectedMarkerId == pin.Id ? AccessibleStates.Selected : AccessibleStates.None)
                : GetCommonState(false, true) | AccessibleStates.Protected;
            public override AccessibleActions SupportedActions => IsOwnerAvailable && Current.Pin != null
                ? AccessibleActions.Invoke : AccessibleActions.None;
            public override bool PerformAction(AccessibleActions action, object? parameter = null)
                => action == AccessibleActions.Invoke && parameter == null && IsOwnerAvailable
                    && Current is ({ } map, { } pin) && map.Activate(pin, this);
            public override void DoDefaultAction() => PerformAction(AccessibleActions.Invoke);
        }
    }
}
