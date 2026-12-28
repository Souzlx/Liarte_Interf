using System.Numerics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Core;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.UI.ViewModels;
using LIARTE.Modules.Inventory.Domain;
using LIARTE.Modules.Inventory.UI.ViewModels;
using LIARTE.Modules.UI.ViewModels;
using Microsoft.Extensions.Logging;

namespace LIARTE.Desktop.ViewModels;

/// <summary>Número da faixa do Início e a tela que ele abre.</summary>
public sealed record HomeFigure(Indicator Figure, IRelayCommand Command, object? Parameter = null);

/// <summary>Aviso do estoque: quantos itens, de quê e a lista que ele abre.</summary>
public sealed record StockNotice(int Kind, string Count, string Text, string Detail, bool IsActive);

/// <summary>Início: o último mês das importações, os preços que mudaram, as origens e os avisos do estoque inteiro. Os filtros das outras telas não o alteram.</summary>
public sealed partial class HomeViewModel : ObservableObject
{
    private const int Months = 12;
    private readonly IImportReader _reader;
    private readonly ILogger<HomeViewModel> _logger;
    private CancellationTokenSource? _query;
    private MonthRange? _coverage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMonth), nameof(HasNoData), nameof(Title), nameof(Figures))]
    [NotifyCanExecuteChangedFor(nameof(PreviousMonthCommand), nameof(NextMonthCommand))]
    private MonthPresentation? _month;

    public HomeViewModel(IImportReader reader, ImportsViewModel imports, InventoryViewModel inventory, ILogger<HomeViewModel> logger)
    {
        (_reader, _logger) = (reader, logger);
        Inventory = inventory;
        Imports = imports;
        imports.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ImportsViewModel.IsLoading) or nameof(ImportsViewModel.EmptyTitle))
            {
                OnPropertyChanged(nameof(HasNoData));
            }
        };
        inventory.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(InventoryViewModel.Whole) or nameof(InventoryViewModel.ShowsMissing))
            {
                OnPropertyChanged(nameof(Figures));
                OnPropertyChanged(nameof(Notices));
                OnPropertyChanged(nameof(HasNotices));
            }
        };
    }

    /// <summary>Abre Importações neste recorte, com o gráfico em uma métrica.</summary>
    public event Action<Selection, ChartMetric>? SelectionRequested;

    /// <summary>Abre a página de um produto nos mesmos meses.</summary>
    public event Action<string, MonthRange>? ProductRequested;

    /// <summary>Abre o Estoque; com um número, a lista de alertas correspondente.</summary>
    public event Action<int?>? InventoryRequested;

    public ImportsViewModel Imports { get; }
    public InventoryViewModel Inventory { get; }
    public bool HasMonth => Month is not null;
    public bool HasNoData => Month is null && !Imports.IsLoading && _query is null;
    public string Title => Month?.Title ?? "Início";

    public IReadOnlyList<HomeFigure> Figures =>
    [
        .. (Month?.Band ?? []).Zip([ChartMetric.Value, ChartMetric.Weight, ChartMetric.Price], (figure, metric) => new HomeFigure(figure, OpenMonthCommand, metric)),
        new HomeFigure(
            Inventory.Whole is { View: var stock } ? new Indicator("Estoque", stock.Hero.Value, Inventory.PositionDate, stock.Hero.Exact) : new Indicator("Estoque", "—", Inventory.ShowsMissing ? "Sem base" : ""),
            OpenInventoryCommand),
    ];

    public bool HasNotices => Inventory.Whole is not null;
    public IReadOnlyList<StockNotice> Notices => Inventory.Whole is not { Alerts: var alerts } ? [] :
    [
        Notice(0, alerts.Stale, $"Itens parados há mais de {alerts.Policy.StaleDays} dias"),
        alerts.HasCoverage ? Notice(1, alerts.LowCoverage, "Itens com cobertura baixa") : new StockNotice(1, "—", "Cobertura indisponível", "", false),
        Notice(2, alerts.NoSale, "Itens sem venda registrada"),
    ];

    private static StockNotice Notice(int kind, IReadOnlyList<StockAlert> items, string text) => new(
        kind, ExactNumbers.Format(items.Count), text, items.Count == 0 ? "" : ExactNumbers.CompactReal(items.Aggregate(BigInteger.Zero, (sum, item) => sum + item.Cost)), items.Count > 0);

    private bool CanGoBack => Month is { } shown && _coverage is { } coverage && shown.Month > coverage.Start;
    private bool CanGoForward => Month is { } shown && _coverage is { } coverage && shown.Month < coverage.End;

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private Task PreviousMonthAsync() => LoadAsync(Month!.Month.Add(-1));

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private Task NextMonthAsync() => LoadAsync(Month!.Month.Add(1));

    [RelayCommand]
    private void OpenMonth(ChartMetric metric) => SelectionRequested?.Invoke(Month!.Selection(), metric);

    [RelayCommand]
    private void OpenOrigin(MonthOriginRow origin) => SelectionRequested?.Invoke(Month!.Selection(origin.Country), ChartMetric.Value);

    [RelayCommand]
    private void OpenProduct(PriceRow row) => ProductRequested?.Invoke(row.Code, Month!.Result.Selection.Period);

    [RelayCommand]
    private void OpenInventory() => InventoryRequested?.Invoke(null);

    [RelayCommand]
    private void OpenNotice(StockNotice notice) => InventoryRequested?.Invoke(notice.Kind);

    /// <summary>Lê o último mês da base local quando ela mudou; do contrário, deixa a tela como está.</summary>
    public async Task RefreshAsync()
    {
        try
        {
            var active = await _reader.GetActiveRevisionAsync(CancellationToken.None);
            if (active is null)
            {
                (_coverage, Month) = (null, null);
            }
            else if (active.Digest != Month?.Result.Revision.Digest)
            {
                await LoadAsync(null);
            }
        }
        catch (ImportStoreException exception)
        {
            _logger.LogWarning(exception, "O Início não pôde ler a revisão ativa.");
        }
    }

    /// <summary>Lê os doze meses que terminam no mês pedido, ou no último da base.</summary>
    private async Task LoadAsync(Month? end)
    {
        if (_query is { } previous)
        {
            await previous.CancelAsync();
        }

        using var query = _query = new CancellationTokenSource();
        try
        {
            if ((await _reader.GetActiveRevisionAsync(query.Token))?.Coverage is not { } coverage)
            {
                return;
            }

            var last = end is { } month && coverage.Contains(new MonthRange(month, month)) ? month : coverage.End;
            var first = last.Index - coverage.Start.Index >= Months - 1 ? last.Add(1 - Months) : coverage.Start;
            var selection = new Selection { Period = new MonthRange(first, last), PageSize = Selection.PageSizes[0] };
            var result = await _reader.QueryAsync(selection, null, query.Token);
            var shown = await Task.Run(() => new MonthPresentation(result), query.Token);
            if (_query == query)
            {
                (_coverage, Month) = (coverage, shown);
            }
        }
        catch (OperationCanceledException)
        {
            // Outro mês foi pedido no lugar.
        }
        catch (Exception exception) when (exception is CoverageUnavailableException or ImportStoreException or ImportContractException)
        {
            _logger.LogWarning("O Início não foi lido: {Message}", exception.Message);
        }
        finally
        {
            if (_query == query)
            {
                _query = null;
                OnPropertyChanged(nameof(HasNoData));
            }
        }
    }
}
