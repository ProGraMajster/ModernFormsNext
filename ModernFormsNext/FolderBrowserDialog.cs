using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ModernFormsNext.WindowKit.Controls.Platform;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Platform.Storage;
using ModernFormsNext.WindowKit.Platform.Storage.FileIO;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a dialog for choosing a file system directory.
    /// </summary>
    public class FolderBrowserDialog : FileSystemDialog
    {
        /// <summary>
        /// Gets or sets the selected local folder path or absolute storage URI.
        /// </summary>
        public string? SelectedPath { get; set; }

        /// <summary>Gets the selected storage folder, including a SAF tree with no local path.</summary>
        /// <remarks>The caller owns the item. Use its storage operations rather than Directory APIs.</remarks>
        public IStorageFolder? SelectedFolder { get; private set; }

        /// <summary>
        /// Shows the dialog to the user.
        /// </summary>
        /// <param name="owner">The window that owns this dialog. Call on its UI thread.</param>
        /// <returns><see cref="DialogResult.OK"/> for a selection or <see cref="DialogResult.Cancel"/> for dismissal.</returns>
        /// <exception cref="ArgumentException">The owner has no storage provider.</exception>
        /// <exception cref="OperationCanceledException">The caller canceled the pending picker.</exception>
        /// <remarks>
        /// Dispose <see cref="SelectedFolder"/> after use when a folder is selected.
        /// On Windows, <see cref="FileSystemDialog.CancellationToken"/> can cancel the wait
        /// while the native dialog is still open. A later choice does not update this instance.
        /// </remarks>
        public async Task<DialogResult> ShowDialog (Form owner)
        {
            if (owner.window.TryGetFeature (typeof (IStorageProvider)) is IStorageProvider parent) {
                var options = new FolderPickerOpenOptions {
                    CancellationToken = CancellationToken,
                    AllowMultiple = false,
                    SuggestedStartLocation = GetInitialDirectory (),
                    Title = Title
                };

                var result = await parent.OpenFolderPickerAsync (options);

                SelectedFolder = result.FirstOrDefault();
                var paths = result.Select (f => f.GetFullPath ()).WhereNotNull ();

                SelectedPath = paths?.FirstOrDefault ();

                return SelectedPath is null ? DialogResult.Cancel : DialogResult.OK;
            }

            throw new ArgumentException ("Owner does not support system dialogs.");
        }
    }
}
