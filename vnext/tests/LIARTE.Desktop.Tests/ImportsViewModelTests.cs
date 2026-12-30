using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.UI.ViewModels;
using LIARTE.Modules.UI.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace LIARTE.Desktop.Tests;

/// <summary>Estados da consulta, com um leitor controlado passo a passo.</summary>
public sealed class ImportsViewModelTests
{
    private static readonly MonthRange Coverage = new(new Month(2025, 1), new Month(2026, 9));
    private readonly FakeReader _reader = new();
    private readonly FakeSession _session = new();
    private readonly FakeExporter _exporter = new();
    private readonly FakeSavedQueries _savedQueries = new();
    private readonly FakeColumns _columns = new();

    [Fact]
    public async Task Pedido_novo_descarta_o_resultado_do_anterior()
    {
        var view = await OpenAsync();
        var slow = _reader.HoldNext();
        var first = view.SortCommand.ExecuteAsync(SortColumn.Fob);
        await slow.Started.Task;
        var second = view.SortCommand.ExecuteAsync(SortColumn.Cif);
        slow.Release.SetResult();
        await Task.WhenAll(first, second);
        Assert.Equal(SortColumn.Cif, view.View!.Result.Selection.Sort);
        Assert.False(view.IsLoading);
        Assert.True(slow.Token.IsCancellationRequested);
    }

    /// <summary>O produto pode ser buscado enquanto a sessão anterior ainda é lida.</summary>
    [Fact]
    public async Task Produto_aberto_antes_da_primeira_consulta_continua_na_tela()
    {
        _session.LoadGate = new TaskCompletionSource();
        var opening = OpenAsync(out var view);
        await view.OpenProductAsync("29161220", ImportBase.General);
        _session.LoadGate.SetResult();
        await opening;
        Assert.True(view.HasResult);
        Assert.True(view.HasProduct);
    }

    /// <summary>A primeira carga ainda corre quando os nomes já podem ser buscados.</summary>
    [Fact]
    public async Task Produto_aberto_durante_uma_consulta_continua_na_tela()
    {
        var view = await OpenAsync();
        view.Export.AskDestination = (_, _) => Task.FromResult<string?>("destino.xlsx");
        var held = _reader.HoldNext();
        var request = view.RetryCommand.ExecuteAsync(null);
        await held.Started.Task;
        await view.OpenProductAsync("29161220", ImportBase.General);
        held.Release.SetResult();
        await request;
        Assert.True(view.HasProduct);
        await view.Export.ExportSelectionCommand.ExecuteAsync(null);
        Assert.Equal(["29161220"], _exporter.Request!.Selection.Codes);

        await view.RetryCommand.ExecuteAsync(null);
        Assert.False(view.HasProduct);
    }

    [Fact]
    public async Task Cancelar_mantem_o_ultimo_resultado_e_os_filtros_aplicados()
    {
        var view = await OpenAsync();
        var before = view.View;
        var held = _reader.HoldNext();
        view.Countries.Visible.Single(option => option.Value == "China").IsSelected = true;
        var request = view.Countries.ApplyCommand.ExecuteAsync(null);
        await held.Started.Task;
        Assert.True(view.ShowsRefreshing);
        view.CancelCommand.Execute(null);
        await request;
        Assert.Same(before, view.View);
        Assert.Empty(view.Countries.Values);
        Assert.False(view.HasError);
    }

    [Fact]
    public async Task Falha_mostra_o_motivo_e_tentar_novamente_repete_o_pedido()
    {
        var view = await OpenAsync();
        var before = view.View;
        _reader.Failure = new CoverageUnavailableException("sem cobertura");
        await view.SortCommand.ExecuteAsync(SortColumn.Weight);
        Assert.Equal("sem cobertura", view.Error);
        Assert.Same(before, view.View);
        _reader.Failure = null;
        await view.RetryCommand.ExecuteAsync(null);
        Assert.False(view.HasError);
        Assert.Equal(SortColumn.Weight, view.View!.Result.Selection.Sort);
    }

