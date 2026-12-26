using Avalonia.Controls;
using Avalonia.Interactivity;
using LIARTE.Modules.Imports.UI.ViewModels;

namespace LIARTE.Modules.Imports.UI.Views;

public sealed partial class FilterPill : UserControl
{
    public FilterPill() => InitializeComponent();

    private void OnOpened(object? sender, EventArgs e)
    {
        (DataContext as MultiSelectFilter)?.Begin();
        SearchBox.Focus();
    }

    private void OnApplied(object? sender, RoutedEventArgs e) => Pill.Flyout?.Hide();
}
