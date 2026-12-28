using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace LIARTE.Design.Controls;

/// <summary>Linha pequena, sem eixos, que mostra só a direção de uma série. Um mês sem valor interrompe a linha.</summary>
public sealed class Sparkline : Control
{
    private const double Dot = 3.5;

    public static readonly StyledProperty<IReadOnlyList<double?>?> ValuesProperty =
        AvaloniaProperty.Register<Sparkline, IReadOnlyList<double?>?>(nameof(Values));
    public static readonly StyledProperty<IBrush?> LineBrushProperty = AvaloniaProperty.Register<Sparkline, IBrush?>(nameof(LineBrush));

    /// <summary>Cor do último ponto; sem ela, a da linha.</summary>
    public static readonly StyledProperty<IBrush?> EndBrushProperty = AvaloniaProperty.Register<Sparkline, IBrush?>(nameof(EndBrush));

    static Sparkline()
    {
        AffectsRender<Sparkline>(ValuesProperty, LineBrushProperty, EndBrushProperty);
    }

    public IReadOnlyList<double?>? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public IBrush? LineBrush
    {
        get => GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public IBrush? EndBrush
    {
        get => GetValue(EndBrushProperty);
        set => SetValue(EndBrushProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        // Sem fundo, a dica só apareceria exatamente sobre a linha.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var known = Values?.OfType<double>().ToArray() ?? [];
        if (Values is not { } values || known.Length == 0)
        {
            return;
        }

        var (minimum, maximum) = (known.Min(), known.Max());
        var step = values.Count > 1 ? (Bounds.Width - (2 * Dot)) / (values.Count - 1) : 0;
        double X(int index) => Dot + (index * step);
        double Y(double value) => maximum > minimum
            ? Bounds.Height - Dot - ((value - minimum) / (maximum - minimum) * (Bounds.Height - (2 * Dot)))
            : Bounds.Height / 2;
        Draw(context, new Pen(LineBrush, 1.75, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), values, X, Y);
        if (values[^1] is { } latest)
        {
            context.DrawEllipse(EndBrush ?? LineBrush, null, new Point(X(values.Count - 1), Y(latest)), Dot, Dot);
        }
    }

    /// <summary>Liga os meses vizinhos. Um mês isolado entre lacunas vira um ponto.</summary>
    internal static void Draw(DrawingContext context, Pen pen, IReadOnlyList<double?> values, Func<int, double> x, Func<double, double> y)
    {
        for (var index = 0; index < values.Count; index++)
        {
            if (values[index] is not { } value)
            {
                continue;
            }

            var point = new Point(x(index), y(value));
            if (index + 1 < values.Count && values[index + 1] is { } next)
            {
                context.DrawLine(pen, point, new Point(x(index + 1), y(next)));
            }
            else if (index == 0 || values[index - 1] is null)
            {
                context.DrawEllipse(pen.Brush, null, point, pen.Thickness, pen.Thickness);
            }
        }
    }
}
