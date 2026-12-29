namespace ModernFormsNext.WindowKit.Platform.Storage;

/// <summary>
/// Common options for <see cref="IStorageProvider.OpenFolderPickerAsync"/>, <see cref="IStorageProvider.OpenFilePickerAsync"/> and <see cref="IStorageProvider.SaveFilePickerAsync"/> methods. 
/// </summary>
public class PickerOptions
{
    /// <summary>Gets or sets the token that cancels waiting for the picker.</summary>
    /// <value>Defaults to <see cref="System.Threading.CancellationToken.None"/>.</value>
    /// <remarks>
    /// On Windows and Android, the native UI may remain visible after the task is canceled.
    /// On Windows, pre-cancellation prevents launch. If cancellation wins while the picker is pending,
    /// the provider discards late selections. Cancellation cannot undo a completed operation.
    /// User dismissal returns an empty collection or <see langword="null"/> for save.
    /// </remarks>
    public System.Threading.CancellationToken CancellationToken { get; set; }

    /// <summary>
    /// Gets or sets the text that appears in the title bar of a folder dialog.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Gets or sets the initial location where the file open picker looks for files to present to the user.
    /// Can be obtained from previously picked folder or using <see cref="IStorageProvider.TryGetFolderFromPathAsync"/>
    /// or <see cref="IStorageProvider.TryGetWellKnownFolderAsync"/>.
    /// </summary>
    public IStorageFolder? SuggestedStartLocation { get; set; }
}
