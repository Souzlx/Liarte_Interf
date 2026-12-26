using System.Numerics;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LIARTE.Modules.Imports.Tests;

public sealed class SynchronizationTests : StoreTest
{
    [Fact]
    public async Task Carga_inicial_publica_uma_revisao_integral_e_consultavel()
    {
        Assert.Equal(SyncOutcome.Updated, await SyncAsync());
        var result = await QueryAsync();
        Assert.Equal(Period, result.Revision.Coverage);
        Assert.Equal(10, result.Analysis.Total.Records);
        Assert.Equal(5 * (100_00 + 250_00 + (2 * 11_00)), result.Analysis.Total.ValueCents);
        Assert.Equal(SyncState.Ready, Store().GetStatus().State);

        // Uma etapa por base e ano civil; a publicação é lida antes e depois.
        Assert.Equal(
            ["publicacao:General", "publicacao:Municipal", "dados:General:2025", "dados:Municipal:2025", "dados:General:2026", "dados:Municipal:2026",
                "publicacao:General", "publicacao:Municipal"], Source.Calls);
    }

    [Fact]
    public async Task Antes_da_primeira_carga_a_consulta_informa_ausencia_de_cobertura()
    {
        _ = Store();
        await Assert.ThrowsAsync<CoverageUnavailableException>(() => QueryAsync());
    }

    [Fact]
    public async Task Periodo_fora_da_cobertura_nao_vira_zero()
    {
        await SyncAsync();
        var wider = new Selection { Period = new MonthRange(Period.Start, Period.End.Add(1)) };
        var error = await Assert.ThrowsAsync<CoverageUnavailableException>(() => QueryAsync(wider));
        Assert.Contains("março de 2026", error.Message);
    }

    [Fact]
    public async Task Mes_coberto_sem_registros_e_zero_legitimo()
    {
        Source.Facts.RemoveAll(fact => fact.Month == new Month(2026, 1));
        await SyncAsync();
        var result = await QueryAsync();
        var january = result.Analysis.Months.Single(month => month.Month == new Month(2026, 1));
        Assert.Equal(BigInteger.Zero, january.Total.ValueCents);
        Assert.Null(january.Total.UnitPrice);
        Assert.False(result.Analysis.Months[^1].RollingPriceValid);
    }

    [Fact]
    public async Task Falha_no_meio_preserva_a_revisao_e_a_retomada_nao_repete_etapas()
    {
        await SyncAsync();
        var before = await QueryAsync();
        AdvancePublication();
        Source.OnCall = call =>
        {
            if (call == "dados:Municipal:2026")
            {
                throw new SourceUnavailableException("rede");
            }
        };
        await Assert.ThrowsAsync<SourceUnavailableException>(() => SyncAsync());

        // A revisão anterior continua válida, inclusive para uma instância recém-aberta.
        var during = await QueryAsync();
        Assert.Equal(before.Revision, during.Revision);
        Assert.Equal(before.Analysis.Total, during.Analysis.Total);
        var status = Store().GetStatus();
        Assert.Equal((SyncState.Failed, "rede"), (status.State, status.Error));
        Assert.Equal(3, status.Pending!.CompletedStages);

        Source.OnCall = null;
        Source.Calls.Clear();
        Assert.Equal(SyncOutcome.Updated, await SyncAsync());
        Assert.Equal(["dados:Municipal:2026", "publicacao:General", "publicacao:Municipal"], Source.Calls);
        Assert.Equal(Period.End.Add(1), (await Reader().GetActiveRevisionAsync(Token))!.Coverage.End);
    }

    [Fact]
    public async Task Publicacao_que_muda_durante_a_aquisicao_nao_e_aceita()
    {
        await SyncAsync();
        var before = await QueryAsync();
        AdvancePublication();
        Source.OnCall = call =>
        {
            if (call == "dados:Municipal:2026")
            {
                Source.General = Source.General with { Updated = new DateOnly(2026, 5, 9) };
            }
        };
        await Assert.ThrowsAsync<ImportContractException>(() => SyncAsync());
        Assert.Equal(before.Revision, (await QueryAsync()).Revision);
        Assert.Null(Store().GetStatus().Pending);
    }

    [Fact]
    public async Task Transacao_abortada_na_ativacao_nao_deixa_estado_parcial()
    {
        await SyncAsync();
        var before = await QueryAsync();
        AdvancePublication();
        Tamper("CREATE TRIGGER falha BEFORE UPDATE ON active BEGIN SELECT RAISE(ABORT, 'simulada'); END", changesRows: false);
        await Assert.ThrowsAsync<ImportStoreException>(() => SyncAsync());
        Assert.Equal(before.Revision, (await QueryAsync()).Revision);
        Assert.Equal(1, Scalar("SELECT count(*) FROM revisions"));
        Assert.Equal(Period.Count * 2, Scalar("SELECT count(*) FROM manifest"));

        Tamper("DROP TRIGGER falha", changesRows: false);
        Assert.Equal(SyncOutcome.Updated, await SyncAsync());
    }

