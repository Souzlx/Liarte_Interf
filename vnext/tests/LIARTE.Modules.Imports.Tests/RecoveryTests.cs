using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace LIARTE.Modules.Imports.Tests;

public sealed class RecoveryTests : StoreTest
{
    private string Backups => Path.Combine(Folder, "copias");

    [Fact]
    public async Task Copia_verificada_restaura_a_mesma_revisao_em_arquivo_novo()
    {
        await SyncAsync();
        var service = new SqliteBackupService(Database, Catalog, Backups);
        var copy = service.EnsureBackup(Token)!;
        Assert.Equal(copy, service.EnsureBackup(Token));
        var restored = Path.Combine(Folder, "restaurada", "importacoes.sqlite3");
        service.RestoreToNewFile(copy, restored, Token);
        var expected = await QueryAsync();
        var actual = await new SqliteImportReader(restored, Catalog).QueryAsync(new Selection { Period = Period }, null, Token);
        Assert.Equal(expected.Revision, actual.Revision);
        Assert.Equal(expected.Analysis.Total, actual.Analysis.Total);
        Assert.Throws<ImportStoreException>(() => service.RestoreToNewFile(copy, Database, Token));
    }

    [Fact]
    public async Task Copia_adulterada_e_recusada()
    {
        await SyncAsync();
        var service = new SqliteBackupService(Database, Catalog, Backups);
        var copy = service.EnsureBackup(Token)!;
        var file = Path.Combine(copy, "importacoes.sqlite3");
        var bytes = await File.ReadAllBytesAsync(file, Token);
        bytes[^10] ^= 1;
        await File.WriteAllBytesAsync(file, bytes, Token);
        Assert.Throws<ImportStoreException>(() => service.Verify(copy, Token));
        Assert.Throws<ImportStoreException>(() => service.RestoreToNewFile(copy, Path.Combine(Folder, "nova.sqlite3"), Token));
    }

