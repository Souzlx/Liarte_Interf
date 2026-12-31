using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Design.Controls;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.UI.ViewModels;

/// <summary>O painel ao lado da conversa, com o recorte da última resposta que trouxe números.</summary>
public sealed partial class OverviewViewModel(Overview overview, ExchangeViewModel exchange) : ObservableObject
{
    private const int ShortList = 5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Lines), nameof(MoreLabel))]
    private bool _isExpanded;

    public ExchangeViewModel Exchange { get; } = exchange;
    public string Title => overview.Title;
    public string Period => overview.Period;
    public bool HasAmounts => overview.Amounts is not null;
    public string AmountsTitle => overview.Amounts?.Title ?? "";
    public IReadOnlyList<ChartPoint> Amounts { get; } = Draw(overview.Amounts, overview.Focus);

    /// <summary>Sem nenhum peso no período não há preço a desenhar.</summary>
    public bool HasPrices => overview.Prices?.Points.Any(point => point.Value is not null) == true;
    public string PricesTitle => overview.Prices?.Title ?? "";
    public IReadOnlyList<ChartPoint> Prices { get; } = Draw(overview.Prices, focus: null);
    public string LastPrice => overview.Prices?.Points[^1] is { Value: not null } last ? last.Text.Replace("US$ ", "", StringComparison.Ordinal) : "";
    public bool HasLines => overview.Rows.Count > 0;
    public string ListTitle => overview.ListTitle;
    public IReadOnlyList<AnswerLine> Lines => [.. overview.Rows.Take(IsExpanded ? overview.Rows.Count : ShortList).Select(row => new AnswerLine(
        row.Label, row.Value, row.Detail, row.Percentage?.ToPlotValue() ?? 0, row.Percentage is not null))];
    public bool HasMore => overview.Rows.Count > ShortList;
    public string MoreLabel => IsExpanded ? "Ver menos"
        : overview.Count > overview.Rows.Count ? $"Ver {overview.Rows.Count} de {overview.Count} {overview.Noun}"
        : $"Ver {(overview.Noun is "produtos" or "municípios" ? "os" : "as")} {overview.Count} {overview.Noun}";
    public bool CanOpen => Exchange.CanOpen;

    [RelayCommand]
    private void Expand() => IsExpanded = !IsExpanded;

    private static IReadOnlyList<ChartPoint> Draw(OverviewSeries? series, MonthRange? focus) => [.. (series?.Points ?? []).Select(
        point => new ChartPoint(point.Month.ShortLabel, point.Value?.ToPlotValue(), point.Text, focus?.Contains(point.Month) == true))];
}
