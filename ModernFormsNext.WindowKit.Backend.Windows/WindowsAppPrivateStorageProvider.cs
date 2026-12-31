using ModernFormsNext.WindowKit.Platform.Storage;

namespace ModernFormsNext.WindowKit.Backend.Windows;

internal sealed class WindowsAppPrivateStorageProvider : IAppPrivateStorageProvider
{
    public (string? Data, string? Cache) GetParents() =>
        Under(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify));

    internal static (string? Data, string? Cache) Under(string local)
    {
        if (string.IsNullOrWhiteSpace(local))
            return default;

        string parent = System.IO.Path.Combine(local, "ModernFormsNext");
        return (System.IO.Path.Combine(parent, "Data"), System.IO.Path.Combine(parent, "Cache"));
    }
}
