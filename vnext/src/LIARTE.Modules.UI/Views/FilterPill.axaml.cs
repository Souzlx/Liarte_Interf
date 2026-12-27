using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LIARTE.Modules.UI.ViewModels;

namespace LIARTE.Modules.UI.Views;

/// <summary>Botão de filtro com busca e lista de opções.</summary>
public sealed partial class FilterPill : UserControl
{
    public FilterPill() => InitializeComponent();

    private void OnOpened(object? sender, EventArgs e)
    {
        (DataContext as MultiSelectFilter)?.Begin();
        SearchBox.Focus();
    }

    /// <summary>IsDefault não recebe a tecla dentro de um painel suspenso.</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MultiSelectFilter filter)
        {
            e.Handled = true;
            Pill.Flyout?.Hide();
            filter.ApplyCommand.Execute(null);
        }
    }

    private void OnApplied(object? sender, RoutedEventArgs e) => Pill.CloseAfterClick();
}
