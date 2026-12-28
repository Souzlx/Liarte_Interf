using Avalonia;
using Avalonia.Controls;
using LIARTE.Modules.UI.ViewModels;

namespace LIARTE.Modules.UI.Views;

/// <summary>Faixa azul com os números principais de uma tela. O valor completo e o período comparado ficam na dica.</summary>
public sealed partial class IndicatorBand : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<Indicator>?> ItemsProperty = AvaloniaProperty.Register<IndicatorBand, IReadOnlyList<Indicator>?>(nameof(Items));

    public static readonly StyledProperty<bool> SingleRowProperty = AvaloniaProperty.Register<IndicatorBand, bool>(nameof(SingleRow));

    public IndicatorBand() => InitializeComponent();

    public IReadOnlyList<Indicator>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    /// <summary>Com pouca largura, deixa de fora os últimos números em vez de abrir outra linha.</summary>
    public bool SingleRow
    {
        get => GetValue(SingleRowProperty);
        set => SetValue(SingleRowProperty, value);
    }
}
