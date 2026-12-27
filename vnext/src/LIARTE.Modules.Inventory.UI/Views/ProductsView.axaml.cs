using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using LIARTE.Modules.Inventory.UI.ViewModels;

namespace LIARTE.Modules.Inventory.UI.Views;

/// <summary>Aba Produtos. Um clique ou Enter abre o histórico do produto.</summary>
public sealed partial class ProductsView : UserControl
{
    public ProductsView() => InitializeComponent();

    private void OnRowTapped(object? sender, TappedEventArgs e) => Open((e.Source as StyledElement)?.DataContext as ProductRow);

    /// <summary>As setas percorrem a tabela; só Enter abre o produto.</summary>
    private void OnRowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Open(Table.SelectedItem as ProductRow);
            e.Handled = true;
        }
    }

    private void Open(ProductRow? row)
    {
        if (row is not null && DataContext is ProductsViewModel view)
        {
            view.OpenCommand.Execute(row);
            Dispatcher.UIThread.Post(() => Back.Focus());
        }
    }
}