    [Fact]
    public async Task Restaurar_troca_a_base_e_guarda_a_anterior()
    {
        var store = Store();
        await SyncAsync();
        var service = new SqliteBackupService(Database, Catalog, Backups);
        service.EnsureBackup(Token);
        var first = await QueryAsync();
        Source.Facts[0] = Source.Facts[0] with { FobCents = 999_00 };
        await SyncAsync(audit: true);
        var second = await QueryAsync();
        Assert.NotEqual(first.Revision.Digest, second.Revision.Digest);
        service.EnsureBackup(Token);
        Assert.Equal([second.Revision.Id, first.Revision.Id], service.List().OrderByDescending(copy => copy.Revision).Select(copy => copy.Revision));

        var chosen = service.List().Single(copy => copy.Revision == first.Revision.Id);
        Assert.Equal(first.Revision.Coverage, chosen.Coverage);
        var previous = service.Restore(chosen.Name, Token)!;

        var restored = await QueryAsync();
        Assert.Equal(first.Revision, restored.Revision);
        Assert.Equal(first.Analysis.Total, restored.Analysis.Total);
        var kept = await new SqliteImportReader(Path.Combine(previous, "importacoes.sqlite3"), Catalog).QueryAsync(new Selection { Period = Period }, null, Token);
        Assert.Equal(second.Analysis.Total, kept.Analysis.Total);
        Assert.Empty(Directory.GetFiles(Folder, "*.restaurando-*"));

        // Quem já estava com a base aberta continua dela, e a atualização seguinte avança normalmente.
        Assert.Equal(first.Revision.Id, store.GetStatus().Active!.Id);
        await Synchronizer(store).SynchronizeAsync(true, true, null, Token);
        Assert.Equal(second.Analysis.Total, (await QueryAsync()).Analysis.Total);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Base_ilegivel_e_recuperada_por_uma_copia(bool journal)
    {
        await SyncAsync();
        var service = new SqliteBackupService(Database, Catalog, Backups);
        service.EnsureBackup(Token);
        var expected = await QueryAsync();
        var garbage = new byte[8192];
        new Random(7).NextBytes(garbage);
        await File.WriteAllBytesAsync(Database, garbage, Token);
        if (journal)
        {
            await File.WriteAllBytesAsync(Database + "-wal", garbage, Token);
        }

        var store = Store();
        Assert.Throws<ImportStoreException>(() => store.GetStatus());
        var previous = service.Restore(Assert.Single(service.List()).Name, Token)!;
        Assert.Equal(expected.Revision.Id, store.GetStatus().Active!.Id);
        Assert.Equal(expected.Analysis.Total, (await QueryAsync()).Analysis.Total);
        Assert.Equal(garbage, await File.ReadAllBytesAsync(Path.Combine(previous, "importacoes.sqlite3"), Token));
    }

    /// <summary>Um antivírus ou uma tela ainda carregando seguram o arquivo por um instante.</summary>
    [Fact]
    public async Task Restaurar_espera_quem_segura_o_arquivo_por_um_instante()
    {
        await SyncAsync();
        var service = new SqliteBackupService(Database, Catalog, Backups);
        var name = Path.GetFileName(service.EnsureBackup(Token)!);
        var expected = await QueryAsync();
        var held = new FileStream(Database, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var release = Task.Run(async () =>
        {
            await Task.Delay(700, Token);
            await held.DisposeAsync();
        }, Token);

        Assert.NotNull(service.Restore(name, Token));
        await release;
        Assert.Equal(expected.Revision.Id, (await QueryAsync()).Revision.Id);
        Assert.Equal(expected.Analysis.Total, (await QueryAsync()).Analysis.Total);
    }

    /// <summary>Se ninguém soltar o arquivo, a base continua no lugar e utilizável.</summary>
    [Fact]
    public async Task Restaurar_desiste_sem_perder_a_base()
    {
        await SyncAsync();
        var service = new SqliteBackupService(Database, Catalog, Backups);
        var name = Path.GetFileName(service.EnsureBackup(Token)!);
        var expected = await QueryAsync();
        await using (new FileStream(Database, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.ThrowsAny<ImportStoreException>(() => service.Restore(name, Token));
        }

        Assert.Equal(expected.Revision, (await QueryAsync()).Revision);
        await SyncAsync(audit: true);
    }

    [Fact]
    public async Task Restaurar_recusa_base_em_uso_copia_ruim_e_nome_estranho()
    {
        await SyncAsync();
        var service = new SqliteBackupService(Database, Catalog, Backups);
        var copy = service.EnsureBackup(Token)!;
        var name = Path.GetFileName(copy);
        var expected = await QueryAsync();
        using (Store().AcquireWriter())
        {
            Assert.Throws<StoreBusyException>(() => service.Restore(name, Token));
        }

        await Reader().ReadSnapshotAsync(Period, expected.Revision.Id, snapshot =>
        {
            snapshot.Read(new Selection { Period = Period }, Period.Start);
            Assert.ThrowsAny<ImportStoreException>(() => service.Restore(name, Token));
            return 0;
        }, Token);
        Assert.Throws<ImportStoreException>(() => service.Restore("..", Token));
        Assert.Throws<ImportStoreException>(() => service.Restore(Path.Combine("..", name), Token));

        var file = Path.Combine(copy, "importacoes.sqlite3");
        var bytes = await File.ReadAllBytesAsync(file, Token);
        bytes[^10] ^= 1;
        await File.WriteAllBytesAsync(file, bytes, Token);
        Assert.Throws<ImportStoreException>(() => service.Verify(copy, Token));
        Assert.Throws<ImportStoreException>(() => service.Restore(name, Token));
        Assert.Equal(expected.Revision, (await QueryAsync()).Revision);
        Assert.False(Directory.Exists(Path.Combine(Backups, "substituidas")));
        await SyncAsync(audit: true);
    }

    [Fact]
    public async Task Base_danificada_nao_gera_copia_aceita()
    {
        await SyncAsync();
        Tamper("UPDATE facts SET kg = kg + 1 WHERE position = 0");
        var service = new SqliteBackupService(Database, Catalog, Backups);
        Assert.Throws<StagingIntegrityException>(() => service.EnsureBackup(Token));
        Assert.Empty(Directory.GetDirectories(Backups));
    }

    [Fact]
    public async Task Retencao_mantem_somente_as_copias_recentes()
    {
        var service = new SqliteBackupService(Database, Catalog, Backups, keep: 2);
        for (var round = 1; round <= 4; round++)
        {
            Source.Facts[0] = Source.Facts[0] with { FobCents = round };
            await SyncAsync(audit: true);
            service.EnsureBackup(Token);
        }

        Assert.Equal(2, Directory.GetDirectories(Backups).Length);
    }

    [Fact]
    public void Sessao_recupera_a_copia_anterior_e_ignora_conteudo_adulterado()
    {
        var path = Path.Combine(Folder, "sessao.json");
        var session = new JsonQuerySessionStore(path, Catalog);
        Assert.Null(session.Load());
        var first = new Selection { Period = Period, Countries = ["China"], Sort = SortColumn.Cif, Descending = true };
        var second = first with { Search = "santos" };
        session.Save(first);
        session.Save(second);
        Assert.Equal("santos", session.Load()!.Search);
        File.WriteAllText(path, File.ReadAllText(path).Replace("santos", "outros", StringComparison.Ordinal));
        var recovered = session.Load()!;
        Assert.Equal(("", SortColumn.Cif, true), (recovered.Search, recovered.Sort, recovered.Descending));
        Assert.Equal(["China"], recovered.Countries);
        Assert.Null(new JsonQuerySessionStore(path, new ImportCatalog(["29161220"], "outra")).Load());
    }

    [Fact]
    public async Task Coordenador_agrupa_pedidos_e_nao_propaga_falhas()
    {
        using var gate = new ManualResetEventSlim();
        Source.OnCall = call =>
        {
            if (call == "dados:General:2025")
            {
                gate.Wait(Token);
            }
        };
        await using var coordinator = Coordinator();
        var first = coordinator.RequestAsync(force: true);
        var second = coordinator.RequestAsync(force: true);
        Assert.Same(first, second);
        Assert.True(coordinator.IsRunning);
        gate.Set();
        Assert.Equal(SyncOutcome.Updated, await first);
        Assert.NotNull(coordinator.LastBackup);

        Source.OnCall = _ => throw new SourceUnavailableException("fora do ar");
        Assert.Null(await coordinator.RequestAsync(force: true));
        Assert.Equal(SyncState.Failed, coordinator.GetStatus().State);
        Assert.NotNull(coordinator.GetStatus().Active);
    }

    [Fact]
    public async Task Coordenador_respeita_a_pausa_mesmo_em_pedido_manual()
    {
        Source.OnCall = _ => throw new SourceRateLimitException(TimeSpan.FromSeconds(60));
        await using var coordinator = Coordinator();
        Assert.Null(await coordinator.RequestAsync(force: true));
        Source.OnCall = null;
        Source.Calls.Clear();
        Assert.Null(await coordinator.RequestAsync(force: true));
        Assert.Empty(Source.Calls);
        Clock.Now += TimeSpan.FromSeconds(61);
        Assert.Equal(SyncOutcome.Updated, await coordinator.RequestAsync(force: true));
    }

    [Fact]
    public async Task Coordenador_cancela_e_avisa_apos_concluir()
    {
        var started = new TaskCompletionSource();
        using var release = new ManualResetEventSlim();
        Source.OnCall = call =>
        {
            if (call == "dados:General:2025")
            {
                started.SetResult();
                release.Wait(Token);
            }
        };
        await using var coordinator = Coordinator();
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = coordinator.RequestAsync(force: true);
        await started.Task;
        coordinator.Changed += () =>
        {
            if (!coordinator.IsRunning)
            {
                idle.TrySetResult();
            }
        };
        coordinator.Cancel();
        release.Set();
        Assert.Null(await request);
        await idle.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        Assert.Equal(SyncState.Cancelled, coordinator.GetStatus().State);
        Assert.Null(coordinator.Progress);
    }

    private SyncCoordinator Coordinator()
    {
        var store = Store();
        return new SyncCoordinator(
            Synchronizer(store), store, new SqliteBackupService(Database, Catalog, Backups), Options, NullLogger<SyncCoordinator>.Instance, Clock);
    }
}
