using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using LIARTE.Modules.Imports.UI.ViewModels;

namespace LIARTE.Modules.Imports.UI.Views;

public static class Converters
{
    public static readonly IValueConverter Opacity = new FuncValueConverter<bool, double>(visible => visible ? 1 : 0);
}

public sealed partial class ImportsView : UserControl
{
    public ImportsView() => InitializeComponent();

    private void OnPeriodOpened(object? sender, EventArgs e) => (DataContext as ImportsViewModel)?.Period.Begin();

    private void OnPeriodApplied(object? sender, RoutedEventArgs e) => PeriodPill.Flyout?.Hide();

    private void OnBaseSelected(object? sender, RoutedEventArgs e) => BasePill.Flyout?.Hide();
}
