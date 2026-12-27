using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LIARTE.Modules.UI.ViewModels;

namespace LIARTE.Modules.UI.Views;

/// <summary>Botão do filtro de período.</summary>
public sealed partial class PeriodPill : UserControl
{
    public PeriodPill() => InitializeComponent();

    private void OnOpened(object? sender, EventArgs e) => (DataContext as PeriodFilter)?.Begin();

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // Enter em uma lista ou botão já foi tratado por ele e não chega aqui.
        if (e.Key == Key.Enter && (DataContext as PeriodFilter)?.ApplyCommand is { } apply && apply.CanExecute(null))
        {
            e.Handled = true;
            Pill.Flyout?.Hide();
            apply.Execute(null);
        }
    }

    private void OnApplied(object? sender, RoutedEventArgs e) => Pill.CloseAfterClick();
}
