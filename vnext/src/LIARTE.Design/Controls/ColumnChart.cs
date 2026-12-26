using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace LIARTE.Design.Controls;

/// <param name="Label">Rótulo do eixo.</param>
/// <param name="Value">Altura aproximada, só para desenho; nulo indica valor indisponível, diferente de zero.</param>
/// <param name="Text">Valor exato já formatado.</param>
/// <param name="Emphasized">Destaca o ponto, como o último mês.</param>
/// <param name="Reference">Altura da linha de referência; nulo interrompe a linha.</param>
/// <param name="ReferenceText">Valor exato da referência já formatado.</param>
public sealed record ChartPoint(string Label, double? Value, string Text, bool Emphasized = false, double? Reference = null, string ReferenceText = "");

/// <summary>Colunas com leitura do valor por mouse ou pelas setas do teclado.</summary>
public sealed class ColumnChart : Control
{
    private const double AxisHeight = 24;
    private const double CalloutHeight = 30;

    public static readonly StyledProperty<IReadOnlyList<ChartPoint>?> PointsProperty =
        AvaloniaProperty.Register<ColumnChart, IReadOnlyList<ChartPoint>?>(nameof(Points));
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<ColumnChart, string>(nameof(Title), "");
    public static readonly StyledProperty<IBrush?> BarBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(BarBrush));
    public static readonly StyledProperty<IBrush?> EmphasisBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(EmphasisBrush));
    public static readonly StyledProperty<IBrush?> TextBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(TextBrush));
    public static readonly StyledProperty<IBrush?> MutedBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(MutedBrush));
    public static readonly StyledProperty<IBrush?> GridBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(GridBrush));

    public static readonly StyledProperty<IBrush?> ReferenceBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(ReferenceBrush));

    /// <summary>Contorno que separa a linha das colunas; é a cor do fundo do gráfico.</summary>
    public static readonly StyledProperty<IBrush?> SurfaceBrushProperty = AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(SurfaceBrush));

    private int _active = -1;

    static ColumnChart()
    {
        AffectsRender<ColumnChart>(PointsProperty, BarBrushProperty, EmphasisBrushProperty, TextBrushProperty, MutedBrushProperty, GridBrushProperty, ReferenceBrushProperty, SurfaceBrushProperty);
        FocusableProperty.OverrideDefaultValue<ColumnChart>(true);
        PointsProperty.Changed.AddClassHandler<ColumnChart>((chart, _) => chart.Activate(-1));
        TitleProperty.Changed.AddClassHandler<ColumnChart>((chart, _) => chart.Describe());
    }

    public IReadOnlyList<ChartPoint>? Points
    {
        get => GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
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

    public IBrush? TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public IBrush? MutedBrush
    {
        get => GetValue(MutedBrushProperty);
        set => SetValue(MutedBrushProperty, value);
    }

    public IBrush? GridBrush
    {
        get => GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public IBrush? ReferenceBrush
    {
        get => GetValue(ReferenceBrushProperty);
        set => SetValue(ReferenceBrushProperty, value);
    }

    public IBrush? SurfaceBrush
    {
        get => GetValue(SurfaceBrushProperty);
        set => SetValue(SurfaceBrushProperty, value);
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
        var grid = new Pen(GridBrush);
        for (var line = 0; line <= 3; line++)
        {
            var y = Math.Round(plot.Bottom - (plot.Height * line / 3)) + 0.5;
            context.DrawLine(grid, new Point(0, y), new Point(plot.Right, y));
        }

        // O zero sempre faz parte da escala: colunas cortadas exagerariam as diferenças.
        var maximum = points.Max(point => Math.Max(0, Math.Max(point.Value ?? 0, point.Reference ?? 0)));
        var minimum = points.Min(point => Math.Min(0, Math.Min(point.Value ?? 0, point.Reference ?? 0)));
        var span = maximum - minimum;
        double Y(double value) => span > 0 ? plot.Bottom - ((value - minimum) / span * plot.Height) : plot.Bottom;
        var zero = Y(0);
        if (minimum < 0)
        {
            context.DrawLine(new Pen(MutedBrush), new Point(0, Math.Round(zero) + 0.5), new Point(plot.Right, Math.Round(zero) + 0.5));
        }

        var slot = plot.Width / points.Count;
        var width = Math.Clamp(slot * 0.56, 1, 52);
        var labels = points.Select(point => Format(point.Label, 11, MutedBrush)).ToArray();
        var every = Math.Max(1, (int)Math.Ceiling((labels.Max(label => label.Width) + 10) / slot));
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
                using (context.PushOpacity(_active < 0 || _active == index ? 1 : 0.45))
                {
                    context.DrawRectangle(point.Emphasized ? EmphasisBrush : BarBrush, null, new RoundedRect(bar, above, above, below, below));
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
                context.DrawText(labels[index], new Point(left, plot.Bottom + 7));
            }
        }

        DrawReference(context, [.. points.Select((point, index) => point.Reference is { } value ? new Point((index + 0.5) * slot, Y(value)) : (Point?)null)]);

        if (_active >= 0 && _active < points.Count)
        {
            var text = Format(Reading(points[_active]), 13, TextBrush, FontWeight.SemiBold);
            var left = Math.Clamp(((_active + 0.5) * slot) - (text.Width / 2), 0, Math.Max(0, Bounds.Width - text.Width));
            context.DrawText(text, new Point(left, 4));
        }

        if (IsKeyboardFocusWithin)
        {
            context.DrawRectangle(new Pen(EmphasisBrush, 1.5), new Rect(Bounds.Size).Deflate(1), 4);
        }
    }

    /// <summary>Cada trecho sem lacunas vira uma curva. O último mês e o mês em leitura recebem um ponto.</summary>
    private void DrawReference(DrawingContext context, IReadOnlyList<Point?> line)
    {
        var halo = new Pen(SurfaceBrush, 5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        var stroke = new Pen(ReferenceBrush, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        for (var start = 0; start < line.Count; start++)
        {
            if (line[start] is null)
            {
                continue;
            }

            var end = start;
            while (end + 1 < line.Count && line[end + 1] is not null)
            {
                end++;
            }

            var run = Enumerable.Range(start, end - start + 1).Select(index => line[index]!.Value).ToArray();
            var curve = SmoothLine.Geometry(run);
            context.DrawGeometry(null, halo, curve);
            context.DrawGeometry(null, stroke, curve);
            start = end;
        }

        foreach (var index in new[] { line.Count - 1, _active }.Distinct())
        {
            if (index >= 0 && index < line.Count && line[index] is { } point)
            {
                context.DrawEllipse(ReferenceBrush, new Pen(SurfaceBrush, 2), point, 4.5, 4.5);
            }
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ChartPeer(this);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var count = Points?.Count ?? 0;
        Activate(count == 0 ? -1 : Math.Clamp((int)(e.GetPosition(this).X / Bounds.Width * count), 0, count - 1));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Activate(-1);
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        Activate(-1);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var count = Points?.Count ?? 0;
        int? next = e.Key switch
        {
            Key.Left => _active < 0 ? count - 1 : Math.Max(0, _active - 1),
            Key.Right => _active < 0 ? 0 : Math.Min(count - 1, _active + 1),
            Key.Home => 0,
            Key.End => count - 1,
            _ => null,
        };
        if (next is { } index && count > 0)
        {
            Activate(index);
            e.Handled = true;
        }
    }

    private void Activate(int index)
    {
        if (_active != index)
        {
            _active = index;
        }

        Describe();
        InvalidateVisual();
    }

    private static string Reading(ChartPoint point) =>
        $"{point.Label}, {point.Text}{(point.ReferenceText.Length > 0 ? $" (3 meses: {point.ReferenceText})" : "")}";

    private void Describe()
    {
        var active = _active >= 0 && Points is { } points && _active < points.Count ? $": {Reading(points[_active])}" : "";
        AutomationProperties.SetName(this, Title + active);
    }

    private FormattedText Format(string text, double size, IBrush? brush, FontWeight weight = FontWeight.Normal) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(TextElementFont, weight: weight), size, brush);

    private FontFamily TextElementFont => GetValue(Avalonia.Controls.Documents.TextElement.FontFamilyProperty);

    private sealed class ChartPeer(ColumnChart owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetClassNameCore() => nameof(ColumnChart);
    }
}
