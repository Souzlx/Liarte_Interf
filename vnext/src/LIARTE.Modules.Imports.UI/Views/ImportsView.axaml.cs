using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.UI.ViewModels;

namespace LIARTE.Modules.Imports.UI.Views;

public static class Converters
{
    public static readonly IValueConverter Opacity = new FuncValueConverter<bool, double>(visible => visible ? 1 : 0);
}

public sealed partial class ImportsView : UserControl
{
    private const double ShortHeight = 640;

    public ImportsView()
    {
        InitializeComponent();
        // Em janelas baixas o título cede lugar aos dados; o nome da área continua no topo.
        SizeChanged += (_, e) => Heading.IsVisible = e.NewSize.Height >= ShortHeight;
    }

    private void OnPeriodOpened(object? sender, EventArgs e) => (DataContext as ImportsViewModel)?.Period.Begin();

    private void OnPeriodKeyDown(object? sender, KeyEventArgs e)
    {
        // Enter em uma lista ou botão já foi tratado por ele e não chega aqui.
        if (e.Key == Key.Enter && (DataContext as ImportsViewModel)?.Period.ApplyCommand is { } apply && apply.CanExecute(null))
        {
            e.Handled = true;
            PeriodPill.Flyout?.Hide();
            apply.Execute(null);
        }
    }

    private void OnPeriodApplied(object? sender, RoutedEventArgs e) => PeriodPill.CloseAfterClick();

    private void OnExportSelected(object? sender, RoutedEventArgs e) => ExportButton.CloseAfterClick();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is ImportsViewModel view)
        {
            view.Export.AskDestination = AskDestinationAsync;
            view.Export.OpenPath = OpenPathAsync;
            view.CopyText = async text => await (TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(text) ?? Task.CompletedTask);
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

    private void OnBaseSelected(object? sender, RoutedEventArgs e) => BasePill.CloseAfterClick();
}
