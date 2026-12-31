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

        private sealed class MarkerObject(ControlAccessibleObject root, MapView owner, MapMarker marker)
            : LogicalItemAccessibleObject(root, owner)
        {
            private MapView? Map => OwnerControl is MapView map && map.MarkerPeers.GetValueOrDefault(marker) == this ? map : null;
            public override AccessibleObject? Parent => Map != null ? Root : null;
            public override AccessibleControlType ControlType => AccessibleControlType.Button;
            public override AccessibleRole Role => AccessibleRole.PushButton;
            public override string? AutomationId { get => marker.Id; set { } }
            public override string? Name { get => marker.Label; set { } }
            public override string? Description => marker.Description;
            public override string? Help => marker.Callout;
            public override string? DefaultAction => "Show place";
            public override Rectangle Bounds => Map is { Visible: true } map
                ? ToScreenBounds(map, map.PinBounds(marker)) : Rectangle.Empty;
            public override AccessibleStates State => GetCommonState(Map != null, Bounds.IsEmpty)
                | (Map?.SelectedMarkerId == marker.Id ? AccessibleStates.Selected : AccessibleStates.None);
            public override AccessibleActions SupportedActions => IsOwnerAvailable && Map?.FindWindow() != null
                ? AccessibleActions.Invoke : AccessibleActions.None;
            public override bool PerformAction(AccessibleActions action, object? parameter = null)
                => action == AccessibleActions.Invoke && parameter == null && SupportedActions == action
                    && Map?.Activate(marker) == true;
            public override void DoDefaultAction() => PerformAction(AccessibleActions.Invoke);
        }
    }
}
