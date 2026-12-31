using System.ComponentModel;

namespace ModernFormsNext;

/// <summary>Provides a cancellable request to enter or activate one <see cref="PieMenu"/> command.</summary>
/// <remarks>Set <see cref="CancelEventArgs.Cancel"/> synchronously in <see cref="PieMenu.Selecting"/>.</remarks>
public sealed class PieMenuSelectingEventArgs : CancelEventArgs
{
    internal PieMenuSelectingEventArgs(MenuItem item) => Item = item;

    /// <summary>Gets the enabled command requested by the current input.</summary>
    /// <value>The non-null item owned by this level. A branch enters its child level on acceptance.</value>
    public MenuItem Item { get; }
}
