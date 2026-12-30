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

/// <summary>Filtro em uso, com o recorte que resta quando ele sai.</summary>
public sealed record FilterChip(string Label, string Name, Selection Without);

/// <summary>
/// Consulta de Importações. Cada pedido novo cancela o anterior, e um resultado só é exibido se ainda
/// for o último pedido. Em falha ou cancelamento, o último resultado aceito permanece na tela.
/// </summary>
public sealed partial class ImportsViewModel : ObservableObject, IAsyncDisposable
{
    private const int ShortProductList = 6;
    private static readonly ChartMetric[] MainMetrics = [ChartMetric.Value, ChartMetric.Weight, ChartMetric.Price];

    private readonly IImportReader _reader;
    private readonly IQuerySessionStore _session;
    private readonly ISavedQueryStore _savedQueries;
    private readonly ILogger<ImportsViewModel> _logger;
    private CancellationTokenSource? _query;
    private Selection? _requested;
    private RevisionInfo? _revision;
    private CancellationTokenSource? _productQuery;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(ShowsCoverageMissing), nameof(ShowsFirstLoading), nameof(ShowsContent))]
    private ResultPresentation? _view;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsCoverageMissing), nameof(ShowsFirstLoading), nameof(ShowsRefreshing))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand), nameof(LeaveCommand))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(ShowsCoverageMissing))]
    private string _error = "";

    /// <summary>A sincronização ativou outra revisão depois desta consulta.</summary>
    [ObservableProperty]
    private bool _isOutdated;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSummary), nameof(ShowsPurchases), nameof(ShowsRecords), nameof(FiltersLabel), nameof(ShowsMainFilters), nameof(Chips))]
    private int _section;

    [ObservableProperty]
    private bool _isMunicipal;

    [ObservableProperty]
    private string _baseSummary = "Base geral · CIF";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChartPoints), nameof(ChartTitle), nameof(ChartSummary), nameof(HasChartReference), nameof(MetricIndex), nameof(ChartUnit))]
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

    /// <summary>O Resumo lista todos os produtos em vez dos maiores.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProductRows), nameof(ProductsToggleLabel))]
    private bool _showsAllProducts;

    /// <summary>Linha da média de três meses atrás das colunas.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChartPoints), nameof(HasChartReference))]
    private bool _showsAverage;

    /// <summary>Os botões de filtro estão à vista. Fechados, os filtros em uso aparecem como etiquetas.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMainFilters), nameof(Chips))]
    private bool _isFiltersOpen;

    /// <summary>Página de um produto, sobre a consulta. Nula quando a tela mostra a consulta.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProduct), nameof(ShowsQuery), nameof(ShowsSaved))]
    [NotifyCanExecuteChangedFor(nameof(LeaveCommand))]
    private ProductPresentation? _product;

    /// <summary>O produto da página está entre as consultas salvas.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FollowLabel))]
    private bool _isFollowed;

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

    public ImportsViewModel(IImportReader reader, IQuerySessionStore session, ISavedQueryStore savedQueries, SavedQueriesViewModel saved, ExportViewModel export, IColumnStore columns, ILogger<ImportsViewModel> logger)
    {
        RecordColumns = new ColumnSet(columns, "registros");
        RecordColumns.Changed += () =>
        {
            if (View is { } view)
            {
                Headers = BuildHeaders(view.Result.Selection, view.HasCosts);
                OnPropertyChanged(nameof(Headers));
            }
        };
        Export = export;
        Saved = saved;
        saved.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SavedQueriesViewModel.HasItems))
            {
                OnPropertyChanged(nameof(ShowsSaved));
            }
        };
        saved.OpenRequested += query => _ = OpenSavedAsync(query);
        _savedQueries = savedQueries;
        _reader = reader;
        _session = session;
        _logger = logger;
        Period = new PeriodFilter(ApplyFiltersAsync);
        Products = new MultiSelectFilter("Produtos", ApplyFiltersAsync);
        Countries = new MultiSelectFilter("Origens", ApplyFiltersAsync);
        States = new MultiSelectFilter("Estados", ApplyFiltersAsync);
        Places = new MultiSelectFilter("Portos e aeroportos", ApplyFiltersAsync);
    }

    /// <summary>O usuário voltou da página do produto.</summary>
    public event Action? ProductClosed;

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
    /// <summary>Métricas menos usadas, no menu do gráfico.</summary>
    public IReadOnlyList<MetricOption> OtherMetrics => [.. View?.Metrics.Where(option => !MainMetrics.Contains(option.Metric)) ?? []];

    /// <summary>Métricas sempre à vista: valor, peso e preço por kg. -1 quando o gráfico mostra outra.</summary>
    public int MetricIndex
    {
        get => Array.IndexOf(MainMetrics, Metric);
        set => Metric = value >= 0 ? MainMetrics[value] : Metric;
    }

    public string MetricLabel => View?.Metrics.FirstOrDefault(option => option.Metric == Metric)?.Label ?? "";
    public string ChartUnit => View is null ? "" : MetricIndex < 0 ? $"{MetricLabel.Replace(" (%)", "", StringComparison.Ordinal)}, {View.UnitOf(Metric)}" : View.UnitOf(Metric);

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
    public IReadOnlyList<ChartPoint> ChartPoints => View?.Series(Metric, ShowsAverage) ?? [];
    public string ChartTitle => $"Evolução mensal, {MetricLabel}";
    public ChartSummary? ChartSummary => View?.Summary(Metric);
    public bool HasChartReference => ShowsChart && ShowsAverage && ChartSummary?.Reference.Length > 0;
    public double ChartHeight => IsChartExpanded ? 520 : 290;
    public string ExpandLabel => IsChartExpanded ? "Reduzir" : "Ampliar";
    public IReadOnlyList<OriginRow> OriginRows => View?.PurchaseOrigins(OriginOrder, RelevantOriginsOnly) ?? [];
    public IReadOnlyList<ProductRow> ProductRows => [.. View?.Products.Take(ShowsAllProducts ? int.MaxValue : ShortProductList) ?? []];
    public bool HasOtherProducts => View?.Products.Count > ShortProductList;
    public string ProductsToggleLabel => ShowsAllProducts ? "Ver menos" : "Ver todos";
    public bool HasProduct => Product is not null;
    public bool ShowsQuery => Product is null;
    public bool ShowsSaved => ShowsQuery && Saved.HasItems;
    public string FollowLabel => IsFollowed ? "Acompanhando" : "Acompanhar";
    public string FiltersLabel => ShowsRecords ? "Mais filtros" : "Filtros";

    /// <summary>Em Registros, produtos e origens ficam sempre à vista.</summary>
    public bool ShowsMainFilters => IsFiltersOpen || ShowsRecords;

    /// <summary>Filtros em uso que não aparecem em um botão à vista.</summary>
    public IReadOnlyList<FilterChip> Chips => BuildChips();
    public IReadOnlyList<OriginPrice> OriginPrices => (ShowsAllPrices ? View?.Comparison.AllPrices : View?.Comparison.MainPrices) ?? [];
    public string PricesToggleLabel => ShowsAllPrices ? "Ver menos" : "Ver todas";
    public ColumnSet RecordColumns { get; }
    public IReadOnlyList<SortHeader> Headers { get; private set; } = [];
    public bool CanGoBack => View is { Result.Records.Page: > 1 };
    public bool CanGoForward => View is { } view && view.Result.Records.Page < view.Result.Records.Pages;
    public string PageLabel => View is { } view ? $"Página {view.Result.Records.Page} de {view.Result.Records.Pages}" : "";

    /// <summary>Lê a base local e refaz a última consulta aceita. Não acessa a rede.</summary>
    public async Task InitializeAsync()
    {
        // Desde já: sem isso a tela afirmaria "sem dados" enquanto a sessão é lida.
        IsLoading = true;
        var opened = _productQuery;
        var (last, queries) = await Task.Run(() => (_session.Load(), _savedQueries.Load()));
        Saved.Load(queries);
        await RunAsync(last, opened);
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
        if (selection is not null && await ActiveCoverageAsync() is { } coverage && !coverage.Contains(selection.Span))
        {
            selection = selection with { Period = PeriodFilter.Default(coverage), Timeline = null, Page = 1 };
        }

        await RunAsync(selection);
    }

    /// <summary>Abre um recorte pedido por outra tela.</summary>
    public Task OpenAsync(Selection selection, bool showsRecords)
    {
        Product = null;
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
        if (selection is not null && View is { } view && view.Result.Revision.Coverage.End == selection.Span.End
            && await ActiveCoverageAsync() is { } coverage && coverage.End > selection.Span.End)
        {
            // Um mês escolhido no gráfico continua sendo o mesmo mês, se ainda estiver nele.
            var shift = coverage.End.Index - selection.Span.End.Index;
            var start = selection.Span.Start == view.Result.Revision.Coverage.Start ? selection.Span.Start : selection.Span.Start.Add(shift);
            var span = new MonthRange(start, coverage.End);
            selection = selection.Timeline is not null && span.Contains(selection.Period) ? selection with { Timeline = span, Page = 1 } : selection with { Period = span, Timeline = null, Page = 1 };
        }

        await RunAsync(selection);
    }

    [RelayCommand(CanExecute = nameof(IsLoading))]
    private void Cancel() => _query?.Cancel();

    private bool CanLeave => IsLoading || HasProduct;

    /// <summary>Esc: volta do produto para a consulta ou interrompe a consulta em andamento.</summary>
    [RelayCommand(CanExecute = nameof(CanLeave))]
    private void Leave()
    {
        if (HasProduct)
        {
            CloseProduct();
        }
        else
        {
            Cancel();
        }
    }

    [RelayCommand]
    private void ToggleFilters() => IsFiltersOpen = !IsFiltersOpen;

    [RelayCommand]
    private Task RemoveChipAsync(FilterChip chip) => RunAsync(chip.Without with { Page = 1 });

    /// <summary>Um clique no mês o destaca e leva os números a ele; outro clique volta ao período.</summary>
    [RelayCommand]
    private Task ChooseMonthAsync(int index)
    {
        if (View is not { } view || view.Result.Selection.Span is not { Count: > 1 } span)
        {
            return Task.CompletedTask;
        }

        var month = span.Start.Add(index);
        var selection = view.Result.Selection;
        return RunAsync(view.ChosenMonth == month
            ? selection with { Period = span, Timeline = null, Page = 1 }
            : selection with { Period = new MonthRange(month, month), Timeline = span, Page = 1 });
    }

    /// <summary>Um clique na origem filtra por ela; outro clique tira o filtro.</summary>
    [RelayCommand]
    private Task ChooseOriginAsync(OriginShare origin) => View is not { } view ? Task.CompletedTask
        : RunAsync(view.Result.Selection with { Countries = view.Result.Selection.Countries is [var only] && only == origin.Country ? [] : [origin.Country], Page = 1 });

    [RelayCommand]
    private Task ShowProductAsync(ProductRow product) => OpenProductAsync(product.Code, View?.Result.Selection.Base ?? ImportBase.General);

    /// <summary>Abre a página de um produto nos meses pedidos. Sem eles, nos da tela, ou nos últimos 12 quando ela mostra um só.</summary>
    public async Task OpenProductAsync(string code, ImportBase importBase, MonthRange? months = null)
    {
        if (_productQuery is { } previous)
        {
            await previous.CancelAsync();
        }

        var query = _productQuery = new CancellationTokenSource();
        try
        {
            if ((await _reader.GetActiveRevisionAsync(query.Token))?.Coverage is not { } coverage)
            {
                return;
            }

            var period = (months ?? View?.Result.Selection.Span) is { Count: > 1 } span && coverage.Contains(span) ? span : PeriodFilter.Default(coverage);
            var result = await _reader.QueryAsync(new Selection { Period = period, Base = importBase, Codes = [code] }, null, query.Token);
            var page = await Task.Run(() => new ProductPresentation(result), query.Token);
            if (_productQuery == query)
            {
                Error = "";
                Product = page;
            }
        }
        catch (OperationCanceledException)
        {
            // Outro produto foi aberto no lugar.
        }
        catch (Exception exception) when (exception is CoverageUnavailableException or ImportStoreException or ImportContractException or ArgumentException)
        {
            Error = exception.Message;
            _logger.LogWarning("Produto não aberto: {Message}", exception.Message);
        }
    }

    [RelayCommand]
    private void CloseProduct()
    {
        Product = null;
        ProductClosed?.Invoke();
    }

    [RelayCommand]
    private Task ShowProductRecordsAsync() => Product is { } page ? OpenAsync(page.Result.Selection, showsRecords: true) : Task.CompletedTask;

    /// <summary>Guarda o produto entre as consultas salvas, ou o tira de lá.</summary>
    [RelayCommand]
    private void Follow()
    {
        if (Product is { } page)
        {
            Error = Saved.Toggle(page.Name, page.Result.Selection, page.Result.Revision.Coverage);
            IsFollowed = Saved.Has(page.Result.Selection, page.Result.Revision.Coverage);
        }
    }

    /// <summary>O arquivo exportado é sempre do que está na tela.</summary>
    partial void OnProductChanged(ProductPresentation? value)
    {
        if ((value?.Result ?? View?.Result) is { } shown)
        {
            Export.Use(shown);
        }

        IsFollowed = value is not null && Saved.Has(value.Result.Selection, value.Result.Revision.Coverage);
    }

    [RelayCommand]
    private void SelectMetric(MetricOption option) => Metric = option.Metric;

    [RelayCommand]
    private void ToggleAverage() => ShowsAverage = !ShowsAverage;

    [RelayCommand]
    private void ToggleProducts() => ShowsAllProducts = !ShowsAllProducts;

    [RelayCommand]
    private Task ClearFiltersAsync() => View is null ? Task.CompletedTask : RunAsync(View.Result.Selection with
    {
        Period = View.Result.Selection.Span,
        Timeline = null,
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
        foreach (var name in new[] { nameof(OtherMetrics), nameof(MetricIndex), nameof(ChartUnit), nameof(ProductRows), nameof(HasOtherProducts), nameof(Chips), nameof(ChartPoints), nameof(ChartTitle), nameof(ChartSummary), nameof(HasChartReference), nameof(OriginRows), nameof(OriginPrices), nameof(Headers), nameof(PageLabel) })
        {
            OnPropertyChanged(new PropertyChangedEventArgs(name));
        }

        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
    }

    private Task MoveAsync(int offset) =>
        RunAsync(View!.Result.Selection with { Page = View.Result.Records.Page + offset });

    /// <summary>Um filtro novo mantém o mês escolhido no gráfico; um período novo o desfaz.</summary>
    private Task ApplyFiltersAsync() => View is not { Result.Selection: { } current } ? Task.CompletedTask : RunAsync(current with
    {
        Period = Period.Value == current.Span ? current.Period : Period.Value!,
        Timeline = Period.Value == current.Span ? current.Timeline : null,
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

    private Task RunAsync(Selection? selection) => RunAsync(selection, _productQuery);

    /// <param name="selection">Recorte pedido; nulo usa o padrão da base.</param>
    /// <param name="opened">O último produto pedido antes desta consulta. O pedido depois dela continua na tela.</param>
    private async Task RunAsync(Selection? selection, CancellationTokenSource? opened)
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
            if (selection is null || (View is null && !revision.Coverage.Contains(selection.Span)))
            {
                selection = new Selection { Period = PeriodFilter.Default(revision.Coverage) };
            }

            var result = await _reader.QueryAsync(selection, null, query.Token);
            var options = await _reader.GetOptionsAsync(result.Selection.Span, result.Selection.Base, query.Token);
            var view = await Task.Run(() => new ResultPresentation(result), query.Token);
            if (_query != query)
            {
                return;
            }

            _revision = result.Revision;
            IsOutdated = false;
            ShowFilters(result.Selection, options);
            View = view;
            if (_productQuery == opened)
            {
                Product = null;
            }
            else if (Product is { } page)
            {
                // Um produto aberto durante a consulta, como na primeira carga, continua na tela.
                Export.Use(page.Result);
            }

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
        Period.Update(_revision!.Coverage, selection.Span);
        Products.Title = IsMunicipal ? "Posições SH4" : "Produtos";
        Products.Update(options.Codes.Select(option => new FilterOption(option.Code, $"{option.Code} · {option.Name}")), selection.Codes);
        Countries.Update(options.Countries.Select(country => new FilterOption(country, country)), selection.Countries);
        States.Update(options.States.Select(state => new FilterOption(state, state)), selection.States);
        Places.Title = IsMunicipal ? "Municípios" : "Portos e aeroportos";
        var places = PlaceName.Of(options.Places);
        Places.Update(options.Places.Select(place => new FilterOption(place, places[place])).OrderBy(option => SearchText.Key(option.Label), StringComparer.Ordinal), selection.Places);
        Search = selection.Search;
        PageSize = selection.PageSize;
        HasFilters = selection.HasFilters || selection.Search.Length > 0 || selection.Timeline is not null;
        Saved.Show(selection with { Timeline = null }, _revision.Coverage, options);
    }

    private IReadOnlyList<FilterChip> BuildChips()
    {
        if (View is not { Result.Selection: { } selection })
        {
            return [];
        }

        var chips = new List<FilterChip>();
        void Add(string label, Selection without) => chips.Add(new FilterChip(label, $"Tirar o filtro {label}", without));
        void AddAll(IReadOnlyList<string> values, Func<string, string> name, string plural, Func<IReadOnlyList<string>, Selection> with)
        {
            if (values.Count > MaximumChips)
            {
                Add($"{values.Count} {plural}", with([]));
                return;
            }

            foreach (var value in values)
            {
                Add(name(value), with([.. values.Where(other => other != value)]));
            }
        }

        if (!ShowsMainFilters)
        {
            AddAll(selection.Codes, code => _options?.Codes.FirstOrDefault(option => option.Code == code)?.Name ?? ImportCatalog.ProductName(code, code), IsMunicipal ? "posições" : "produtos", values => selection with { Codes = values });
            AddAll(selection.Countries, country => country, "origens", values => selection with { Countries = values });
        }

        if (!IsFiltersOpen)
        {
            AddAll(selection.States, state => state, "estados", values => selection with { States = values });
            AddAll(selection.Places, PlaceName.Of, IsMunicipal ? "municípios" : "locais", values => selection with { Places = values });
            if (IsMunicipal)
            {
                Add("Base municipal", selection with { Base = ImportBase.General, Codes = [], Places = [] });
            }
        }

        if (View.ChosenMonth is { } month)
        {
            Add(month.Label, selection with { Period = selection.Span, Timeline = null });
        }

        if (selection.Search.Length > 0 && !ShowsRecords)
        {
            Add($"“{selection.Search}”", selection with { Search = "" });
        }

        return chips;
    }

    /// <summary>Acima disso, uma etiqueta só com a quantidade.</summary>
    private const int MaximumChips = 3;

    /// <summary>Atualiza as colunas da base em uso e devolve o cabeçalho das visíveis.</summary>
    private IReadOnlyList<SortHeader> BuildHeaders(Selection selection, bool costs)
    {
        (SortColumn Column, string Title, string Width)[] columns = costs
            ?
            [
                (SortColumn.Product, "Produto", "1.5*"), (SortColumn.Period, "Mês", "62"), (SortColumn.Code, "NCM", "80"), (SortColumn.State, "Estado", "64"),
                (SortColumn.Country, "Origem", "1*"), (SortColumn.Place, "Porto ou aeroporto", "1.4*"), (SortColumn.Fob, "FOB", "104"), (SortColumn.Freight, "Frete", "88"),
                (SortColumn.Insurance, "Seguro", "80"), (SortColumn.Cif, "CIF", "106"), (SortColumn.Weight, "Peso (kg)", "86"), (SortColumn.UnitPrice, "CIF/kg", "68"),
            ]
            :
            [
                (SortColumn.Product, "Produto", "2*"), (SortColumn.Period, "Mês", "62"), (SortColumn.Code, "SH4", "64"), (SortColumn.State, "Estado", "64"),
                (SortColumn.Country, "Origem", "1.1*"), (SortColumn.Place, "Município", "1.6*"), (SortColumn.Fob, "FOB", "130"), (SortColumn.Weight, "Peso (kg)", "110"), (SortColumn.UnitPrice, "FOB/kg", "90"),
            ];
        RecordColumns.Use([.. columns.Select(item => new TableColumn(item.Column.ToString(), item.Title, item.Width))]);
        return [.. columns.Where(item => RecordColumns.IsShown(item.Column.ToString())).Select(item =>
        {
            var active = selection.Sort == item.Column;
            var title = active ? $"{item.Title} {(selection.Descending ? "↓" : "↑")}" : item.Title;
            var name = active ? $"{item.Title}, ordem {(selection.Descending ? "decrescente" : "crescente")}" : $"Ordenar por {item.Title}";
            return new SortHeader(item.Column, title, item.Column >= SortColumn.Fob, name, SortCommand);
        })];
    }
}
