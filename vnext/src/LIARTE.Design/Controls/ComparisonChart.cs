using System.Globalization;
using Avalonia;
using Avalonia.Media;

namespace LIARTE.Design.Controls;

/// <summary>
/// Duas linhas sobre os mesmos meses: o período atual e, em <see cref="ChartPoint.Reference"/>, o anterior.
/// A escala não parte do zero, então os valores do eixo aparecem sempre.
/// </summary>
public sealed class ComparisonChart : MonthChart
{
    private const double LabelGap = 15;

    public static readonly StyledProperty<IBrush?> LineBrushProperty = AvaloniaProperty.Register<ComparisonChart, IBrush?>(nameof(LineBrush));
    public static readonly StyledProperty<IBrush?> PreviousBrushProperty = AvaloniaProperty.Register<ComparisonChart, IBrush?>(nameof(PreviousBrush));

    /// <summary>Último mês da linha anterior, escrito ao lado dela.</summary>
    public static readonly StyledProperty<string> PreviousEndProperty = AvaloniaProperty.Register<ComparisonChart, string>(nameof(PreviousEnd), "");

    /// <summary>Valor do último mês, escrito ao lado do ponto no lugar dos nomes dos meses.</summary>
    public static readonly StyledProperty<string> EndTextProperty = AvaloniaProperty.Register<ComparisonChart, string>(nameof(EndText), "");
    public static readonly StyledProperty<IBrush?> EndBrushProperty = AvaloniaProperty.Register<ComparisonChart, IBrush?>(nameof(EndBrush));

    private double _left;
    private double _slot = 1;

    static ComparisonChart()
    {
        AffectsRender<ComparisonChart>(LineBrushProperty, PreviousBrushProperty, PreviousEndProperty, EndTextProperty, EndBrushProperty);
    }

