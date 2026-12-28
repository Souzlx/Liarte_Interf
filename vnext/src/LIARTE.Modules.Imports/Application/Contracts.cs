using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Application;

/// <summary>O período pedido não possui cobertura local completa. Não equivale a zero.</summary>
public sealed class CoverageUnavailableException(string message) : Exception(message);

/// <summary>A base local não pôde ser lida ou gravada; a última revisão válida permanece no arquivo.</summary>
public class ImportStoreException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Outra sincronização reservou a gravação desta base.</summary>
public sealed class StoreBusyException(string message, Exception? inner = null) : ImportStoreException(message, inner);

/// <summary>Uma execução em preparação falhou na conferência. A revisão ativa não foi alterada.</summary>
public sealed class StagingIntegrityException(string message) : ImportStoreException(message);

/// <summary>A fonte não respondeu ou recusou o pedido.</summary>
public class SourceUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>A fonte pediu uma pausa (HTTP 429). O prazo é respeitado integralmente.</summary>
public sealed class SourceRateLimitException(TimeSpan retryAfter)
    : SourceUnavailableException($"A fonte solicitou uma pausa. Aguarde {Math.Ceiling(retryAfter.TotalSeconds):0} s antes de tentar novamente.")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}

/// <summary>Publicação de uma das bases: último mês disponível e data em que a fonte a atualizou.</summary>
public sealed record BasePublication(Month Latest, DateOnly Updated);

/// <summary>Publicação observada nas duas bases. Metadados iguais não provam que as linhas são iguais.</summary>
public sealed record Publication(BasePublication General, BasePublication Municipal)
{
    /// <summary>Último mês coberto pelas duas bases.</summary>
    public Month CommonLatest => General.Latest < Municipal.Latest ? General.Latest : Municipal.Latest;
}

/// <summary>Contrato de aquisição. Consultas da interface nunca o utilizam.</summary>
public interface IComexSource
{
    /// <summary>Identifica a origem no catálogo; bases de origens diferentes não se misturam.</summary>
    string Name { get; }

    Task<BasePublication> GetPublicationAsync(ImportBase importBase, CancellationToken cancellationToken);

    /// <summary>Uma etapa: uma base, dentro de um único ano civil. Lista vazia é uma resposta válida.</summary>
    Task<IReadOnlyList<TradeFact>> FetchAsync(ImportBase importBase, IReadOnlyList<string> codes, MonthRange period, CancellationToken cancellationToken);
}

/// <summary>Identidade e proveniência da revisão que produziu um resultado.</summary>
public sealed record RevisionInfo(
    long Id, string Digest, MonthRange Coverage, Publication Publication, DateTimeOffset AcceptedAt, DateTimeOffset CheckedAt, string Source)
{
    /// <summary>Prefixo reservado às fontes simuladas; identifica dados sintéticos em qualquer tela ou exportação.</summary>
    public const string SimulatedPrefix = "sintetica-";

    public bool IsSimulated => Source.StartsWith(SimulatedPrefix, StringComparison.Ordinal);
}

/// <summary>Registro como a fonte publica: um mês, produto, país, UF e local. Não corresponde a um embarque.</summary>
public sealed record ImportRecord(long Ordinal, TradeFact Fact, string Product, string StateCode, string Country)
{
    public long ValueCents => Fact.FobCents + (Fact.FreightCents ?? 0) + (Fact.InsuranceCents ?? 0);
    public ExactRatio? UnitPrice => ExactRatio.Create(ValueCents, 100 * (System.Numerics.BigInteger)Fact.Kg);
}

/// <summary>Página de registros e o total do recorte inteiro.</summary>
public sealed record RecordPage(IReadOnlyList<ImportRecord> Rows, long Total, int Page, int Pages);

/// <summary>O que cerca o recorte na tela, lido junto com ele.</summary>
/// <param name="Timeline">Os mesmos filtros em todos os meses do gráfico.</param>
/// <param name="Origins">O recorte com todas as origens, para que as não escolhidas continuem à vista.</param>
/// <param name="Whole">O todo da participação.</param>
/// <param name="Before">Para um único mês, o mês anterior; nulo sem cobertura ou com mais de um mês.</param>
public sealed record Surroundings(MarketAnalysis Timeline, MarketAnalysis Origins, MarketAnalysis Whole, MarketAnalysis? Before);

