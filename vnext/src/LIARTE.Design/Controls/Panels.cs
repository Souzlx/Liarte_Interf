using System.Globalization;
using Avalonia;
using Avalonia.Controls;

namespace LIARTE.Design.Controls;

/// <summary>
/// Linha de tabela com larguras compartilhadas por cabeçalho e registros. Ex.: "80,2*,120".
/// Filhos invisíveis não consomem largura da lista.
/// </summary>
public sealed class ColumnsPanel : Panel
{
    public static readonly StyledProperty<string> WidthsProperty = AvaloniaProperty.Register<ColumnsPanel, string>(nameof(Widths), "");

    private double _arrangedWidth;

    static ColumnsPanel()
    {
        AffectsMeasure<ColumnsPanel>(WidthsProperty);
    }

    public string Widths
    {
        get => GetValue(WidthsProperty);
        set => SetValue(WidthsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // Sem limite de largura (rolagem horizontal), os textos usam a última largura real: medidos com zero, eles
        // sumiriam se a posição não mudasse. A largura pedida continua mínima, para a tabela poder encolher.
        var unlimited = !double.IsFinite(availableSize.Width);
        var columns = Resolve(unlimited ? _arrangedWidth : availableSize.Width);
        double height = 0;
        foreach (var (child, width) in Children.Where(child => child.IsVisible).Zip(columns))
        {
            child.Measure(new Size(width, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);
        }

        return new Size((unlimited ? Resolve(0) : columns).Sum(), height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _arrangedWidth = finalSize.Width;
        double left = 0;
        foreach (var (child, width) in Children.Where(child => child.IsVisible).Zip(Resolve(finalSize.Width)))
        {
            // Dentro de uma rolagem horizontal a medida chega sem limite e as colunas proporcionais
            // só conhecem a largura final aqui.
            child.Measure(new Size(width, finalSize.Height));
            child.Arrange(new Rect(left, 0, width, finalSize.Height));
            left += width;
        }

        return finalSize;
    }

    private double[] Resolve(double available)
    {
        var parts = Widths.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.EndsWith('*')
                ? (Star: true, Value: part.Length == 1 ? 1 : double.Parse(part.AsSpan(0, part.Length - 1), CultureInfo.InvariantCulture))
                : (Star: false, Value: double.Parse(part, CultureInfo.InvariantCulture)))
            .ToArray();
        var stars = parts.Where(part => part.Star).Sum(part => part.Value);
        var remaining = Math.Max(0, available - parts.Where(part => !part.Star).Sum(part => part.Value));
        return [.. parts.Select(part => part.Star ? remaining * part.Value / stars : part.Value)];
    }
}

/// <summary>Coloca os filhos lado a lado, na proporção de <c>Weight</c>, ou empilhados quando falta largura.</summary>
public sealed class AdaptiveRow : Panel
{
    public static readonly StyledProperty<double> BreakpointProperty = AvaloniaProperty.Register<AdaptiveRow, double>(nameof(Breakpoint), 900);
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<AdaptiveRow, double>(nameof(Spacing), 16);
    public static readonly AttachedProperty<double> WeightProperty = AvaloniaProperty.RegisterAttached<AdaptiveRow, Control, double>("Weight", 1);

    static AdaptiveRow()
    {
        AffectsMeasure<AdaptiveRow>(BreakpointProperty, SpacingProperty);
        AffectsParentMeasure<AdaptiveRow>(WeightProperty);
    }

    public double Breakpoint
    {
        get => GetValue(BreakpointProperty);
        set => SetValue(BreakpointProperty, value);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public static double GetWeight(Control control) => control.GetValue(WeightProperty);

    public static void SetWeight(Control control, double value) => control.SetValue(WeightProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = 0;
        foreach (var slot in Slots(availableSize.Width))
        {
            slot.Child.Measure(new Size(slot.Width, double.PositiveInfinity));
            height = slot.Stacked ? height + slot.Child.DesiredSize.Height + (height > 0 ? Spacing : 0) : Math.Max(height, slot.Child.DesiredSize.Height);
        }

        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : 0, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double left = 0;
        double top = 0;
        foreach (var slot in Slots(finalSize.Width))
        {
            slot.Child.Arrange(slot.Stacked
                ? new Rect(0, top, slot.Width, slot.Child.DesiredSize.Height)
                : new Rect(left, 0, slot.Width, finalSize.Height));
            top += slot.Child.DesiredSize.Height + Spacing;
            left += slot.Width + Spacing;
        }

        return finalSize;
    }

    private IEnumerable<(Control Child, double Width, bool Stacked)> Slots(double width)
    {
        var visible = Children.Where(child => child.IsVisible).ToArray();
        var stacked = width < Breakpoint;
        var weights = visible.Sum(GetWeight);
        var available = Math.Max(0, width - (Spacing * (visible.Length - 1)));
        return visible.Select(child => (child, stacked ? width : available * GetWeight(child) / weights, stacked));
    }
}