    public IBrush? LineBrush
    {
        get => GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public IBrush? PreviousBrush
    {
        get => GetValue(PreviousBrushProperty);
        set => SetValue(PreviousBrushProperty, value);
    }

    public string PreviousEnd
    {
        get => GetValue(PreviousEndProperty);
        set => SetValue(PreviousEndProperty, value);
    }

    public string EndText
    {
        get => GetValue(EndTextProperty);
        set => SetValue(EndTextProperty, value);
    }

    public IBrush? EndBrush
    {
        get => GetValue(EndBrushProperty);
        set => SetValue(EndBrushProperty, value);
    }

    /// <summary>Marcas redondas (1, 2, 2,5 ou 5 vezes uma potência de dez) que contêm todos os valores.</summary>
    public static IReadOnlyList<double> Ticks(double minimum, double maximum)
    {
        if (maximum <= 0)
        {
            return [0, 1];
        }

        // Uma série quase constante não pode parecer uma grande oscilação.
        minimum = Math.Max(0, Math.Min(minimum, maximum * 0.8));
        var raw = (maximum - minimum) / 4;
        var power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var step = new[] { 1, 2, 2.5, 5, 10 }.First(factor => factor * power >= raw * 0.999) * power;
        var first = Math.Floor((minimum / step) + 1e-9);
        var last = Math.Ceiling((maximum / step) - 1e-9);
        return [.. Enumerable.Range(0, (int)(last - first) + 1).Select(index => (first + index) * step)];
    }

    public override void Render(DrawingContext context)
    {
        // Sem fundo, a área entre as linhas não receberia o mouse.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Points is not { Count: > 0 } points)
        {
            return;
        }

        var values = points.SelectMany(point => new[] { point.Value, point.Reference }).OfType<double>().ToArray();
        var ticks = Ticks(values.Length == 0 ? 0 : values.Min(), values.Length == 0 ? 0 : values.Max());
        var decimals = Enumerable.Range(0, 4).First(places => places == 3 || ticks.All(tick => Math.Abs(tick - Math.Round(tick, places)) < 1e-9));
        var marks = ticks.Select(tick => Format(tick.ToString("F" + decimals, CultureInfo.InvariantCulture).Replace('.', ','), 11, MutedBrush)).ToArray();
        var ends = new[] { Format(EndText.Length > 0 ? EndText : points[^1].Label, EndText.Length > 0 ? 13 : 12, TextBrush, FontWeight.SemiBold), Format(PreviousEnd, 12, MutedBrush) };

        _left = Math.Ceiling(marks.Max(mark => mark.Width)) + 14;
        var right = Bounds.Width - Math.Ceiling(ends.Max(end => end.Width)) - 8;
        _slot = Math.Max(1, right - _left) / points.Count;
        var (top, bottom) = (CalloutHeight + 4, Math.Max(CalloutHeight + 5, Bounds.Height - AxisHeight));
        double X(int index) => _left + ((index + 0.5) * _slot);
        double Y(double value) => bottom - ((value - ticks[0]) / (ticks[^1] - ticks[0]) * (bottom - top));

        var grid = new Pen(GridBrush);
        for (var index = 0; index < ticks.Count; index++)
        {
            var y = Math.Round(Y(ticks[index])) + 0.5;
            context.DrawLine(grid, new Point(_left, y), new Point(right, y));
            context.DrawText(marks[index], new Point(_left - 10 - marks[index].Width, y - (marks[index].Height / 2)));
        }

        DrawMonths(context, points, X, bottom + 7, right);
        if (Active >= 0 && Active < points.Count)
        {
            var x = Math.Round(X(Active)) + 0.5;
            context.DrawLine(new Pen(MutedBrush), new Point(x, top), new Point(x, bottom));
        }

        var last = points.Count - 1;
        (IBrush? Brush, double Thickness, double?[] Values)[] lines =
        [
            (PreviousBrush, 2, [.. points.Select(point => point.Reference)]),
            (LineBrush, 2.5, [.. points.Select(point => point.Value)]),
        ];
        foreach (var (brush, thickness, line) in lines)
        {
            Sparkline.Draw(context, new Pen(brush, thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), line, X, Y);
            foreach (var index in new[] { last, Active }.Distinct())
            {
                if (index >= 0 && index <= last && line[index] is { } value)
                {
                    context.DrawEllipse(brush, new Pen(SurfaceBrush, 2), new Point(X(index), Y(value)), 5, 5);
                }
            }
        }

        if (EndText.Length > 0)
        {
            if (points[last].Value is { } end)
            {
                context.DrawEllipse(EndBrush ?? LineBrush, new Pen(SurfaceBrush, 2), new Point(X(last), Y(end)), 6, 6);
                context.DrawText(ends[0], new Point(X(last) + 11, Y(end) - (ends[0].Height / 2)));
            }
        }

        // Os dois rótulos do fim se afastam quando as linhas terminam quase juntas.
        else if (points[last].Value is { } current && points[last].Reference is { } before)
        {
            var (first, second) = (Y(current), Y(before));
            if (Math.Abs(first - second) < LabelGap)
            {
                var middle = Math.Clamp((first + second) / 2, top + (LabelGap / 2), bottom - (LabelGap / 2));
                (first, second) = first <= second ? (middle - (LabelGap / 2), middle + (LabelGap / 2)) : (middle + (LabelGap / 2), middle - (LabelGap / 2));
            }

            var left = Math.Min(X(last) + 10, Bounds.Width - ends.Max(end => end.Width) - 4);
            context.DrawText(ends[0], new Point(left, first - (ends[0].Height / 2)));
            context.DrawText(ends[1], new Point(left, second - (ends[1].Height / 2)));
        }

        DrawReading(context, X(Active));
        DrawFocus(context, LineBrush);
    }

    protected override int IndexAt(double x, int count) => (int)Math.Floor((x - _left) / _slot);

    protected override string Reading(ChartPoint point) => $"{point.Label}, {point.Text}{(point.ReferenceText.Length > 0 ? " · " + point.ReferenceText : "")}";

    /// <summary>Os rótulos são contados a partir do mês mais recente, que sempre aparece.</summary>
    private void DrawMonths(DrawingContext context, IReadOnlyList<ChartPoint> points, Func<int, double> x, double top, double right)
    {
        var labels = points.Select(point => Format(point.Label, 12, MutedBrush)).ToArray();
        var every = Math.Max(1, (int)Math.Ceiling((labels.Max(label => label.Width) + 10) / _slot));
        var limit = right + 8;
        for (var index = points.Count - 1; index >= 0; index -= every)
        {
            var left = Math.Clamp(x(index) - (labels[index].Width / 2), 0, Math.Max(0, Bounds.Width - labels[index].Width));
            if (left + labels[index].Width <= limit)
            {
                context.DrawText(labels[index], new Point(left, top));
                limit = left - 6;
            }
        }
    }
}