    [Fact]
    public async Task Revisao_retroativa_e_exclusao_substituem_o_mes_antigo_e_a_anterior_continua_fixavel()
    {
        await SyncAsync();
        var before = await QueryAsync();
        var november = Period.Start;
        Source.Facts.RemoveAll(fact => fact.Month == november && fact.Country == "Alemanha");
        var index = Source.Facts.FindIndex(fact => fact.Month == november && fact.Base == ImportBase.General);
        Source.Facts[index] = Source.Facts[index] with { FobCents = 999_00 };

        // Mesmos metadados: somente a auditoria integral percebe a mudança.
        Assert.Equal(SyncOutcome.Unchanged, await SyncAsync());
        Assert.Equal(SyncOutcome.Updated, await SyncAsync(audit: true));
        var after = await QueryAsync();
        Assert.Equal(999_00 + 11_00, after.Analysis.Months[0].Total.ValueCents);
        Assert.Equal(9, after.Analysis.Total.Records);
        var pinned = await QueryAsync(revision: before.Revision.Id);
        Assert.Equal(before.Analysis.Total, pinned.Analysis.Total);
    }

    [Fact]
    public async Task Auditoria_identica_preserva_a_revisao_e_limpa_a_execucao()
    {
        await SyncAsync();
        var before = await Reader().GetActiveRevisionAsync(Token);
        Assert.Equal(SyncOutcome.Unchanged, await SyncAsync(audit: true));
        Assert.Equal(before!.Id, (await Reader().GetActiveRevisionAsync(Token))!.Id);
        Assert.Equal(20 - 5, Scalar("SELECT count(*) FROM facts"));
    }

    [Fact]
    public async Task Auditoria_substitui_revisao_ativa_danificada()
    {
        await SyncAsync();
        Tamper("UPDATE facts SET fob = fob + 1 WHERE position = 0");
        Assert.Equal(SyncOutcome.Updated, await SyncAsync(audit: true));
        Assert.Equal(5 * (100_00 + 250_00 + (2 * 11_00)), (await QueryAsync()).Analysis.Total.ValueCents);
    }

    [Fact]
    public async Task Etapa_danificada_e_descartada_e_exige_nova_extracao()
    {
        await SyncAsync();
        AdvancePublication();
        Source.OnCall = call =>
        {
            if (call == "dados:Municipal:2026")
            {
                throw new SourceUnavailableException("rede");
            }
        };
        await Assert.ThrowsAsync<SourceUnavailableException>(() => SyncAsync());
        Tamper("UPDATE facts SET kg = kg + 1 WHERE partition_id = (SELECT max(id) FROM partitions)");
        Source.OnCall = null;
        await Assert.ThrowsAsync<StagingIntegrityException>(() => SyncAsync());
        var status = Store().GetStatus();
        Assert.True(status.ReextractRequired);
        Assert.Null(status.Pending);
        Assert.Equal(Period, status.Active!.Coverage);
        Assert.Equal(SyncOutcome.Updated, await SyncAsync(force: false));
    }

    [Fact]
    public async Task Pausa_da_fonte_fica_registrada_e_metadados_parciais_sao_reaproveitados()
    {
        Source.OnCall = call =>
        {
            if (call == "publicacao:Municipal")
            {
                throw new SourceRateLimitException(TimeSpan.FromSeconds(42));
            }
        };
        await Assert.ThrowsAsync<SourceRateLimitException>(() => SyncAsync());
        Assert.Equal(SyncState.Paused, Store().GetStatus().State);
        Assert.Contains("42", Store().GetStatus().Error);
        Source.OnCall = null;
        Source.Calls.Clear();
        await SyncAsync();
        Assert.Equal("publicacao:Municipal", Source.Calls[0]);
    }

    [Fact]
    public async Task Verificacao_recente_nao_consulta_a_fonte_e_expira()
    {
        await SyncAsync();
        Source.Calls.Clear();
        Assert.Equal(SyncOutcome.Throttled, await SyncAsync(force: false));
        Assert.Empty(Source.Calls);
        Clock.Now += TimeSpan.FromMinutes(6);
        Assert.Equal(SyncOutcome.Unchanged, await SyncAsync(force: false));
        Assert.Equal(2, Source.Calls.Count);
        Clock.Now += TimeSpan.FromDays(1);
        Assert.Equal(SyncOutcome.Unchanged, await SyncAsync(force: false));
        Assert.Equal(2 + 8, Source.Calls.Count);
    }

