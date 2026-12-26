using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.UI.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace LIARTE.Desktop.Tests;

/// <summary>Estados da consulta, com um leitor controlado passo a passo.</summary>
public sealed class ImportsViewModelTests
{
    private static readonly MonthRange Coverage = new(new Month(2025, 1), new Month(2026, 9));
    private readonly FakeReader _reader = new();
    private readonly FakeSession _session = new();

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
        Assert.Equal("—", view.View.Purchases[2].Value);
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
    public async Task Origem_dos_dados_aparece_no_subtitulo()
    {
        var view = await OpenAsync();
        Assert.Contains("sintéticos", view.Subtitle);
        _reader.Revision = FakeReader.Active(2) with { Source = "https://api-comexstat.mdic.gov.br" };
        await view.ReloadCommand.ExecuteAsync(null);
        Assert.StartsWith("Consulta Comex Stat", view.Subtitle);
    }

    private async Task<ImportsViewModel> OpenAsync(Selection? saved = null)
    {
        _session.Saved = saved;
        var view = new ImportsViewModel(_reader, _session, NullLogger<ImportsViewModel>.Instance);
        await view.InitializeAsync();
        return view;
    }

    private sealed class FakeSession : IQuerySessionStore
    {
        public Selection? Saved { get; set; }

        public Selection? Load() => Saved;

        public void Save(Selection selection)
        {
        }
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

        public static RevisionInfo Active(long id)
        {
            var publication = new BasePublication(Coverage.End, new DateOnly(2026, 10, 6));
            return new RevisionInfo(id, new string('a', 64), Coverage, new Publication(publication, publication), DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "sintetica-teste");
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
                ? new ImportQueryResult(selection.Validated(), Revision!, MarketAnalysis.Build(selection.Period, selection.Base, [], []), new RecordPage([], 0, 1, 1))
                : throw Failure;
        }

        public Task<FilterOptions> GetOptionsAsync(MonthRange period, ImportBase importBase, CancellationToken cancellationToken) =>
            Task.FromResult(new FilterOptions([new CodeOption(importBase == ImportBase.General ? "29161220" : "2916", "Acrilato", "Acrilato")], ["Alemanha", "China"], ["SP"], ["SANTOS"]));
    }
}
