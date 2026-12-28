using System.Globalization;
using System.Windows.Input;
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
/// <param name="Short">Valor arredondado, escrito junto à marca quando cabe.</param>
public sealed record ChartPoint(string Label, double? Value, string Text, bool Emphasized = false, double? Reference = null, string ReferenceText = "", string Short = "");

/// <summary>Série mensal com leitura do valor por mouse ou pelas setas do teclado.</summary>
public abstract class MonthChart : Control
{
    protected const double AxisHeight = 24;
    protected const double CalloutHeight = 30;
    private const double ReadingMargin = 6;

    public static readonly StyledProperty<IReadOnlyList<ChartPoint>?> PointsProperty =
        AvaloniaProperty.Register<MonthChart, IReadOnlyList<ChartPoint>?>(nameof(Points));
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<MonthChart, string>(nameof(Title), "");
    public static readonly StyledProperty<IBrush?> TextBrushProperty = AvaloniaProperty.Register<MonthChart, IBrush?>(nameof(TextBrush));
    public static readonly StyledProperty<IBrush?> MutedBrushProperty = AvaloniaProperty.Register<MonthChart, IBrush?>(nameof(MutedBrush));
    public static readonly StyledProperty<IBrush?> GridBrushProperty = AvaloniaProperty.Register<MonthChart, IBrush?>(nameof(GridBrush));

    /// <summary>Cor do fundo, que impede uma linha de transparecer na marca desenhada sobre ela.</summary>
    public static readonly StyledProperty<IBrush?> SurfaceBrushProperty = AvaloniaProperty.Register<MonthChart, IBrush?>(nameof(SurfaceBrush));

    /// <summary>Recebe a posição do mês escolhido por clique, Enter ou espaço. Sem ele, o gráfico só é lido.</summary>
    public static readonly StyledProperty<ICommand?> ChooseCommandProperty = AvaloniaProperty.Register<MonthChart, ICommand?>(nameof(ChooseCommand));

    static MonthChart()
    {
        AffectsRender<MonthChart>(PointsProperty, TextBrushProperty, MutedBrushProperty, GridBrushProperty, SurfaceBrushProperty);
        FocusableProperty.OverrideDefaultValue<MonthChart>(true);
        PointsProperty.Changed.AddClassHandler<MonthChart>((chart, _) => chart.Activate(-1));
        ChooseCommandProperty.Changed.AddClassHandler<MonthChart>((chart, e) => chart.Cursor = e.NewValue is null ? null : new Cursor(StandardCursorType.Hand));
        TitleProperty.Changed.AddClassHandler<MonthChart>((chart, _) => chart.Describe());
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

    public IBrush? SurfaceBrush
    {
        get => GetValue(SurfaceBrushProperty);
        set => SetValue(SurfaceBrushProperty, value);
    }

    public ICommand? ChooseCommand
    {
        get => GetValue(ChooseCommandProperty);
        set => SetValue(ChooseCommandProperty, value);
    }

    /// <summary>Mês em leitura; -1 quando não há nenhum.</summary>
    protected int Active { get; private set; } = -1;

    /// <summary>Texto do mês em leitura, também lido pelo leitor de tela.</summary>
    protected abstract string Reading(ChartPoint point);

    /// <summary>Mês sob uma posição horizontal.</summary>
    protected virtual int IndexAt(double x, int count) => (int)(x / Bounds.Width * count);

    protected void DrawReading(DrawingContext context, double center)
    {
        if (Points is { } points && Active >= 0 && Active < points.Count)
        {
            var text = Format(Reading(points[Active]), 13, TextBrush, FontWeight.SemiBold);
            var left = Math.Clamp(center - (text.Width / 2), ReadingMargin, Math.Max(ReadingMargin, Bounds.Width - text.Width - ReadingMargin));
            context.DrawText(text, new Point(left, 4));
        }
    }

    protected void DrawFocus(DrawingContext context, IBrush? brush)
    {
        if (IsKeyboardFocusWithin)
        {
            context.DrawRectangle(new Pen(brush, 1.5), new Rect(Bounds.Size).Deflate(1), 4);
        }
    }

    protected FormattedText Format(string text, double size, IBrush? brush, FontWeight weight = FontWeight.Normal) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(TextElementFont, weight: weight), size, brush);

    protected override AutomationPeer OnCreateAutomationPeer() => new ChartPeer(this);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var count = Points?.Count ?? 0;
        Activate(count == 0 ? -1 : Math.Clamp(IndexAt(e.GetPosition(this).X, count), 0, count - 1));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Points is { Count: > 0 } points && ChooseCommand is not null && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            e.Handled = true;
            Choose(Math.Clamp(IndexAt(e.GetPosition(this).X, points.Count), 0, points.Count - 1));
        }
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
        if (e.Key is Key.Enter or Key.Space && ChooseCommand is not null && Active >= 0 && Active < count)
        {
            e.Handled = true;
            Choose(Active);
            return;
        }

        int? next = e.Key switch
        {
            Key.Left => Active < 0 ? count - 1 : Math.Max(0, Active - 1),
            Key.Right => Active < 0 ? 0 : Math.Min(count - 1, Active + 1),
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

    private void Choose(int index)
    {
        if (ChooseCommand is { } command && command.CanExecute(index))
        {
            command.Execute(index);
        }
    }

    private void Activate(int index)
    {
        Active = index;
        Describe();
        InvalidateVisual();
    }

    private void Describe()
    {
        var active = Active >= 0 && Points is { } points && Active < points.Count ? $": {Reading(points[Active])}" : "";
        AutomationProperties.SetName(this, Title + active);
    }

    private FontFamily TextElementFont => GetValue(Avalonia.Controls.Documents.TextElement.FontFamilyProperty);

    private sealed class ChartPeer(MonthChart owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetClassNameCore() => Owner.GetType().Name;
    }
}