    [Fact]
    public async Task Cancelamento_preserva_etapas_e_revisao()
    {
        using var cancel = new CancellationTokenSource();
        Source.OnCall = call =>
        {
            if (call == "dados:General:2026")
            {
                cancel.Cancel();
            }
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SyncAsync(token: cancel.Token));
        var status = Store().GetStatus();
        Assert.Equal((SyncState.Cancelled, 2), (status.State, status.Pending!.CompletedStages));
        Assert.Null(status.Active);
    }

    [Fact]
    public async Task Base_mais_atrasada_limita_a_cobertura()
    {
        Source.Municipal = Source.Municipal with { Latest = new Month(2026, 2) };
        await SyncAsync();
        Assert.Equal(new Month(2026, 2), (await Reader().GetActiveRevisionAsync(Token))!.Coverage.End);
    }

    [Fact]
    public async Task Mes_futuro_ou_codigo_nao_pedido_e_recusado()
    {
        Source.General = Source.General with { Latest = new Month(2026, 5) };
        await Assert.ThrowsAsync<ImportContractException>(() => SyncAsync());
        Source.General = Source.Municipal;
        Source.Facts.Add(StubSource.Fact(Period.End, "39100019", "China", 1, 1));
        await Assert.ThrowsAsync<ImportContractException>(() => SyncAsync());
        Assert.Null(Store().GetStatus().Active);
    }

    [Fact]
    public async Task Duplicata_identica_e_aceita_e_divergente_e_recusada()
    {
        Source.Facts.Add(Source.Facts[0]);
        await SyncAsync();
        Assert.Equal(10, (await QueryAsync()).Analysis.Total.Records);
        Source.Facts.Add(Source.Facts[0] with { FobCents = 1 });
        await Assert.ThrowsAsync<ImportContractException>(() => SyncAsync(audit: true));
        Assert.Equal(10, (await QueryAsync()).Analysis.Total.Records);
    }

    [Fact]
    public async Task Apenas_um_escritor_por_base()
    {
        var store = Store();
        using (store.AcquireWriter())
        {
            await Assert.ThrowsAsync<StoreBusyException>(() => SyncAsync());
        }

        Assert.Equal(SyncOutcome.Updated, await SyncAsync());
    }