/// <summary>Indicadores, séries, origens e página lidos da mesma revisão, na mesma transação.</summary>
/// <param name="Selection">Recorte validado.</param>
/// <param name="Revision">Revisão que produziu todos os números.</param>
/// <param name="Analysis">Indicadores do período.</param>
/// <param name="Records">Página de registros.</param>
/// <param name="Previous">Os mesmos filtros nos mesmos meses do ano anterior; nulo quando a base não cobre esse período inteiro.</param>
/// <param name="Nearby">O que cerca o recorte; nulo quando é o próprio recorte.</param>
public sealed record ImportQueryResult(
    Selection Selection, RevisionInfo Revision, MarketAnalysis Analysis, RecordPage Records, MarketAnalysis? Previous = null, Surroundings? Nearby = null)
{
    public Surroundings Around => Nearby ?? new Surroundings(Analysis, Analysis, Analysis, null);
}

/// <summary>Produto disponível no filtro: código, nome curto e descrição oficial.</summary>
public sealed record CodeOption(string Code, string Name, string Description);

/// <summary>Valores que existem na base e podem ser filtrados. É também a lista de nomes que o Assistente reconhece.</summary>
public sealed record FilterOptions(
    IReadOnlyList<CodeOption> Codes, IReadOnlyList<string> Countries, IReadOnlyList<string> States, IReadOnlyList<string> Places);

/// <summary>Consultas locais. Nenhum método acessa a rede.</summary>
public interface IImportReader
{
    Task<RevisionInfo?> GetActiveRevisionAsync(CancellationToken cancellationToken);

    /// <param name="selection">Recorte solicitado.</param>
    /// <param name="revisionId">Fixa uma revisão ainda retida; nulo usa a ativa.</param>
    /// <param name="cancellationToken">Interrompe a leitura no SQLite.</param>
    Task<ImportQueryResult> QueryAsync(Selection selection, long? revisionId, CancellationToken cancellationToken);

    Task<FilterOptions> GetOptionsAsync(MonthRange period, ImportBase importBase, CancellationToken cancellationToken);
}

/// <summary>Situação da atualização da base. "Paused" significa que a fonte pediu para esperar.</summary>
public enum SyncState
{
    Idle,
    Checking,
    Syncing,
    Ready,
    Paused,
    Failed,
    Cancelled,
}

/// <summary>Atualização começada e ainda não publicada, que continua da última etapa aceita.</summary>
public sealed record PendingRun(long Id, Publication Publication, MonthRange Period, int CompletedStages, int PlannedStages);

/// <summary>Retrato da atualização da base: situação, última conferência, revisão em uso e execução pendente.</summary>
public sealed record SyncStatus(
    SyncState State, string Error, DateTimeOffset? LastCheck, DateTimeOffset? LastFullSync, Publication? CheckedPublication,
    bool ReextractRequired, RevisionInfo? Active, PendingRun? Pending);

/// <summary>Gravação da sincronização: etapas imutáveis e publicação atômica.</summary>
public interface IImportStore
{
    ImportCatalog Catalog { get; }

    /// <summary>Reserva única entre processos. O sistema a libera se o processo terminar.</summary>
    IDisposable AcquireWriter();

    SyncStatus GetStatus();
    void RecordState(SyncState state, string error = "");
    void RecordCheck(Publication publication);

    long BeginRun(Publication publication, MonthRange period);
    void AbandonRun(long runId, bool corrupt = false);
    bool HasStage(long runId, ImportBase importBase, MonthRange period);

    void WriteStage(
        long runId, ImportBase importBase, MonthRange period, IReadOnlyList<TradeFact> facts,
        DateTimeOffset startedAt, DateTimeOffset receivedAt, CancellationToken cancellationToken);

    /// <summary>Verdadeiro quando uma nova revisão foi ativada; falso quando a ativa foi preservada por ser idêntica.</summary>
    bool Publish(long runId, CancellationToken cancellationToken);

    /// <summary>Checkpoint opcional; conteúdo inválido é tratado como ausente.</summary>
    string? GetCheckpoint(string key);
    void PutCheckpoint(string key, string payload);
    void ClearCheckpoint(string key);
}
