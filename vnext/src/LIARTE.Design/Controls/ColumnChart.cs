using Avalonia;
using Avalonia.Media;

namespace LIARTE.Design.Controls;

/// <summary>Colunas com leitura do valor por mouse ou pelas setas do teclado.</summary>
public sealed class ColumnChart : MonthChart
{
    private const double DenseSlot = 9;
    private const byte AreaAlpha = 46;
    private const double ReferenceOpacity = 0.75;

    public static readonly StyledProperty<IBrush?> BarBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(BarBrush));
    public static readonly StyledProperty<IBrush?> EmphasisBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(EmphasisBrush));
    public static readonly StyledProperty<IBrush?> ReferenceBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(ReferenceBrush));

    /// <summary>Escreve o valor da maior coluna, que dá a escala quando não cabe um valor sobre cada uma.</summary>
    public static readonly StyledProperty<bool> ShowsPeakProperty = AvaloniaProperty.Register<ColumnChart, bool>(nameof(ShowsPeak));

    static ColumnChart()
    {
        AffectsRender<ColumnChart>(BarBrushProperty, EmphasisBrushProperty, ReferenceBrushProperty, ShowsPeakProperty);
    }

    public IBrush? BarBrush
    {
        get => GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    public IBrush? EmphasisBrush
    {
        get => GetValue(EmphasisBrushProperty);
        set => SetValue(EmphasisBrushProperty, value);
    }

    public IBrush? ReferenceBrush
    {
        get => GetValue(ReferenceBrushProperty);
        set => SetValue(ReferenceBrushProperty, value);
    }

    public bool ShowsPeak
    {
        get => GetValue(ShowsPeakProperty);
        set => SetValue(ShowsPeakProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        // Sem fundo, a área entre as colunas não receberia o mouse.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Points is not { Count: > 0 } points)
        {
            return;
        }

        var plot = new Rect(0, CalloutHeight, Bounds.Width, Math.Max(1, Bounds.Height - AxisHeight - CalloutHeight));
        // O zero sempre faz parte da escala: colunas cortadas exagerariam as diferenças.
        var maximum = points.Max(point => Math.Max(0, Math.Max(point.Value ?? 0, point.Reference ?? 0)));
        var minimum = points.Min(point => Math.Min(0, Math.Min(point.Value ?? 0, point.Reference ?? 0)));
        var span = maximum - minimum;
        double Y(double value) => span > 0 ? plot.Bottom - ((value - minimum) / span * plot.Height) : plot.Bottom;
        var slot = plot.Width / points.Count;
        var values = points.Select(point => point.Short.Length > 0 && point.Value is not null ? Format(point.Short, 12.5, TextBrush, FontWeight.SemiBold) : null).ToArray();
        var showsValues = Active < 0 && points.All(point => point.Reference is null) && values.All(value => value is null || value.Width + 6 <= slot);

        // Com o valor escrito sobre cada coluna, a grade não informa mais nada.
        for (var step = 0; step <= (showsValues ? 0 : 3); step++)
        {
            var y = Math.Round(plot.Bottom - (plot.Height * step / 3)) + 0.5;
            context.DrawLine(new Pen(GridBrush), new Point(0, y), new Point(plot.Right, y));
        }

        var zero = Y(0);
        if (minimum < 0)
        {
            context.DrawLine(new Pen(MutedBrush), new Point(0, Math.Round(zero) + 0.5), new Point(plot.Right, Math.Round(zero) + 0.5));
        }

        var width = Math.Clamp(slot * 0.56, 1, 52);
        var labels = points.Select(point => Format(point.Label, 12, MutedBrush)).ToArray();
        var every = Math.Max(1, (int)Math.Ceiling((labels.Max(label => label.Width) + 10) / slot));
        var lastLabel = Math.Min(((points.Count - 0.5) * slot) - (labels[^1].Width / 2), Bounds.Width - labels[^1].Width);

        // A referência e a sombra dela ficam atrás das colunas e aparecem só entre elas.
        Point?[] line = [.. points.Select((point, index) => point.Reference is { } value ? new Point((index + 0.5) * slot, Y(value)) : (Point?)null)];
        var runs = Runs(line);
        var curves = runs.Select(run => SmoothLine.Geometry(run)).ToArray();
        var area = AreaBrush(plot, zero);
        foreach (var run in runs)
        {
            context.DrawGeometry(area, null, SmoothLine.Geometry(run, zero));
        }

        // Fina, tracejada e translúcida: é um apoio, e as colunas são a informação principal.
        var dashes = new Pen(ReferenceBrush, 1, new DashStyle([4, 3], 0), lineJoin: PenLineJoin.Round);
        using (context.PushOpacity(ReferenceOpacity))
        {
            foreach (var curve in curves)
            {
                context.DrawGeometry(null, dashes, curve);
            }
        }

        // Com um mês escolhido, os outros recuam; sem escolha, todos têm o mesmo peso.
        var hasChoice = ChooseCommand is not null && points.Any(point => point.Emphasized);
        // Entre colunas muito finas quase não há vão: elas clareiam e deixam a linha transparecer.
        var dense = slot < DenseSlot && curves.Length > 0;
        for (var index = 0; index < points.Count; index++)
        {
            var center = (index + 0.5) * slot;
            var point = points[index];
            if (point.Value is { } value)
            {
                var y = Y(value);
                var bar = new Rect(center - (width / 2), Math.Min(y, zero), width, Math.Abs(zero - y));
                var radius = Math.Min(4, width / 2);
                var (above, below) = value < 0 ? (0d, radius) : (radius, 0d);
                var shape = new RoundedRect(bar, above, above, below, below);
                if (!dense)
                {
                    context.DrawRectangle(SurfaceBrush, null, shape);
                }

                using (context.PushOpacity(Active == index || (Active < 0 && !dense && (!hasChoice || point.Emphasized)) ? 1 : 0.45))
                {
                    context.DrawRectangle(point.Emphasized ? EmphasisBrush : BarBrush, null, shape);
                }

                if (showsValues && values[index] is { } written)
                {
                    context.DrawText(written, new Point(center - (written.Width / 2), Math.Min(y, zero) - written.Height - 4));
                }
            }
            else
            {
                var missing = Format("—", 12, MutedBrush);
                context.DrawText(missing, new Point(center - (missing.Width / 2), zero - missing.Height - 2));
            }

            // Os rótulos são contados a partir do mês mais recente, que sempre aparece.
            if ((points.Count - 1 - index) % every == 0)
            {
                var left = Math.Clamp(center - (labels[index].Width / 2), 0, Math.Max(0, Bounds.Width - labels[index].Width));
                if (index == points.Count - 1 || left + labels[index].Width + 6 <= lastLabel)
                {
                    context.DrawText(labels[index], new Point(left, plot.Bottom + 7));
                }
            }
        }

        if (ShowsPeak && Active < 0 && maximum > 0)
        {
            var peak = Enumerable.Range(0, points.Count).First(index => points[index].Value == maximum);
            var written = Format(points[peak].Text, 12.5, TextBrush, FontWeight.SemiBold);
            context.DrawText(written, new Point(Math.Clamp(((peak + 0.5) * slot) - (written.Width / 2), 0, Math.Max(0, Bounds.Width - written.Width)), Y(maximum) - written.Height - 4));
        }

        if (Active >= 0 && Active < line.Length && line[Active] is { } reading)
        {
            context.DrawEllipse(SurfaceBrush, new Pen(ReferenceBrush, 1.5), reading, 3.5, 3.5);
        }

        DrawReading(context, (Active + 0.5) * slot);

        DrawFocus(context, EmphasisBrush);
    }

    /// <summary>Trechos contínuos: um mês sem referência interrompe a curva.</summary>
    private static List<Point[]> Runs(IReadOnlyList<Point?> line)
    {
        var runs = new List<Point[]>();
        var run = new List<Point>();
        foreach (var point in line.Append(null))
        {
            if (point is { } value)
            {
                run.Add(value);
            }
            else if (run.Count > 0)
            {
                runs.Add([.. run]);
                run.Clear();
            }
        }

        return runs;
    }

    /// <summary>Sombra na cor da referência, mais presente longe do zero e ausente sobre ele.</summary>
    private LinearGradientBrush? AreaBrush(Rect plot, double zero)
    {
        if (ReferenceBrush is not ISolidColorBrush { Color: var color })
        {
            return null;
        }

        var strong = new Color(AreaAlpha, color.R, color.G, color.B);
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, plot.Top, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(0, plot.Bottom, RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(strong, 0),
                new GradientStop(new Color(0, color.R, color.G, color.B), (zero - plot.Top) / plot.Height),
                new GradientStop(strong, 1),
            },
        };
    }

    protected override string Reading(ChartPoint point) =>
        $"{point.Label}, {point.Text}{(point.ReferenceText.Length > 0 ? $" (3 meses: {point.ReferenceText})" : "")}";
}
