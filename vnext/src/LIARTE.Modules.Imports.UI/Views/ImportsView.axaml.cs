using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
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

    private void OnBaseSelected(object? sender, RoutedEventArgs e) => BasePill.CloseAfterClick();
}
