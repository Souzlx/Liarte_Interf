using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Design.Controls;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Menus de Importações que um atalho pode abrir.</summary>
public enum ImportsMenu
{
    SaveQuery,
    Export,
}

/// <summary>
/// Consulta de Importações. Cada pedido novo cancela o anterior, e um resultado só é exibido se ainda
/// for o último pedido. Em falha ou cancelamento, o último resultado aceito permanece na tela.
/// </summary>
public sealed partial class ImportsViewModel : ObservableObject, IAsyncDisposable
{
    private readonly IImportReader _reader;
    private readonly IQuerySessionStore _session;
    private readonly ISavedQueryStore _savedQueries;
    private readonly ILogger<ImportsViewModel> _logger;
    private CancellationTokenSource? _query;
    private Selection? _requested;
    private RevisionInfo? _revision;
    private bool _isSwitchingMetrics;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(ShowsCoverageMissing), nameof(ShowsFirstLoading), nameof(ShowsContent))]
    private ResultPresentation? _view;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsCoverageMissing), nameof(ShowsFirstLoading), nameof(ShowsRefreshing))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(ShowsCoverageMissing))]
    private string _error = "";

    /// <summary>A sincronização ativou outra revisão depois desta consulta.</summary>
    [ObservableProperty]
    private bool _isOutdated;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSummary), nameof(ShowsPurchases), nameof(ShowsRecords))]
    private int _section;

    [ObservableProperty]
    private bool _isMunicipal;

    [ObservableProperty]
    private string _baseSummary = "Base geral · CIF";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChartPoints), nameof(ChartTitle), nameof(ChartSummary), nameof(HasChartReference), nameof(SelectedMetric))]
    private ChartMetric _metric;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChartHeight), nameof(ExpandLabel))]
    private bool _isChartExpanded;

    [ObservableProperty]
    private string _copyLabel = "Copiar";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsChart), nameof(ValuesToggleLabel), nameof(HasChartReference))]
    private bool _showsValues;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OriginRows))]
    private OriginOrder _originOrder;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OriginRows))]
    private bool _relevantOriginsOnly;

    /// <summary>O Resumo lista todas as origens em vez das maiores e a soma do resto.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OriginShares), nameof(ShowsOtherOrigins), nameof(OriginsToggleLabel))]
    private bool _showsAllOrigins;

    /// <summary>Preço por origem lista todas em vez das maiores.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OriginPrices), nameof(PricesToggleLabel))]
    private bool _showsAllPrices;

    [ObservableProperty]
    private string _search = "";

    [ObservableProperty]
    private int _pageSize = 50;

    [ObservableProperty]
    private bool _hasFilters;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmptyTitle))]
    private bool _isAcquiring;

    [ObservableProperty]
    private double _acquisitionProgress;

    /// <summary>Etapa da primeira carga ou o motivo de ela não ter terminado.</summary>
    [ObservableProperty]
    private string _emptyMessage = "";

    public ImportsViewModel(IImportReader reader, IQuerySessionStore session, ISavedQueryStore savedQueries, SavedQueriesViewModel saved, ExportViewModel export, ILogger<ImportsViewModel> logger)
    {
        Export = export;
        Saved = saved;
        saved.OpenRequested += query => _ = OpenSavedAsync(query);
        _savedQueries = savedQueries;
        _reader = reader;
        _session = session;
        _logger = logger;
        Period = new PeriodFilter(ApplyFiltersAsync);
        Products = new MultiSelectFilter("Produtos", ApplyFiltersAsync);
        Countries = new MultiSelectFilter("Origens", ApplyFiltersAsync);
        States = new MultiSelectFilter("UF", ApplyFiltersAsync);
        Places = new MultiSelectFilter("URF", ApplyFiltersAsync);
    }

    /// <summary>Pedido de nova tentativa quando ainda não há base. A tela não conhece a sincronização.</summary>
    public event Action? UpdateRequested;

    /// <summary>Um atalho pediu um menu da tela.</summary>
    public event Action<ImportsMenu>? MenuRequested;

    public ExportViewModel Export { get; }
    public SavedQueriesViewModel Saved { get; }

    /// <summary>Coloca um texto na área de transferência. Fornecido pela janela.</summary>
    public Func<string, Task>? CopyText { get; set; }

    public PeriodFilter Period { get; }
    public MultiSelectFilter Products { get; }
    public MultiSelectFilter Countries { get; }
    public MultiSelectFilter States { get; }
    public MultiSelectFilter Places { get; }
    public IReadOnlyList<int> PageSizes => Selection.PageSizes;
    public IReadOnlyList<MetricOption> Metrics => View?.Metrics ?? [];

    /// <summary>A lista troca com a base e a seleção vazia que ela emite nesse momento não é uma escolha.</summary>
    public MetricOption? SelectedMetric
    {
        get => _isSwitchingMetrics ? null : Metrics.FirstOrDefault(option => option.Metric == Metric);
        set => Metric = value?.Metric ?? Metric;
    }

    public IReadOnlyList<string> OriginOrders { get; } = ["Maior peso", "Menor preço por kg", "Maior valor"];

    public bool HasResult => View is not null;
    public bool HasError => Error.Length > 0;
    public bool ShowsContent => View is { IsEmpty: false };
    public string EmptyTitle => IsAcquiring ? "Baixando dados" : "Sem dados";
    public bool ShowsCoverageMissing => View is null && !IsLoading && !HasError;
    public bool ShowsFirstLoading => View is null && IsLoading;
    public bool ShowsRefreshing => View is not null && IsLoading;
    public bool ShowsSummary => Section == 0;
    public bool ShowsPurchases => Section == 1;
    public bool ShowsRecords => Section == 2;
    public bool ShowsChart => !ShowsValues;
    public string ValuesToggleLabel => ShowsValues ? "Ver gráfico" : "Ver valores";
    public IReadOnlyList<ChartPoint> ChartPoints => View?.Series(Metric) ?? [];
    public string ChartTitle => $"Evolução mensal, {SelectedMetric?.Label}";
    public ChartSummary? ChartSummary => View?.Summary(Metric);
    public bool HasChartReference => ShowsChart && ChartSummary?.Reference.Length > 0;
    public double ChartHeight => IsChartExpanded ? 520 : 268;
    public string ExpandLabel => IsChartExpanded ? "Reduzir" : "Ampliar";
    public IReadOnlyList<OriginRow> OriginRows => View?.Origins(OriginOrder, RelevantOriginsOnly) ?? [];
    public IReadOnlyList<OriginShare> OriginShares => (ShowsAllOrigins ? View?.AllOrigins : View?.MainOrigins) ?? [];
    public bool HasOtherOrigins => View?.OtherOrigins is not null;
    public bool ShowsOtherOrigins => HasOtherOrigins && !ShowsAllOrigins;
    public string OriginsToggleLabel => ShowsAllOrigins ? "Ver menos" : "Ver todas";
    public IReadOnlyList<OriginPrice> OriginPrices => (ShowsAllPrices ? View?.Comparison.AllPrices : View?.Comparison.MainPrices) ?? [];
    public string PricesToggleLabel => ShowsAllPrices ? "Ver menos" : "Ver todas";
    public string RecordWidths => View?.HasCosts != false ? "68,1.6*,82,44,1.1*,1.4*,122,98,88,122,98,74" : "72,2*,64,44,1.1*,1.8*,140,120,96";
    public IReadOnlyList<SortHeader> Headers { get; private set; } = [];
    public bool CanGoBack => View is { Result.Records.Page: > 1 };
    public bool CanGoForward => View is { } view && view.Result.Records.Page < view.Result.Records.Pages;
    public string PageLabel => View is { } view ? $"Página {view.Result.Records.Page} de {view.Result.Records.Pages}" : "";

    /// <summary>Lê a base local e refaz a última consulta aceita. Não acessa a rede.</summary>
    public async Task InitializeAsync()
    {
        // Desde já: sem isso a tela afirmaria "sem dados" enquanto a sessão é lida.
        IsLoading = true;
        var (last, queries) = await Task.Run(() => (_session.Load(), _savedQueries.Load()));
        Saved.Load(queries);
        await RunAsync(last);
    }

    /// <summary>Andamento da carga. Só aparece enquanto não há dados para mostrar.</summary>
    public void ReportAcquisition(bool running, SyncProgress? progress, string failure)
    {
        IsAcquiring = running;
        AcquisitionProgress = (progress?.Fraction ?? 0) * 100;
        EmptyMessage = running ? progress?.Message ?? "" : failure;
    }

    [RelayCommand]
    private void RequestUpdate() => UpdateRequested?.Invoke();

    /// <summary>Chamado quando a sincronização termina; não troca números que o usuário esteja lendo.</summary>
    public async Task OnRevisionMayHaveChangedAsync()
    {
        try
        {
            var active = await _reader.GetActiveRevisionAsync(CancellationToken.None);
            if (active is null || IsLoading)
            {
                return;
            }

            if (View is null)
            {
                await InitializeAsync();
            }
            else
            {
                IsOutdated = active.Digest != View.Result.Revision.Digest;
            }
        }
        catch (ImportStoreException exception)
        {
            _logger.LogWarning(exception, "Não foi possível verificar a revisão ativa.");
        }
    }

    /// <summary>Chamado depois de restaurar uma cópia: a revisão da tela pode não existir mais, então a troca é imediata.</summary>
    public async Task OnDatabaseReplacedAsync()
    {
        var selection = View?.Result.Selection;
        if (selection is not null && await ActiveCoverageAsync() is { } coverage && !coverage.Contains(selection.Period))
        {
            selection = selection with { Period = PeriodFilter.Default(coverage), Page = 1 };
        }

        await RunAsync(selection);
    }

    /// <summary>Abre um recorte pedido por outra tela.</summary>
    public Task OpenAsync(Selection selection, bool showsRecords)
    {
        Section = showsRecords ? 2 : 0;
        return RunAsync(selection with { PageSize = PageSize, Page = 1 });
    }

    public void RequestMenu(ImportsMenu menu) => MenuRequested?.Invoke(menu);

    /// <summary>O período é calculado com a cobertura de agora, que pode ser maior que a da tela. Sem ela, a consulta mostra o erro.</summary>
    private async Task OpenSavedAsync(SavedQuery query)
    {
        var selection = await ActiveCoverageAsync() is { } coverage ? query.Resolve(coverage) : query.Selection;
        await RunAsync(selection with { PageSize = PageSize });
    }

    [RelayCommand]
    private Task RetryAsync() => RunAsync(_requested ?? View?.Result.Selection);

    /// <summary>Consulta a revisão mais recente. Quem acompanhava o último mês passa a ver o novo último mês.</summary>
    [RelayCommand]
    private async Task ReloadAsync()
    {
        var selection = View?.Result.Selection;
        if (selection is not null && View is { } view && view.Result.Revision.Coverage.End == selection.Period.End
            && await ActiveCoverageAsync() is { } coverage && coverage.End > selection.Period.End)
        {
            var shift = coverage.End.Index - selection.Period.End.Index;
            var start = selection.Period.Start == view.Result.Revision.Coverage.Start ? selection.Period.Start : selection.Period.Start.Add(shift);
            selection = selection with { Period = new MonthRange(start, coverage.End), Page = 1 };
        }

        await RunAsync(selection);
    }

    [RelayCommand(CanExecute = nameof(IsLoading))]
    private void Cancel() => _query?.Cancel();

    [RelayCommand]
    private Task ClearFiltersAsync() => View is null ? Task.CompletedTask : RunAsync(View.Result.Selection with
    {
        Codes = [],
        Countries = [],
        States = [],
        Places = [],
        Search = "",
        Page = 1,
    });

    [RelayCommand]
    private Task SelectBaseAsync(ImportBase importBase)
    {
        if (View is null || View.Result.Selection.Base == importBase)
        {
            return Task.CompletedTask;
        }

        // Códigos e locais têm significados diferentes em cada base; levar o filtro produziria outro recorte.
        var current = View.Result.Selection;
        return RunAsync(current with
        {
            Base = importBase,
            Codes = [],
            Places = [],
            Page = 1,
            Sort = current.Sort is SortColumn.Freight or SortColumn.Insurance or SortColumn.Cif ? SortColumn.Fob : current.Sort,
        });
    }

    [RelayCommand]
    private Task SortAsync(SortColumn column)
    {
        if (View is null)
        {
            return Task.CompletedTask;
        }

        var current = View.Result.Selection;
        var descending = current.Sort == column ? !current.Descending : column >= SortColumn.Fob;
        return RunAsync(current with { Sort = column, Descending = descending, Page = 1 });
    }

    [RelayCommand]
    private Task SearchRecordsAsync() => View is null ? Task.CompletedTask : RunAsync(View.Result.Selection with { Search = Search.Trim(), Page = 1 });

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private Task PreviousPageAsync() => MoveAsync(-1);

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private Task NextPageAsync() => MoveAsync(1);

    [RelayCommand]
    private void ToggleValues() => ShowsValues = !ShowsValues;

    [RelayCommand]
    private void ToggleOrigins() => ShowsAllOrigins = !ShowsAllOrigins;

    [RelayCommand]
    private void TogglePrices() => ShowsAllPrices = !ShowsAllPrices;

    [RelayCommand]
    private void ToggleChartSize() => IsChartExpanded = !IsChartExpanded;

    [RelayCommand]
    private async Task CopyChartAsync()
    {
        if (View is not { } view || CopyText is not { } copy)
        {
            return;
        }

        await copy(view.Table(Metric));
        CopyLabel = "Copiado";
        await Task.Delay(TimeSpan.FromSeconds(2));
        CopyLabel = "Copiar";
    }

    partial void OnPageSizeChanged(int value)
    {
        if (View is { } view && view.Result.Selection.PageSize != value)
        {
            _ = RunAsync(view.Result.Selection with { PageSize = value, Page = 1 });
        }
    }

    partial void OnViewChanged(ResultPresentation? value)
    {
        if (value is null)
        {
            return;
        }

        var selection = value.Result.Selection;
        Export.Use(value.Result);
        if (value.Metrics.All(option => option.Metric != Metric))
        {
            Metric = ChartMetric.Value;
        }

        Headers = BuildHeaders(selection, value.HasCosts);
        // O seletor precisa passar por vazio: com a lista nova, ele ignora um valor que julga já ter recebido.
        _isSwitchingMetrics = true;
        OnPropertyChanged(nameof(SelectedMetric));
        OnPropertyChanged(nameof(Metrics));
        _isSwitchingMetrics = false;
        foreach (var name in new[] { nameof(SelectedMetric), nameof(ChartPoints), nameof(ChartTitle), nameof(ChartSummary), nameof(HasChartReference), nameof(OriginRows), nameof(OriginShares), nameof(HasOtherOrigins), nameof(ShowsOtherOrigins), nameof(OriginPrices), nameof(RecordWidths), nameof(Headers), nameof(PageLabel) })
        {
            OnPropertyChanged(new PropertyChangedEventArgs(name));
        }

        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
    }

    private Task MoveAsync(int offset) =>
        RunAsync(View!.Result.Selection with { Page = View.Result.Records.Page + offset });

    private Task ApplyFiltersAsync() => View is null ? Task.CompletedTask : RunAsync(View.Result.Selection with
    {
        Period = Period.Value!,
        Codes = Products.Values,
        Countries = Countries.Values,
        States = States.Values,
        Places = Places.Values,
        Page = 1,
    });

    private async Task<MonthRange?> ActiveCoverageAsync()
    {
        try
        {
            return (await _reader.GetActiveRevisionAsync(CancellationToken.None))?.Coverage;
        }
        catch (ImportStoreException exception)
        {
            _logger.LogWarning(exception, "Não foi possível ler a cobertura ativa.");
            return null;
        }
    }

    private async Task RunAsync(Selection? selection)
    {
        if (_query is { } previous)
        {
            await previous.CancelAsync();
        }

        var query = _query = new CancellationTokenSource();
        _requested = selection;
        IsLoading = true;
        Error = "";
        try
        {
            var revision = await _reader.GetActiveRevisionAsync(query.Token);
            if (revision is null)
            {
                return;
            }

            // Uma sessão antiga pode pedir meses que esta base não cobre; o padrão é mostrado no lugar.
            if (selection is null || (View is null && !revision.Coverage.Contains(selection.Period)))
            {
                selection = new Selection { Period = PeriodFilter.Default(revision.Coverage) };
            }

            var result = await _reader.QueryAsync(selection, null, query.Token);
            var options = await _reader.GetOptionsAsync(result.Selection.Period, result.Selection.Base, query.Token);
            var view = await Task.Run(() => new ResultPresentation(result), query.Token);
            if (_query != query)
            {
                return;
            }

            _revision = result.Revision;
            IsOutdated = false;
            ShowFilters(result.Selection, options);
            View = view;
            // Uma de cada vez: a gravação de uma consulta antiga não pode terminar depois da mais nova.
            _saving = _saving.ContinueWith(_ => SaveSession(result.Selection with { Page = result.Records.Page }), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
        catch (OperationCanceledException)
        {
            RestoreFilters(query);
        }
        catch (Exception exception) when (exception is CoverageUnavailableException or ImportStoreException or ImportContractException or ArgumentException)
        {
            if (_query == query)
            {
                Error = exception.Message;
                RestoreFilters(query);
            }

            _logger.LogWarning("Consulta não concluída: {Message}", exception.Message);
        }
        finally
        {
            if (_query == query)
            {
                IsLoading = false;
            }
        }
    }

    private Task _saving = Task.CompletedTask;

    /// <summary>Fechar espera a última consulta ser guardada.</summary>
    public ValueTask DisposeAsync() => new(_saving);

    private void SaveSession(Selection selection)
    {
        try
        {
            _session.Save(selection);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "A última consulta não pôde ser guardada.");
        }
    }

    private FilterOptions? _options;

    private void RestoreFilters(CancellationTokenSource query)
    {
        if (_query == query && View is { } view && _options is { } options)
        {
            ShowFilters(view.Result.Selection, options);
        }
    }

    private void ShowFilters(Selection selection, FilterOptions options)
    {
        _options = options;
        IsMunicipal = selection.Base == ImportBase.Municipal;
        BaseSummary = IsMunicipal ? "Base municipal" : "Base geral";
        Period.Update(_revision!.Coverage, selection.Period);
        Products.Title = IsMunicipal ? "Posições SH4" : "Produtos";
        Products.Update(options.Codes.Select(option => new FilterOption(option.Code, $"{option.Code} · {option.Name}")), selection.Codes);
        Countries.Update(options.Countries.Select(country => new FilterOption(country, country)), selection.Countries);
        States.Update(options.States.Select(state => new FilterOption(state, state)), selection.States);
        Places.Title = IsMunicipal ? "Municípios" : "URF";
        Places.Update(options.Places.Select(place => new FilterOption(place, place)), selection.Places);
        Search = selection.Search;
        PageSize = selection.PageSize;
        HasFilters = selection.HasFilters || selection.Search.Length > 0;
        Saved.Show(selection, _revision.Coverage, options);
    }

    private IReadOnlyList<SortHeader> BuildHeaders(Selection selection, bool costs)
    {
        (SortColumn Column, string Title)[] columns =
        [
            (SortColumn.Period, "Mês"), (SortColumn.Product, "Produto"), (SortColumn.Code, costs ? "NCM" : "SH4"), (SortColumn.State, "UF"),
            (SortColumn.Country, "Origem"), (SortColumn.Place, costs ? "URF" : "Município"), (SortColumn.Fob, "FOB"), (SortColumn.Freight, "Frete"),
            (SortColumn.Insurance, "Seguro"), (SortColumn.Cif, "CIF"), (SortColumn.Weight, "Peso (kg)"), (SortColumn.UnitPrice, costs ? "CIF/kg" : "FOB/kg"),
        ];
        return [.. columns.Where(item => costs || item.Column is not (SortColumn.Freight or SortColumn.Insurance or SortColumn.Cif)).Select(item =>
        {
            var active = selection.Sort == item.Column;
            var title = active ? $"{item.Title} {(selection.Descending ? "↓" : "↑")}" : item.Title;
            var name = active ? $"{item.Title}, ordem {(selection.Descending ? "decrescente" : "crescente")}" : $"Ordenar por {item.Title}";
            return new SortHeader(item.Column, title, item.Column >= SortColumn.Fob, name, SortCommand);
        })];
    }
}
