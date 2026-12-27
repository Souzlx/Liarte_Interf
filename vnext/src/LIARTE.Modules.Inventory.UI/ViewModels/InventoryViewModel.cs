using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Design.Controls;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Inventory.UI.ViewModels;

/// <summary>Uma base anterior na lista.</summary>
/// <param name="Copy">Cópia.</param>
/// <param name="Zone">Fuso da tela.</param>
/// <param name="IsRepeated">Há outra base com a mesma data; só a hora da troca as distingue.</param>
public sealed record CopyRow(InventoryCopy Copy, TimeZoneInfo Zone, bool IsRepeated = false)
{
    public string Label => Copy.AsOf.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + (IsRepeated ? " · t" + Replaced[1..] : "");
    public string Replaced => "Trocada em " + TimeZoneInfo.ConvertTime(Copy.ReplacedAt, Zone).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
}

/// <summary>Tela Estoque: base aberta, filtros, abas, limites de alerta e exportação.</summary>
public sealed partial class InventoryViewModel : ObservableObject
{
    /// <summary>Depois disso a data da posição aparece como aviso: decidir com estoque de outro mês é um risco.</summary>
    private const int OldAfterDays = 31;

    private readonly IInventoryStore _store;
    private readonly IAlertPolicyStore _policies;
    private readonly ILogger<InventoryViewModel> _logger;
    private readonly TimeProvider _time;
    private CancellationTokenSource? _work;
    private InventoryData? _data;
    private AlertPolicy _policy;
    private bool _switchingSeries;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(HasPlainOpen), nameof(ShowsContent), nameof(ShowsMissing), nameof(ShowsEmpty), nameof(PositionDate), nameof(IsOld), nameof(HasFilters))]
    private InventoryPresentation? _view;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMissing))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _error = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSummary), nameof(ShowsPositions), nameof(ShowsProducts), nameof(ShowsComparison), nameof(ShowsAlerts), nameof(ShowsPeriod))]
    private int _section;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCopies), nameof(HasPlainOpen))]
    private IReadOnlyList<CopyRow> _copies = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChartPoints), nameof(ChartLatest), nameof(ShowsAverage), nameof(HistoryWarning))]
    private SeriesOption? _series;

    [ObservableProperty]
    private string _search = "";

    [ObservableProperty]
    private IReadOnlyList<PositionRow> _positions = [];

    [ObservableProperty]
    private IReadOnlyList<SortHeader> _headers = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AlertRows), nameof(AlertTotal), nameof(ShowsStale), nameof(ShowsCoverage), nameof(NoAlerts))]
    private int _alertKind;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StaleLabel), nameof(CoverageLabel), nameof(NoSaleLabel), nameof(AlertRows), nameof(AlertTotal), nameof(NoAlerts))]
    private StockAlerts? _alerts;

    private PositionColumn _sort = PositionColumn.Cost;
    private bool _descending = true;

    public InventoryViewModel(IInventoryStore store, IAlertPolicyStore policies, InventoryExportViewModel export, TimeProvider time, ILogger<InventoryViewModel> logger)
    {
        (_store, _policies, _time, _logger) = (store, policies, time, logger);
        _policy = policies.Load();
        Export = export;
        Period = new PeriodFilter(ApplyFiltersAsync);
        Products = new MultiSelectFilter("Produtos", ApplyFiltersAsync);
        Groups = new MultiSelectFilter("Grupos", ApplyFiltersAsync);
        Kinds = new MultiSelectFilter("Tipos", ApplyFiltersAsync);
        Branches = new MultiSelectFilter("Filiais", ApplyFiltersAsync);
        Warehouses = new MultiSelectFilter("Armazéns", ApplyFiltersAsync);
        Units = new MultiSelectFilter("Unidades", ApplyFiltersAsync);
        Classes = new MultiSelectFilter("Curva ABC", ApplyFiltersAsync);
        Recencies = new MultiSelectFilter("Última venda", ApplyFiltersAsync);
        Signs = new MultiSelectFilter("Saldo", ApplyFiltersAsync);
    }

    /// <summary>Pergunta qual base abrir; nulo quando o usuário desiste. Fornecido pela janela.</summary>
    public Func<Task<string?>>? AskSource { get; set; }

    public InventoryExportViewModel Export { get; }
    public ProductsViewModel Performance { get; } = new();
    public ComparisonViewModel Comparison { get; } = new();
    public PeriodFilter Period { get; }
    public MultiSelectFilter Products { get; }
    public MultiSelectFilter Groups { get; }
    public MultiSelectFilter Kinds { get; }
    public MultiSelectFilter Branches { get; }
    public MultiSelectFilter Warehouses { get; }
    public MultiSelectFilter Units { get; }
    public MultiSelectFilter Classes { get; }
    public MultiSelectFilter Recencies { get; }
    public MultiSelectFilter Signs { get; }

    public bool HasResult => View is not null;
    public bool HasError => Error.Length > 0;
    public bool HasFilters => View?.Analysis.Selection.HasFilters == true;
    public bool ShowsContent => View is { IsEmpty: false };
    public bool ShowsEmpty => View is { IsEmpty: true };
    public bool ShowsMissing => View is null && !IsLoading;
    public bool ShowsSummary => Section == 0;
    public bool ShowsPositions => Section == 1;
    public bool ShowsProducts => Section == 2;
    public bool ShowsComparison => Section == 3;
    public bool ShowsAlerts => Section == 4;

    /// <summary>A comparação tem os seus próprios meses.</summary>
    public bool ShowsPeriod => !ShowsComparison;
    public bool HasCopies => Copies.Count > 0;
    public bool HasPlainOpen => HasResult && !HasCopies;

    private int Age => View is { } view ? DateOnly.FromDateTime(_time.GetLocalNow().Date).DayNumber - view.Data.AsOf.DayNumber : 0;
    public bool IsOld => Age > OldAfterDays;
    public string PositionDate => View is not { } view ? ""
        : view.Data.AsOf.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + (IsOld ? $" · há {ExactNumbers.Format(Age)} dias" : "");

    public IReadOnlyList<SeriesOption> SeriesOptions => View?.Series ?? [];

    /// <summary>A lista troca com a consulta e a seleção vazia que ela emite nesse momento não é uma escolha.</summary>
    public SeriesOption? SelectedSeries
    {
        get => _switchingSeries ? null : Series;
        set => Series = value ?? Series;
    }

    public IReadOnlyList<ChartPoint> ChartPoints => View is { } view && Series is { } series ? view.Points(series) : [];
    public string ChartLatest => View is { } view && Series is { } series ? view.Latest(series) : "";
    public bool ShowsAverage => ChartPoints.Any(point => point.Reference is not null);
    public string HistoryWarning => Series is { Unit: null } ? View?.HistoryWarning ?? "" : "";

    public string StaleLabel => $"Parados ({ExactNumbers.Format(Alerts?.Stale.Count ?? 0)})";
    public string CoverageLabel => $"Cobertura baixa ({(Alerts is { HasCoverage: false } ? "—" : ExactNumbers.Format(Alerts?.LowCoverage.Count ?? 0))})";
    public string NoSaleLabel => $"Sem venda registrada ({ExactNumbers.Format(Alerts?.NoSale.Count ?? 0)})";
    public bool ShowsStale => AlertKind == 0;
    public bool ShowsCoverage => AlertKind == 1;
    public IReadOnlyList<AlertRow> AlertRows => View is { } view ? view.Alerts(CurrentAlerts) : [];
    public string AlertTotal => ExactNumbers.Real(CurrentAlerts.Aggregate(System.Numerics.BigInteger.Zero, (sum, item) => sum + item.Cost));
    public string NoAlerts => CurrentAlerts.Count > 0 ? "" : ShowsCoverage && Alerts is { HasCoverage: false } ? "Cobertura indisponível: as vendas não têm armazém" : "Nenhum alerta";

    private IReadOnlyList<StockAlert> CurrentAlerts => (AlertKind switch { 0 => Alerts?.Stale, 1 => Alerts?.LowCoverage, _ => Alerts?.NoSale }) ?? [];

    /// <summary>Limites em dias. Um campo vazio ou fora da faixa não muda o limite em uso.</summary>
    public decimal? StaleDays
    {
        get => _policy.StaleDays;
        set => ChangePolicy(value, days => new AlertPolicy(days, _policy.CoverageDays));
    }

    public decimal? CoverageDays
    {
        get => _policy.CoverageDays;
        set => ChangePolicy(value, days => new AlertPolicy(_policy.StaleDays, days));
    }

    public async Task InitializeAsync()
    {
        await WorkAsync(async cancellationToken =>
        {
            _data = await _store.LoadAsync(cancellationToken);
            return _data is null ? null : StockSelection.Default(_data);
        });
        await ShowCopiesAsync();
    }

    [RelayCommand]
    private async Task OpenBaseAsync()
    {
        if (AskSource is { } ask && await ask() is { } path)
        {
            await ReplaceAsync(cancellationToken => _store.ImportAsync(path, cancellationToken));
        }
    }

    [RelayCommand]
    private Task RestoreAsync(CopyRow copy) => ReplaceAsync(cancellationToken => _store.RestoreAsync(copy.Copy, cancellationToken));

    private async Task ReplaceAsync(Func<CancellationToken, Task<InventoryData>> replace)
    {
        await WorkAsync(async cancellationToken =>
        {
            var data = await replace(cancellationToken);
            _data = data;
            return StockSelection.Default(data);
        });
        await ShowCopiesAsync();
    }

    private async Task ShowCopiesAsync()
    {
        try
        {
            var copies = await _store.CopiesAsync(CancellationToken.None);
            Copies = [.. copies.Select(copy => new CopyRow(copy, _time.LocalTimeZone, copies.Count(other => other.AsOf == copy.AsOf) > 1))];
        }
        catch (Exception exception) when (exception is InventoryException or IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "As bases anteriores não puderam ser listadas.");
            Copies = [];
        }
    }

    [RelayCommand]
    private Task ClearFiltersAsync() => View is { } view ? RunAsync(new StockSelection(view.Analysis.Selection.Period)) : Task.CompletedTask;

    [RelayCommand]
    private void DismissError() => Error = "";

    [RelayCommand]
    private void Sort(PositionColumn column)
    {
        // Nomes começam em ordem alfabética e valores, do maior para o menor.
        _descending = _sort == column ? !_descending : column is PositionColumn.Quantity or PositionColumn.Cost or PositionColumn.LastSale or PositionColumn.Coverage or PositionColumn.Turnover or PositionColumn.Variation;
        _sort = column;
        ShowPositions();
    }

    partial void OnSearchChanged(string value) => ShowPositions();

    private Task ApplyFiltersAsync() => View is not { } view ? Task.CompletedTask : RunAsync(new StockSelection(Period.Value ?? view.Analysis.Selection.Period)
    {
        Products = Products.Values,
        Groups = Groups.Values,
        Kinds = Kinds.Values,
        Branches = Branches.Values,
        Warehouses = Warehouses.Values,
        Units = Units.Values,
        Classes = [.. Classes.Values.Select(Enum.Parse<AbcClass>)],
        Recencies = [.. Recencies.Values.Select(Enum.Parse<SaleRecency>)],
        Signs = [.. Signs.Values.Select(Enum.Parse<BalanceSign>)],
    });

    private Task RunAsync(StockSelection selection) => WorkAsync(_ => Task.FromResult<StockSelection?>(selection));

    /// <summary>Um trabalho por vez: o pedido mais novo cancela o anterior, e só o último chega à tela.</summary>
    private async Task WorkAsync(Func<CancellationToken, Task<StockSelection?>> prepare)
    {
        if (_work is { } previous)
        {
            await previous.CancelAsync();
        }

        using var work = _work = new CancellationTokenSource();
        IsLoading = true;
        try
        {
            var selection = await prepare(work.Token);
            if (selection is not null && _data is { } data)
            {
                var (policy, window) = (_policy, Performance.Window);
                var (view, alerts, history, performance) = await Task.Run(() =>
                {
                    var analysis = InventoryAnalyzer.Analyze(data, selection, work.Token);
                    var history = new StockHistory(data, analysis, data.Coverage, work.Token);
                    return (new InventoryPresentation(data, analysis), StockAlerts.Evaluate(analysis, policy), history, history.Performance(selection.Period.End, window, work.Token));
                }, work.Token);
                if (_work == work)
                {
                    Error = "";
                    Performance.Use(view, history, performance);
                    Comparison.Use(view, history);
                    Show(view, policy == _policy ? alerts : StockAlerts.Evaluate(view.Analysis, _policy));
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (InventoryException exception)
        {
            _logger.LogWarning(exception, "A operação do estoque não foi concluída.");
            if (_work == work)
            {
                Error = exception.Message;
            }
        }
        finally
        {
            if (_work == work)
            {
                (_work, IsLoading) = (null, false);
            }
        }
    }

    private void Show(InventoryPresentation view, StockAlerts alerts)
    {
        var series = view.Series.FirstOrDefault(option => option == Series) ?? view.Series[0];
        _switchingSeries = true;
        OnPropertyChanged(nameof(SelectedSeries));
        View = view;
        OnPropertyChanged(nameof(SeriesOptions));
        Series = series;
        _switchingSeries = false;
        foreach (var name in new[] { nameof(SelectedSeries), nameof(ChartPoints), nameof(ChartLatest), nameof(ShowsAverage), nameof(HistoryWarning) })
        {
            OnPropertyChanged(name);
        }

        Alerts = alerts;
        ShowPositions();
        UpdateFilters(view);
        Export.Use(() => new StockReport(view.Data, view.Analysis, Alerts!, Performance.Report!, Comparison.All()));
    }

    private void UpdateFilters(InventoryPresentation view)
    {
        var (data, selection) = (view.Data, view.Analysis.Selection);
        Period.Update(data.Coverage, selection.Period);
        Products.Update(data.Products.OrderBy(product => product.Name, StringComparer.CurrentCultureIgnoreCase).Select(product => new FilterOption(product.Code, $"{product.Name} · {product.Code}")), selection.Products);
        Groups.Update(Distinct(data.Products.Select(product => product.Group)), selection.Groups);
        Kinds.Update(Distinct(data.Products.Select(product => product.Kind)), selection.Kinds);
        Branches.Update(data.Balances.Select(balance => balance.Branch).Distinct().Select(code => new FilterOption(code, view.Branch(code))).OrderBy(option => option.Label, StringComparer.CurrentCultureIgnoreCase), selection.Branches);
        Warehouses.Update(data.Balances.Select(balance => balance.Warehouse).Distinct().Select(code => new FilterOption(code, view.Warehouse(code))).OrderBy(option => option.Label, StringComparer.CurrentCultureIgnoreCase), selection.Warehouses);
        Units.Update(Distinct(data.Balances.Select(balance => balance.Unit)), selection.Units);
        Classes.Update(new[] { AbcClass.A, AbcClass.B, AbcClass.C, AbcClass.None }.Select(value => new FilterOption(value.ToString(), StockText.Of(value))), Names(selection.Classes));
        Recencies.Update(Enum.GetValues<SaleRecency>().Select(value => new FilterOption(value.ToString(), StockText.Of(value))), Names(selection.Recencies));
        Signs.Update(Enum.GetValues<BalanceSign>().Select(value => new FilterOption(value.ToString(), StockText.Of(value))), Names(selection.Signs));

        static IEnumerable<FilterOption> Distinct(IEnumerable<string> values) =>
            values.Distinct(StringComparer.Ordinal).Order(StringComparer.CurrentCultureIgnoreCase).Select(value => new FilterOption(value, value));

        static string[] Names<T>(IReadOnlyList<T> values)
            where T : struct, Enum => [.. values.Select(value => value.ToString())];
    }

    private void ShowPositions()
    {
        Positions = View?.Positions(Search, _sort, _descending) ?? [];
        Headers = SortHeader.Create(_sort, _descending, SortCommand,
        [
            (PositionColumn.Product, "Produto", false), (PositionColumn.Code, "Código", false), (PositionColumn.Branch, "Filial", false), (PositionColumn.Warehouse, "Armazém", false),
            (PositionColumn.Quantity, "Quantidade", true), (PositionColumn.Cost, "Custo", true), (PositionColumn.Class, "ABC", false), (PositionColumn.LastSale, "Última venda", true),
            (PositionColumn.Coverage, "Cobertura", true), (PositionColumn.Turnover, "Giro", true), (PositionColumn.Variation, "Variação", true),
        ]);
    }

    private void ChangePolicy(decimal? value, Func<int, AlertPolicy> create)
    {
        if (value is not (>= AlertPolicy.Minimum and <= AlertPolicy.Maximum) || create((int)value) is var policy && policy == _policy)
        {
            return;
        }

        _policy = policy;
        _policies.Save(policy);
        OnPropertyChanged(nameof(StaleDays));
        OnPropertyChanged(nameof(CoverageDays));
        if (View is { } view)
        {
            Alerts = StockAlerts.Evaluate(view.Analysis, policy);
        }
    }
}
