using Avalonia.Controls;
using Avalonia.Interactivity;

namespace LIARTE.Modules.Imports.UI.Views;

/// <summary>Aba Resumo: indicadores, gráfico mensal e origens.</summary>
public sealed partial class SummaryView : UserControl
{
    public SummaryView() => InitializeComponent();

    /// <summary>A linha some ao abrir a lista; o foco do teclado segue para o botão que a fecha.</summary>
    private void OnOtherOriginsOpened(object? sender, RoutedEventArgs e) => OriginsToggle.Focus();
}