    [Fact]
    public async Task Trocar_de_base_remove_codigos_e_locais_incompativeis()
    {
        var view = await OpenAsync(new Selection
        {
            Period = Coverage,
            Codes = ["29161220"],
            Places = ["SANTOS"],
            States = ["SP"],
            Sort = SortColumn.Cif,
        });
        await view.SelectBaseCommand.ExecuteAsync(ImportBase.Municipal);
        var selection = view.View!.Result.Selection;
        Assert.Equal((0, 0, SortColumn.Fob), (selection.Codes.Count, selection.Places.Count, selection.Sort));
        Assert.Equal(["SP"], selection.States);
        Assert.DoesNotContain(view.Headers, header => header.Column == SortColumn.Cif);
        Assert.DoesNotContain(view.View.Purchases, card => card.Title.Contains("Frete", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Base_vazia_periodo_invalido_e_sessao_antiga_sao_tratados()
    {
        _reader.Revision = null;
        var view = await OpenAsync();
        Assert.True(view.ShowsCoverageMissing);
        _reader.Revision = FakeReader.Active(1);
        _session.Saved = new Selection { Period = new MonthRange(new Month(2020, 1), new Month(2020, 2)) };
        await view.OnRevisionMayHaveChangedAsync();
        Assert.Equal(PeriodFilter.Default(Coverage), view.View!.Result.Selection.Period);
        Assert.True(view.View.IsEmpty);
        view.Period.Start = new MonthOption(new Month(2026, 9));
        view.Period.End = new MonthOption(new Month(2026, 1));
        Assert.False(view.Period.ApplyCommand.CanExecute(null));
        Assert.NotEmpty(view.Period.Error);
    }

    [Fact]
    public async Task Revisao_nova_avisa_sem_trocar_os_numeros()
    {
        var view = await OpenAsync();
        _reader.Revision = FakeReader.Active(2);
        await view.OnRevisionMayHaveChangedAsync();
        Assert.True(view.IsOutdated);
        Assert.Equal(1, view.View!.Result.Revision.Id);
        await view.ReloadCommand.ExecuteAsync(null);
        Assert.False(view.IsOutdated);
        Assert.Equal(2, view.View.Result.Revision.Id);
    }

    [Fact]
    public async Task Origem_dos_dados_acompanha_o_resultado()
    {
        var view = await OpenAsync();
        Assert.Contains("sintéticos", view.View!.Provenance);
        _reader.Revision = FakeReader.Active(2) with { Source = "https://api-comexstat.mdic.gov.br" };
        await view.ReloadCommand.ExecuteAsync(null);
        Assert.StartsWith("Comex Stat", view.View.Provenance);
    }

    [Fact]
    public async Task Exportar_usa_a_revisao_da_tela_mesmo_depois_de_uma_atualizacao()
    {
        var view = await OpenAsync();
        string? suggested = null;
        view.Export.AskDestination = (_, name) =>
        {
            suggested = name;
            return Task.FromResult<string?>("destino.xlsx");
        };
        _reader.Revision = FakeReader.Active(2);
        await view.OnRevisionMayHaveChangedAsync();
        await view.Export.ExportSelectionCommand.ExecuteAsync(null);
        Assert.StartsWith("DEMONSTRACAO_IMPORTACAO_RECORTE_", suggested);
        Assert.Equal((1L, ExportScope.Selection, "destino.xlsx"), (_exporter.Request!.RevisionId, _exporter.Request.Scope, _exporter.Request.Destination));
        Assert.Same(view.View!.Result.Selection, _exporter.Request.Selection);
        Assert.True(view.Export.HasFile);

        _exporter.Failure = new ExportException("sem espaço");
        await view.Export.ExportFullCommand.ExecuteAsync(null);
        Assert.Equal((false, "sem espaço", false), (view.Export.HasFile, view.Export.Error, view.Export.IsExporting));
    }

    [Fact]
    public async Task Desistir_do_destino_nao_exporta_e_a_base_municipal_nao_gera_pdf()
    {
        var view = await OpenAsync();
        view.Export.AskDestination = (_, _) => Task.FromResult<string?>(null);
        await view.Export.ExportFullCommand.ExecuteAsync(null);
        Assert.Null(_exporter.Request);
        Assert.True(view.Export.ExportPdfCommand.CanExecute(null));
        view.Metric = ChartMetric.FreightPrice;
        await view.SelectBaseCommand.ExecuteAsync(ImportBase.Municipal);
        Assert.False(view.Export.ExportPdfCommand.CanExecute(null));
        Assert.True(view.Export.ExportSelectionCommand.CanExecute(null));
        Assert.Equal(ChartMetric.Value, view.Metric);
        Assert.DoesNotContain(view.View!.Metrics, option => option.Metric is ChartMetric.FobPrice or ChartMetric.FreightPrice);
    }

    [Fact]
    public async Task Restauracao_mais_curta_consulta_de_novo_com_periodo_valido()
    {
        var view = await OpenAsync(new Selection { Period = Coverage, States = ["SP"] });
        var shorter = new MonthRange(Coverage.Start, new Month(2026, 3));
        _reader.Revision = FakeReader.Active(3) with { Coverage = shorter };
        await view.OnDatabaseReplacedAsync();
        Assert.Equal(3, view.View!.Result.Revision.Id);
        Assert.Equal(PeriodFilter.Default(shorter), view.View.Result.Selection.Period);
        Assert.Equal(["SP"], view.View.Result.Selection.States);
    }

    [Fact]
    public async Task Fechar_espera_guardar_a_ultima_consulta_e_na_ordem()
    {
        var view = await OpenAsync();
        await view.DisposeAsync();
        var gate = _session.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await view.SortCommand.ExecuteAsync(SortColumn.Fob);
        await view.SortCommand.ExecuteAsync(SortColumn.Weight);
        var closing = view.DisposeAsync().AsTask();
        Assert.False(closing.IsCompleted);
        gate.SetResult();
        await closing;
        Assert.Equal([SortColumn.Fob, SortColumn.Weight], _session.Saves.TakeLast(2).Select(selection => selection.Sort));
    }

    /// <summary>Pedido do primeiro uso: "Outras 22" somava o resto sem dizer quais eram. Agora a lista tem todas.</summary>
    [Theory]
    [InlineData(26)]
    [InlineData(3)]
    public async Task Resumo_lista_todas_as_origens(int count)
    {
        // Valores 1, 2, 4… centavos: a menor origem de 26 fica bem abaixo de 0,1 %.
        _reader.Cells = [.. Enumerable.Range(0, count).Select(index => new AnalysisCell(Coverage.End, $"País {index:00}", new Aggregate(1L << index, 0, 0, 1, 1, 0)))];
        var view = await OpenAsync();
        Assert.Equal(Enumerable.Range(0, count).Reverse().Select(index => $"País {index:00}"), view.View!.Origins.Select(origin => origin.Country));
        Assert.Equal(count == 26, view.View.Origins[^1].Share == "< 0,1 %");
        Assert.Equal(100, view.View.Origins[0].Fraction);
    }

    /// <summary>Escolher um mês leva os números a ele e mantém o gráfico; escolher de novo volta ao período.</summary>
    [Fact]
    public async Task Clicar_em_um_mes_e_em_uma_origem_filtra_e_desfaz()
    {
        _reader.Cells = [.. Coverage.Months.Select((month, index) => new AnalysisCell(month, index % 2 == 0 ? "China" : "Alemanha", new Aggregate(1000 + index, 0, 0, 10, 1, 0)))];
        var view = await OpenAsync();
        var span = view.View!.Result.Selection.Period;
        await view.ChooseMonthCommand.ExecuteAsync(3);
        var chosen = view.View.Result.Selection;
        Assert.Equal((new MonthRange(span.Start.Add(3), span.Start.Add(3)), span), (chosen.Period, chosen.Timeline));
        Assert.Equal(span.Start.Add(3), view.View.ChosenMonth);
        var chip = Assert.Single(view.Chips);

        // A origem se soma ao mês; retirar o mês mantém a origem.
        await view.ChooseOriginCommand.ExecuteAsync(view.View.Origins.First(origin => origin.Country == "China"));
        Assert.Equal(["China"], view.View.Result.Selection.Countries);
        Assert.Equal(span, view.View.Result.Selection.Timeline);
        Assert.Equal(2, view.Chips.Count);
        await view.ChooseMonthCommand.ExecuteAsync(3);
        Assert.Equal((span, null), (view.View.Result.Selection.Period, view.View.Result.Selection.Timeline));
        Assert.Equal(["China"], view.View.Result.Selection.Countries);
        await view.RemoveChipCommand.ExecuteAsync(Assert.Single(view.Chips));
        Assert.Empty(view.View.Result.Selection.Countries);
        Assert.NotEqual("China", chip.Label);
    }

    [Fact]
    public async Task Colunas_escondidas_saem_da_tabela_e_ficam_guardadas()
    {
        var view = await OpenAsync();
        var columns = view.RecordColumns;
        Assert.Equal(12, view.Headers.Count);
        Assert.False(columns.Choices[0].CanHide);
        columns.Choices.Single(choice => choice.Title == "Seguro").IsShown = false;
        columns.Choices.Single(choice => choice.Title == "NCM").IsShown = false;
        Assert.DoesNotContain(view.Headers, header => header.Column is SortColumn.Insurance or SortColumn.Code);
        Assert.Equal((12, 10), (columns.RowWidths.Split(',').Length, columns.HeaderWidths.Split(',').Length));
        Assert.Equal(2, columns.RowWidths.Split(',').Count(width => width == "0"));

        // Na base municipal não há Seguro, e a escolha feita na geral continua guardada.
        await view.SelectBaseCommand.ExecuteAsync(ImportBase.Municipal);
        Assert.Equal(8, view.Headers.Count);
        columns.Choices.Single(choice => choice.Title == "Estado").IsShown = false;
        Assert.Equal(["Code", "Insurance", "State"], _columns.Hidden);

        var reopened = await OpenAsync();
        Assert.Equal(9, reopened.Headers.Count);
        reopened.RecordColumns.ShowAllCommand.Execute(null);
        Assert.Equal((12, 0), (reopened.Headers.Count, _columns.Hidden.Count));
        Assert.False(reopened.RecordColumns.ShowAllCommand.CanExecute(null));
    }

    [Fact]
    public async Task Consulta_salva_com_nome_repetido_limite_e_falha_ao_gravar()
    {
        var view = await OpenAsync();
        var saved = view.Saved;
        saved.Begin();
        Assert.Equal(("Todas as importações", "Salvar", false), (saved.Name, saved.SaveLabel, saved.IsSaved));
        saved.SaveCommand.Execute(null);
        await FilterAsync(view, "China");
        saved.Begin();
        Assert.Equal("China", saved.Name);

        // Usar o nome de outra a substitui, e o botão diz isso antes.
        saved.Name = "TODAS as importacoes ";
        Assert.Equal("Substituir", saved.SaveLabel);
        saved.SaveCommand.Execute(null);
        Assert.Equal(["China"], Assert.Single(_savedQueries.Queries).Selection.Countries);

        // Renomear para o nome de outra deixa uma só.
        await FilterAsync(view, "Alemanha");
        Save(saved, "Alemanha");
        saved.Begin();
        saved.Name = "TODAS as importacoes";
        saved.SaveCommand.Execute(null);
        Assert.Equal(["Alemanha"], Assert.Single(_savedQueries.Queries).Selection.Countries);

        saved.Begin();
        saved.Name = "  ";
        Assert.False(saved.SaveCommand.CanExecute(null));

        _savedQueries.Fails = true;
        saved.DeleteCommand.Execute(null);
        Assert.NotEqual("", saved.Error);
        Assert.Single(saved.Items);
        _savedQueries.Fails = false;

        saved.Load([.. Enumerable.Range(0, SavedQuery.MaximumQueries).Select(index => new SavedQuery($"Consulta {index}", SavedPeriod.Fixed, new Selection { Period = new MonthRange(Coverage.Start, Coverage.Start), Search = $"{index}" }))]);
        saved.Begin();
        saved.SaveCommand.Execute(null);
        Assert.Contains("limite", saved.Error);
        Assert.Equal(SavedQuery.MaximumQueries, saved.Items.Count);
    }

    private static Task FilterAsync(ImportsViewModel view, string country)
    {
        view.Countries.Begin();
        foreach (var option in view.Countries.Visible)
        {
            option.IsSelected = option.Value == country;
        }

        return view.Countries.ApplyCommand.ExecuteAsync(null);
    }

    private static void Save(SavedQueriesViewModel saved, string name)
    {
        saved.Begin();
        saved.Name = name;
        saved.SaveCommand.Execute(null);
    }

    private async Task<ImportsViewModel> OpenAsync(Selection? saved = null)
    {
        _session.Saved = saved;
        await OpenAsync(out var view);
        return view;
    }

    private Task OpenAsync(out ImportsViewModel created)
    {
        created = new ImportsViewModel(_reader, _session, _savedQueries, new SavedQueriesViewModel(_savedQueries, NullLogger<SavedQueriesViewModel>.Instance), new ExportViewModel(_exporter, NullLogger<ExportViewModel>.Instance), _columns, NullLogger<ImportsViewModel>.Instance);
        return created.InitializeAsync();
    }

    private sealed class FakeExporter : IImportExporter
    {
        public ExportRequest? Request { get; private set; }
        public Exception? Failure { get; set; }

        public Task<ExportResult> ExportAsync(ExportRequest request, IProgress<ExportProgress>? progress, CancellationToken cancellationToken)
        {
            Request = request;
            return Failure is null ? Task.FromResult(new ExportResult(request.Destination, new string('b', 64), 10, 10, null)) : Task.FromException<ExportResult>(Failure);
        }
    }

    private sealed class FakeSession : IQuerySessionStore
    {
        public Selection? Saved { get; set; }

        public TaskCompletionSource? LoadGate { get; set; }

        public Selection? Load()
        {
            LoadGate?.Task.Wait();
            return Saved;
        }

        public List<Selection> Saves { get; } = [];
        public TaskCompletionSource? Gate { get; set; }

        public void Save(Selection selection)
        {
            Gate?.Task.Wait();
            Saves.Add(selection);
        }
    }

    /// <summary>Colunas escondidas, em memória.</summary>
    internal sealed class FakeColumns : IColumnStore
    {
        public IReadOnlyList<string> Hidden { get; private set; } = [];

        public IReadOnlyList<string> Load(string table) => Hidden;

        public void Save(string table, IReadOnlyList<string> hidden) => Hidden = hidden;
    }

    private sealed class FakeSavedQueries : ISavedQueryStore
    {
        public IReadOnlyList<SavedQuery> Queries { get; set; } = [];
        public bool Fails { get; set; }

        public IReadOnlyList<SavedQuery> Load() => Queries;

        public void Save(IReadOnlyList<SavedQuery> queries) => Queries = Fails ? throw new IOException("disco cheio") : queries;
    }

    private sealed class Hold
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken Token { get; set; }
    }

    private sealed class FakeReader : IImportReader
    {
        private Hold? _hold;

        public RevisionInfo? Revision { get; set; } = Active(1);
        public Exception? Failure { get; set; }
        public IReadOnlyList<AnalysisCell> Cells { get; set; } = [];

        public static RevisionInfo Active(long id)
        {
            var publication = new BasePublication(Coverage.End, new DateOnly(2026, 10, 6));
            return new RevisionInfo(id, new string((char)('a' + id), 64), Coverage, new Publication(publication, publication), DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "sintetica-teste");
        }

        public Hold HoldNext() => _hold = new Hold();

        public Task<RevisionInfo?> GetActiveRevisionAsync(CancellationToken cancellationToken) => Task.FromResult(Revision);

        public async Task<ImportQueryResult> QueryAsync(Selection selection, long? revisionId, CancellationToken cancellationToken)
        {
            if (Interlocked.Exchange(ref _hold, null) is { } hold)
            {
                hold.Token = cancellationToken;
                hold.Started.SetResult();
                await hold.Release.Task.WaitAsync(cancellationToken);
            }

            return Failure is null
                ? new ImportQueryResult(selection.Validated(), Revision!, MarketAnalysis.Build(selection.Period, selection.Base, Cells.Where(cell => selection.Period.Contains(cell.Month)), []), new RecordPage([], 0, 1, 1))
                : throw Failure;
        }

        public Task<FilterOptions> GetOptionsAsync(MonthRange period, ImportBase importBase, CancellationToken cancellationToken) =>
            Task.FromResult(new FilterOptions([new CodeOption(importBase == ImportBase.General ? "29161220" : "2916", "Acrilato", "Acrilato")], ["Alemanha", "China"], ["SP"], ["SANTOS"]));
    }
}
