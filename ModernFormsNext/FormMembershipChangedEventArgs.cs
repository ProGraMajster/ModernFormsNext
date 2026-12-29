namespace ModernFormsNext;

/// <summary>Identifies a committed change to <see cref="Application.OpenForms"/>.</summary>
public enum FormMembershipChange
{
    /// <summary>The form joined the collection after a successful display.</summary>
    Added,
    /// <summary>The form left the collection on accepted or backend closure.</summary>
    Removed
}

/// <summary>Describes one change to a <see cref="FormCollection"/>.</summary>
public sealed class FormMembershipChangedEventArgs : EventArgs
{
    internal FormMembershipChangedEventArgs(Form form, FormMembershipChange change)
    {
        Form = form;
        Change = change;
    }

    /// <summary>Gets the affected form. The notification transfers no ownership.</summary>
    /// <value>The non-null instance, which may already have closed during another callback.</value>
    public Form Form { get; }

    /// <summary>Gets the transition that committed, independent of subsequent changes.</summary>
    /// <value>The addition or removal of <see cref="Form"/>.</value>
    public FormMembershipChange Change { get; }
}
