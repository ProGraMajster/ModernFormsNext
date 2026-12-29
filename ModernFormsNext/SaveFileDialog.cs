using System;
using System.Threading.Tasks;
using ModernFormsNext.WindowKit.Controls.Platform;
using ModernFormsNext.WindowKit.Platform.Storage.FileIO;
using ModernFormsNext.WindowKit.Platform.Storage;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a class for a file save dialog.
    /// </summary>
    public class SaveFileDialog : FileDialog
    {
        /// <summary>
        /// Gets or sets the default save extension. For example: "txt".
        /// </summary>
        public string? DefaultExtension { get; set; }

        /// <summary>
        /// Shows the dialog to the user.
        /// </summary>
        /// <param name="owner">The window that owns this dialog. Call on its UI thread.</param>
        /// <returns><see cref="DialogResult.OK"/> for a selection or <see cref="DialogResult.Cancel"/> for dismissal.</returns>
        /// <exception cref="ArgumentException">The owner has no storage provider.</exception>
        /// <exception cref="OperationCanceledException">The caller canceled the pending picker.</exception>
        /// <remarks>
        /// Dispose the items returned through <see cref="FileDialog.SelectedFiles"/> after use.
        /// On Windows, <see cref="FileSystemDialog.CancellationToken"/> can cancel the wait
        /// while the native dialog is still open. A later choice does not update this instance.
        /// </remarks>
        public async Task<DialogResult> ShowDialog (Form owner)
        {
            if (owner.window.TryGetFeature (typeof (IStorageProvider)) is IStorageProvider parent) {
                var options = new FilePickerSaveOptions {
                    CancellationToken = CancellationToken,
                    DefaultExtension= DefaultExtension,
                    SuggestedStartLocation = GetInitialDirectory (),
                    SuggestedFileName = FileName,
                    Title = Title,
                    FileTypeChoices = filters
                };

                var result = await parent.SaveFilePickerAsync (options);

                SelectedFiles = result is null ? Array.Empty<IStorageFile>() : new[] { result };
                FileNames.Clear ();

                var file = result?.GetFullPath ();

                if (file is not null)
                    FileNames.Add (file);

                return FileNames.Count > 0 ? DialogResult.OK : DialogResult.Cancel;
            }

            throw new ArgumentException ("Owner does not support system dialogs.");
        }
    }
}
