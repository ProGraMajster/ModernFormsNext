using System.ComponentModel;
using ModernFormsNext.Layout;

namespace ModernFormsNext;

public partial class Control
{
    private static readonly int s_layer = PropertyStore.CreateKey();
    private static readonly int s_adorner = PropertyStore.CreateKey();

    /// <summary>Gets the local layer for named decorations clipped to this control.</summary>
    /// <value>The same layer for this owner, allocated on first access.</value>
    /// <remarks>Use on the UI thread. Runtime registrations are not serialized by the Designer.
    /// Decorations draw above content and below focus cues. The default is passive and reserves
    /// no space. See <see cref="AdornerLayer.Attach"/> for ownership and input options.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AdornerLayer Adorners
    {
        get
        {
            if (ExistingAdorners is { } layer) return layer;
            layer = new AdornerLayer(this);
            Properties.SetObject(s_layer, layer);
            SetState(States.HasAdorners, true);
            return layer;
        }
    }

    internal AdornerLayer? ExistingAdorners => GetState(States.HasAdorners)
        ? (AdornerLayer?)Properties.GetObject(s_layer) : null;

    internal bool IsAdorner => GetState(States.Adorner);
    internal bool PassiveAdorner => GetState(States.PassiveAdorner);
    internal bool InPassiveDecoration
    {
        get
        {
            for (Control? current = this; current != null; current = current.Parent)
                if (current.PassiveAdorner) return true;
            return false;
        }
    }

    internal AdornerHandle? Registration => IsAdorner ? (AdornerHandle?)Properties.GetObject(s_adorner) : null;

    internal void SetAdorner(AdornerHandle? entry)
    {
        if (entry == null) Properties.RemoveObject(s_adorner);
        else Properties.SetObject(s_adorner, entry);
        SetState(States.Adorner, entry != null);
        SetState(States.PassiveAdorner, entry is { Interactive: false });
    }

    internal void ForgetAdornerHover(Control content)
    {
        if (current_mouse_in == content) current_mouse_in = null;
    }

    private Padding ContentPadding => ExistingAdorners?.IncludeReservation(PresentationPadding) ?? PresentationPadding;
}
