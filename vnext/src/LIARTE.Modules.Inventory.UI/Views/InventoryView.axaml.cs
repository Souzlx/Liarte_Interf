using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LIARTE.Modules.Inventory.UI.ViewModels;

namespace LIARTE.Modules.Inventory.UI.Views;

/// <summary>Tela Estoque: filtros, abas e a escolha do arquivo da base.</summary>
public sealed partial class InventoryView : UserControl
{
    public InventoryView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is InventoryViewModel view)
        {
            view.AskSource = AskSourceAsync;
        }
    }

    private void OnBaseChosen(object? sender, RoutedEventArgs e) => Bases.CloseAfterClick();

    private async Task<string?> AskSourceAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return null;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Abrir base de estoque",
            FileTypeFilter = [new FilePickerFileType("Base de estoque") { Patterns = ["*.liarte"] }],
        });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }
}
