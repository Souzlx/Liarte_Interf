using Avalonia.Controls;
using Avalonia.Interactivity;
using LIARTE.Modules.UI.Views;

namespace LIARTE.Modules.Imports.UI.Views;

/// <summary>Aba Resumo: números, gráfico mensal, origens e produtos, todos clicáveis.</summary>
public sealed partial class SummaryView : UserControl
{
    public SummaryView() => InitializeComponent();

    private void OnChartOption(object? sender, RoutedEventArgs e) => ChartMenu.CloseAfterClick();
}
