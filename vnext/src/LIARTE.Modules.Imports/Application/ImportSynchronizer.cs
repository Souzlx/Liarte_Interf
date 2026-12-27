using System.Text.Json;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Application;

/// <param name="AuditInterval">Reextração integral periódica: detecta revisões que conservam os mesmos metadados.</param>
/// <param name="CheckInterval">Agrupa verificações próximas da publicação.</param>
/// <param name="MetadataLifetime">Limita o reaproveitamento de uma resposta parcial de metadados.</param>
public sealed record SyncOptions(Month FirstMonth, TimeSpan AuditInterval, TimeSpan CheckInterval, TimeSpan MetadataLifetime)
{
    public static readonly SyncOptions Default = new(Month.First, TimeSpan.FromSeconds(86_400), TimeSpan.FromSeconds(300), TimeSpan.FromSeconds(86_400));
}

/// <summary>Como terminou uma tentativa de atualizar a base.</summary>
public enum SyncOutcome
{
    /// <summary>Uma verificação recente ainda é válida; a fonte não foi consultada.</summary>
    Throttled,

    /// <summary>A fonte foi verificada e a revisão ativa foi preservada.</summary>
    Unchanged,

    /// <summary>Uma nova revisão integral foi ativada.</summary>
    Updated,
}

/// <param name="Fraction">Entre 0 e 1 quando mensurável; nulo quando não há estimativa.</param>
/// <param name="Message">Etapa em andamento.</param>
public sealed record SyncProgress(double? Fraction, string Message);

/// <summary>
/// Aquisição retomável com um escritor por base. Só troca a revisão ativa depois de concluir o plano,
/// conferir as duas bases e confirmar que a publicação não mudou durante a aquisição.
/// </summary>
public sealed class ImportSynchronizer(IImportStore store, IComexSource source, SyncOptions options, TimeProvider? time = null)
{
    private const string InitialCheckpoint = "metadata:initial";
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <param name="force">Ignora o intervalo de verificação. Não encurta pausas da fonte.</param>
    /// <param name="audit">Exige reextração integral mesmo com a mesma publicação.</param>
    /// <param name="progress">Recebe o andamento.</param>
    /// <param name="cancellationToken">Cancela sem descartar etapas aceitas nem a revisão ativa.</param>
    public async Task<SyncOutcome> SynchronizeAsync(
        bool force, bool audit, IProgress<SyncProgress>? progress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Falhar aqui não altera o estado de um escritor que já esteja trabalhando.
        using var writer = store.AcquireWriter();
        long? run = null;
        try
        {
            var before = store.GetStatus();
            var auditRecent = IsRecent(before.LastFullSync, options.AuditInterval);
            if (before.Pending is null && !force && !audit && !before.ReextractRequired && auditRecent
                && before.State is (SyncState.Ready or SyncState.Idle)
                && Covers(before, before.Active?.Publication) && IsRecent(before.LastCheck, options.CheckInterval))
            {
                return SyncOutcome.Throttled;
            }

            store.RecordState(SyncState.Checking);
            progress?.Report(new SyncProgress(null, "Verificando a publicação da fonte"));
            Publication publication;
            if (before.Pending is { } pending && pending.Period == PlannedPeriod(pending.Publication))
            {
                publication = pending.Publication;
                run = pending.Id;
            }
            else
            {
                if (before.Pending is { } outdated)
                {
                    store.AbandonRun(outdated.Id);
                    store.ClearCheckpoint(FinalCheckpoint(outdated.Id));
                }

                publication = await ReadPublicationAsync(InitialCheckpoint, cancellationToken).ConfigureAwait(false);
                store.RecordCheck(publication);
                var period = PlannedPeriod(publication)
                    ?? throw new ImportContractException("A publicação da fonte ainda não cobre o início solicitado.");
                if (!audit && !before.ReextractRequired && auditRecent && Covers(before, publication) && before.Active?.Publication == publication)
                {
                    store.RecordState(SyncState.Ready);
                    return SyncOutcome.Unchanged;
                }

                run = store.BeginRun(publication, period);
            }

            store.RecordState(SyncState.Syncing);
            await AcquireAsync(run.Value, PlannedPeriod(publication)!, progress, cancellationToken).ConfigureAwait(false);
            progress?.Report(new SyncProgress(0.95, "Conferindo a publicação antes de concluir"));
            var finalKey = FinalCheckpoint(run.Value);
            if (await ReadPublicationAsync(finalKey, cancellationToken).ConfigureAwait(false) != publication)
            {
                store.AbandonRun(run.Value);
                store.ClearCheckpoint(InitialCheckpoint);
                throw new ImportContractException("A publicação mudou durante a aquisição. A base aceita foi preservada.");
            }

            store.RecordCheck(publication);
            progress?.Report(new SyncProgress(0.97, "Validando e publicando a nova revisão"));
            return store.Publish(run.Value, cancellationToken) ? SyncOutcome.Updated : SyncOutcome.Unchanged;
        }
        catch (Exception exception)
        {
            RecordFailure(exception, run, cancellationToken);
            if (cancellationToken.IsCancellationRequested && exception is not OperationCanceledException)
            {
                throw new OperationCanceledException("A atualização foi cancelada.", exception, cancellationToken);
            }

            throw;
        }
    }

