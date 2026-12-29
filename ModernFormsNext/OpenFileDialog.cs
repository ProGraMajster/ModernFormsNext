using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ModernFormsNext.WindowKit.Controls.Platform;
using ModernFormsNext.WindowKit.Platform.Storage.FileIO;
using ModernFormsNext.WindowKit.Platform.Storage;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a class for a file open dialog.
    /// </summary>
    public class OpenFileDialog : FileDialog
    {
        /// <summary>
        /// Gets or sets whether multiple files can be selected.
        /// </summary>
        public bool AllowMultiple { get; set; }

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
                var options = new FilePickerOpenOptions {
                    CancellationToken = CancellationToken,
                    AllowMultiple = AllowMultiple,
                    SuggestedStartLocation = GetInitialDirectory (),
                    Title = Title,
                    FileTypeFilter = filters
                };

                var result = await parent.OpenFilePickerAsync(options);

                SelectedFiles = result;
                FileNames.Clear ();

                var files = result.Select (f => f.GetFullPath ()).WhereNotNull ();

                if (files.Any ())
                    FileNames.AddRange (files);

                return FileNames.Count > 0 ? DialogResult.OK : DialogResult.Cancel;
            }
            
            throw new ArgumentException ("Owner does not support system dialogs.");
        }
    }
}
