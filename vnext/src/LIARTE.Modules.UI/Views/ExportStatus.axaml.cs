using Avalonia.Controls;
using Avalonia.Platform.Storage;
using LIARTE.Modules.UI.ViewModels;

namespace LIARTE.Modules.UI.Views;

/// <summary>Andamento e resultado de uma exportação. Também liga a exportação às janelas do sistema.</summary>
public sealed partial class ExportStatus : UserControl
{
    public ExportStatus() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is ExportJobViewModel export)
        {
            export.AskDestination = AskDestinationAsync;
            export.OpenPath = OpenPathAsync;
        }
    }

    private async Task<string?> AskDestinationAsync(ExportFormat format, string name)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return null;
        }

        var (title, extension) = format == ExportFormat.Pdf ? ("PDF", "pdf") : ("Excel", "xlsx");
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = $"Salvar {title}",
            SuggestedFileName = name,
            DefaultExtension = extension,
            FileTypeChoices = [new FilePickerFileType(title) { Patterns = ["*." + extension] }],
            ShowOverwritePrompt = true,
            SuggestedStartLocation = await storage.TryGetWellKnownFolderAsync(WellKnownFolder.Documents),
        });
        return file?.TryGetLocalPath();
    }

    private Task<bool> OpenPathAsync(string path) => TopLevel.GetTopLevel(this)?.Launcher is not { } launcher ? Task.FromResult(false)
        : Directory.Exists(path) ? launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path)) : launcher.LaunchFileInfoAsync(new FileInfo(path));
}