    private async Task AcquireAsync(long run, MonthRange period, IProgress<SyncProgress>? progress, CancellationToken cancellationToken)
    {
        var stages = period.CalendarYears().SelectMany(year => new[] { (ImportBase.General, year), (ImportBase.Municipal, year) }).ToArray();
        for (var index = 0; index < stages.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (importBase, window) = stages[index];
            var name = importBase == ImportBase.General ? "geral" : "municipal";
            progress?.Report(new SyncProgress(0.05 + (0.9 * index / stages.Length), $"Atualizando {window.Start.Year} · base {name}"));
            if (store.HasStage(run, importBase, window))
            {
                continue;
            }

            var startedAt = _time.GetUtcNow();
            var facts = await source.FetchAsync(importBase, store.Catalog.CodesFor(importBase), window, cancellationToken).ConfigureAwait(false);
            store.WriteStage(run, importBase, window, facts, startedAt, _time.GetUtcNow(), cancellationToken);
        }
    }

    private void RecordFailure(Exception exception, long? run, CancellationToken cancellationToken)
    {
        // Uma etapa concluída porém danificada faria toda retomada falhar no mesmo ponto. A execução é
        // descartada e a próxima tentativa readquire os dados; a revisão ativa não é tocada.
        if (exception is StagingIntegrityException && run is { } corrupt)
        {
            store.AbandonRun(corrupt, corrupt: true);
            store.ClearCheckpoint(FinalCheckpoint(corrupt));
        }

        if (cancellationToken.IsCancellationRequested)
        {
            store.RecordState(SyncState.Cancelled);
        }
        else
        {
            store.RecordState(exception is SourceRateLimitException ? SyncState.Paused : SyncState.Failed, exception.Message);
        }
    }

    /// <summary>
    /// Cada endpoint de metadados aceito é persistido: uma pausa no segundo não repete o primeiro.
    /// O checkpoint concluído é consumido, para não passar por uma verificação nova depois.
    /// </summary>
    private async Task<Publication> ReadPublicationAsync(string key, CancellationToken cancellationToken)
    {
        var saved = LoadCheckpoint(key);
        foreach (var importBase in Enum.GetValues<ImportBase>())
        {
            if (saved.ContainsKey(importBase))
            {
                continue;
            }

            var publication = await source.GetPublicationAsync(importBase, cancellationToken).ConfigureAwait(false);
            var now = _time.GetUtcNow();
            if (publication.Latest > Month.FromDate(now))
            {
                throw new ImportContractException("A fonte informou um mês de publicação futuro.");
            }

            saved[importBase] = new MetadataEntry(publication.Latest.ToString(), publication.Updated.ToString("O"), now);
            store.PutCheckpoint(key, JsonSerializer.Serialize(saved));
        }

        store.ClearCheckpoint(key);
        return new Publication(saved[ImportBase.General].Publication, saved[ImportBase.Municipal].Publication);
    }

    private Dictionary<ImportBase, MetadataEntry> LoadCheckpoint(string key)
    {
        try
        {
            var saved = store.GetCheckpoint(key) is { } payload
                ? JsonSerializer.Deserialize<Dictionary<ImportBase, MetadataEntry>>(payload) ?? []
                : [];
            return saved.Where(pair => IsRecent(pair.Value.ReceivedAt, options.MetadataLifetime) && pair.Value.Publication is not null)
                .ToDictionary(pair => pair.Key, pair => pair.Value);
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            return [];
        }
    }

    private MonthRange? PlannedPeriod(Publication publication) =>
        publication.CommonLatest >= options.FirstMonth ? new MonthRange(options.FirstMonth, publication.CommonLatest) : null;

    private bool Covers(SyncStatus status, Publication? publication) =>
        publication is not null && status.Active is { } active && active.Coverage == PlannedPeriod(publication);

    private bool IsRecent(DateTimeOffset? instant, TimeSpan interval) =>
        instant is { } value && _time.GetUtcNow() - value is var elapsed && elapsed >= TimeSpan.Zero && elapsed < interval;

    private static string FinalCheckpoint(long run) => $"metadata:final:{run}";

    private sealed record MetadataEntry(string Latest, string Updated, DateTimeOffset ReceivedAt)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public BasePublication Publication => new(Month.Parse(Latest), DateOnly.ParseExact(Updated, "O"));
    }
}
