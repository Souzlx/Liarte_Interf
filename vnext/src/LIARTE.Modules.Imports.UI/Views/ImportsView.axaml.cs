using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using LIARTE.Modules.Imports.UI.ViewModels;

namespace LIARTE.Modules.Imports.UI.Views;

/// <summary>Tela Importações: filtros, abas e menu Exportar.</summary>
public sealed partial class ImportsView : UserControl
{
    public ImportsView() => InitializeComponent();

    private void OnExportSelected(object? sender, RoutedEventArgs e) => ExportButton.CloseAfterClick();

    private void OnBaseSelected(object? sender, RoutedEventArgs e) => BasePill.CloseAfterClick();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is ImportsViewModel view)
        {
            view.CopyText = async text => await (TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(text) ?? Task.CompletedTask);
        }
    }
}