    [Fact]
    public async Task Leitores_simultaneos_nunca_misturam_revisoes()
    {
        await SyncAsync();
        var expected = new System.Collections.Concurrent.ConcurrentDictionary<long, BigInteger>();
        var seen = new System.Collections.Concurrent.ConcurrentBag<ImportQueryResult>();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var readers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            var reader = Reader();
            while (!stop.IsCancellationRequested)
            {
                var result = await reader.QueryAsync(new Selection { Period = Period }, null, CancellationToken.None);
                seen.Add(result);
            }
        }, Token)).ToArray();
        for (var round = 1; round <= 12; round++)
        {
            for (var index = 0; index < Source.Facts.Count; index++)
            {
                Source.Facts[index] = Source.Facts[index] with { FobCents = round * 1_000 };
            }

            await SyncAsync(audit: true);
            var active = await QueryAsync();
            expected[active.Revision.Id] = active.Analysis.Total.ValueCents;
        }

        await stop.CancelAsync();
        await Task.WhenAll(readers);
        Assert.NotEmpty(seen);
        Assert.All(seen, result =>
        {
            // Indicadores e registros da mesma resposta precisam vir da mesma revisão.
            Assert.Equal(result.Analysis.Total.ValueCents, result.Records.Rows.Aggregate(BigInteger.Zero, (sum, row) => sum + row.ValueCents));
            Assert.True(!expected.TryGetValue(result.Revision.Id, out var value) || value == result.Analysis.Total.ValueCents);
        });
        Assert.True(seen.Select(result => result.Revision.Id).Distinct().Count() > 1);
    }

    [Fact]
    public async Task Consulta_em_andamento_e_interrompida_no_SQLite()
    {
        await SyncAsync();
        using var connection = SqliteAccess.Open(Database, SqliteOpenMode.ReadWrite);
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        using var interrupt = connection.InterruptOn(cancel.Token);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var error = Assert.Throws<SqliteException>(() =>
            connection.Scalar<long>("WITH RECURSIVE n(v) AS (SELECT 1 UNION ALL SELECT v + 1 FROM n) SELECT sum(v & 1) FROM n"));
        Assert.IsType<OperationCanceledException>(SqliteAccess.Translate(error, cancel.Token));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Texto_da_busca_e_filtros_nao_entram_no_SQL()
    {
        await SyncAsync();
        var result = await QueryAsync(new Selection { Period = Period, Search = "' OR 1=1 --", Countries = ["China"] });
        Assert.Equal(0, result.Records.Total);
        Assert.Equal(5, result.Analysis.Total.Records);
        result = await QueryAsync(new Selection { Period = Period, Countries = ["China') OR 1=1 --"] });
        Assert.Equal(0, result.Analysis.Total.Records);
    }

    [Fact]
    public void Arquivo_de_outro_aplicativo_ou_versao_futura_e_recusado()
    {
        using (var connection = new SqliteConnection($"Data Source={Database};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE outra(x)";
            command.ExecuteNonQuery();
        }

        Assert.Throws<ImportStoreException>(() => Store().GetStatus());
        File.Delete(Database);
        _ = Store();
        Tamper("PRAGMA user_version=99", changesRows: false);
        Assert.Throws<ImportStoreException>(() => Store().GetStatus());
    }

    [Fact]
    public async Task Catalogos_de_fontes_diferentes_nao_se_misturam()
    {
        await SyncAsync();
        var other = new ImportCatalog(Catalog.Codes, "outra-fonte");
        _ = new SqliteImportStore(Database, other, Clock);
        Assert.Null(await new SqliteImportReader(Database, other).GetActiveRevisionAsync(Token));
    }

    [Fact]
    public void Chave_de_preco_ordena_razoes_exatas()
    {
        (long Value, long Kg)[] ratios = [(1, 3), (333_333_333_333_333_333, 1_000_000_000_000_000_000), (long.MaxValue, 1), (long.MaxValue - 1, 1), (long.MaxValue - 1, long.MaxValue), (1, long.MaxValue), (2, 6), (0, 5)];
        foreach (var left in ratios)
        {
            foreach (var right in ratios)
            {
                var exact = ExactRatio.Create(left.Value, left.Kg)!.Value.CompareTo(ExactRatio.Create(right.Value, right.Kg)!.Value);
                var key = PriceKey.Create(left.Value, left.Kg).AsSpan().SequenceCompareTo(PriceKey.Create(right.Value, right.Kg));
                Assert.Equal(Math.Sign(exact), Math.Sign(key));
            }
        }
    }

    [Fact]
    public async Task Fonte_sintetica_avanca_revisa_e_demonstra_cada_falha()
    {
        var statePath = Path.Combine(Folder, "fonte.json");
        var source = new SyntheticComexSource(statePath);
        var catalog = ImportCatalog.Default(source.Name);
        var store = new SqliteImportStore(Database, catalog);
        var reader = new SqliteImportReader(Database, catalog);
        var options = SyncOptions.Default with { FirstMonth = new Month(2025, 1) };
        Task<SyncOutcome> Sync() => new ImportSynchronizer(store, source, options).SynchronizeAsync(true, false, null, Token);
        Assert.Equal(SyncOutcome.Updated, await Sync());
        var first = await reader.QueryAsync(new Selection { Period = new MonthRange(options.FirstMonth, new Month(2026, 9)) }, null, Token);

        source.PublishNext();
        foreach (var fault in new[] { SyntheticFault.ConnectionLost, SyntheticFault.RateLimited, SyntheticFault.PublicationChanged })
        {
            source.Fault = fault;
            await Assert.ThrowsAnyAsync<Exception>(Sync);
            Assert.Equal(first.Revision, await reader.GetActiveRevisionAsync(Token));
        }

        // A publicação avançada é conservada ao reabrir; a falha simulada, não.
        source = new SyntheticComexSource(statePath);
        Assert.Equal(1, source.Release);
        Assert.Equal(SyncOutcome.Updated, await Sync());
        var second = await reader.QueryAsync(first.Selection, null, Token);
        Assert.Equal(new Month(2026, 10), second.Revision.Coverage.End);
        Assert.True(second.Analysis.Total.Records < first.Analysis.Total.Records);
    }

    private void AdvancePublication()
    {
        var next = Period.End.Add(1);
        Source.General = Source.Municipal = new BasePublication(next, new DateOnly(2026, 5, 6));
        Clock.Now = new DateTimeOffset(2026, 5, 10, 12, 0, 0, TimeSpan.Zero);
        Source.Facts.Add(StubSource.Fact(next, "29161220", "Índia", 70_00, 7));
        Source.Facts.Add(StubSource.CityFact(next, "2916", "Índia", 60_00, 7));
    }

    private long Scalar(string sql)
    {
        using var connection = SqliteAccess.Open(Database, SqliteOpenMode.ReadWrite);
        return connection.Scalar<long>(sql);
    }
}
