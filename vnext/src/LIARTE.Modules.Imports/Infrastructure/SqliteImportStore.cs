using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LIARTE.Modules.Imports.Infrastructure;

/// <summary>
/// Gravação da base local. Etapas são imutáveis e invisíveis às consultas até que a execução inteira
/// seja conferida e a revisão ativa seja trocada em uma única transação.
/// </summary>
public sealed class SqliteImportStore : IImportStore
{
    private const int CheckpointLimit = 32 * 1024;
    private const int RetainedRevisions = 2;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private volatile bool _ready;
    private long _catalogId;

    public SqliteImportStore(string path, ImportCatalog catalog, TimeProvider? time = null, ILogger<SqliteImportStore>? logger = null)
    {
        DatabasePath = System.IO.Path.GetFullPath(path);
        if (DatabasePath.StartsWith(@"\\", StringComparison.Ordinal))
        {
            throw new ImportStoreException("A base local deve ficar em um disco deste computador.");
        }

        Catalog = catalog;
        _time = time ?? TimeProvider.System;
        _logger = logger ?? NullLogger<SqliteImportStore>.Instance;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(DatabasePath)!);
        try
        {
            Prepare();
        }
        catch (ImportStoreException exception)
        {
            // O aplicativo precisa abrir para oferecer a restauração; a operação seguinte informa o problema.
            _logger.LogError(exception, "A base local não pôde ser aberta.");
        }
    }

    private void Prepare() => Guarded(() =>
    {
        using var connection = SqliteAccess.Open(DatabasePath, SqliteOpenMode.ReadWriteCreate);
        Schema.Ensure(connection);
        if (connection.Scalar<object>("SELECT id FROM catalogs WHERE key=$1", Catalog.Key) is null)
        {
            connection.Execute("INSERT INTO catalogs(key, contract) VALUES($1, $2) ON CONFLICT(key) DO NOTHING", Catalog.Key, Catalog.Contract);
        }

        return _ready = true;
    });

    /// <summary>Uma cópia restaurada pode numerar o catálogo de outra forma, por isso o número é relido a cada conexão.</summary>
    private SqliteConnection Connect()
    {
        if (!_ready)
        {
            Prepare();
        }

        var connection = SqliteAccess.Open(DatabasePath, SqliteOpenMode.ReadWrite);
        try
        {
            _catalogId = connection.Scalar<long>("SELECT id FROM catalogs WHERE key=$1", Catalog.Key);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public string DatabasePath { get; }
    public ImportCatalog Catalog { get; }

    public IDisposable AcquireWriter() => SqliteAccess.AcquireWriter(DatabasePath);

    public SyncStatus GetStatus() => Read(connection =>
    {
        using var command = connection.Command(
            "SELECT state, error, last_check, last_full_sync, checked_publication, reextract_required FROM catalogs WHERE id=$1", _catalogId);
        using var reader = command.ExecuteReader();
        reader.Read();
        DateTimeOffset? Instant(int column) => reader.IsDBNull(column) ? null : StoreMapping.Time(reader.GetInt64(column));
        return new SyncStatus(
            Enum.TryParse<SyncState>(reader.GetString(0), out var state) ? state : SyncState.Idle, reader.GetString(1), Instant(2), Instant(3),
            reader.IsDBNull(4) ? null : StoreMapping.ParsePublication(reader.GetString(4)), reader.GetInt64(5) != 0,
            StoreMapping.ReadRevision(connection, Catalog, null), ReadPending(connection));
    });

    public void RecordState(SyncState state, string error = "") => Write(connection =>
        connection.Execute("UPDATE catalogs SET state=$1, error=$2 WHERE id=$3", state.ToString(), error[..Math.Min(error.Length, 1000)], _catalogId));

    public void RecordCheck(Publication publication) => Write(connection =>
        connection.Execute("UPDATE catalogs SET checked_publication=$1, last_check=$2 WHERE id=$3", StoreMapping.Serialize(publication), Now(), _catalogId));

    public long BeginRun(Publication publication, MonthRange period)
    {
        if (period.End > publication.CommonLatest)
        {
            throw new ImportStoreException("O período excede a publicação das duas bases.");
        }

        var body = StoreMapping.Serialize(publication);
        return Write(connection =>
        {
            var existing = connection.Scalar<object>(
                "SELECT id FROM runs WHERE catalog_id=$1 AND status='building' AND publication=$2 AND start_month=$3 AND end_month=$4",
                _catalogId, body, period.Start.Index, period.End.Index);
            if (existing is long id)
            {
                return id;
            }

            connection.Execute("UPDATE runs SET status='abandoned' WHERE catalog_id=$1 AND status='building'", _catalogId);
            Cleanup(connection);
            return connection.Scalar<long>(
                "INSERT INTO runs(catalog_id, publication, start_month, end_month, status, created_at) VALUES($1,$2,$3,$4,'building',$5) RETURNING id",
                _catalogId, body, period.Start.Index, period.End.Index, Now());
        });
    }

    public void AbandonRun(long runId, bool corrupt = false) => Write(connection =>
    {
        connection.Execute("UPDATE runs SET status='abandoned' WHERE id=$1 AND catalog_id=$2 AND status='building'", runId, _catalogId);
        if (corrupt)
        {
            connection.Execute("UPDATE catalogs SET reextract_required=1 WHERE id=$1", _catalogId);
        }

        return 0;
    });

    public bool HasStage(long runId, ImportBase importBase, MonthRange period) => Read(connection =>
    {
        RequireStageWindow(RequireBuilding(connection, runId), period);
        return connection.Scalar<long>(
            "SELECT count(*) FROM stages WHERE run_id=$1 AND base=$2 AND start_month=$3 AND end_month=$4",
            runId, (int)importBase, period.Start.Index, period.End.Index) > 0;
    });

    public void WriteStage(
        long runId, ImportBase importBase, MonthRange period, IReadOnlyList<TradeFact> facts,
        DateTimeOffset startedAt, DateTimeOffset receivedAt, CancellationToken cancellationToken)
    {
        if (receivedAt < startedAt)
        {
            throw new ImportStoreException("O recebimento precede o início da aquisição.");
        }

        var partitions = Arrange(importBase, period, facts, cancellationToken);
        var stageDigest = StoreMapping.Hash(string.Join('\n', partitions.Select(partition => $"{partition.Month.Index}|{partition.Digest}")));
        Write(connection =>
        {
            RequireStageWindow(RequireBuilding(connection, runId), period);
            var existing = connection.Scalar<string>(
                "SELECT digest FROM stages WHERE run_id=$1 AND base=$2 AND start_month=$3", runId, (int)importBase, period.Start.Index);
            if (existing is not null)
            {
                return existing == stageDigest
                    ? 0
                    : throw new ImportStoreException("Uma etapa validada não pode ser substituída na mesma execução.");
            }

            var stageId = connection.Scalar<long>(
                "INSERT INTO stages(run_id, base, start_month, end_month, digest, started_at, received_at) VALUES($1,$2,$3,$4,$5,$6,$7) RETURNING id",
                runId, (int)importBase, period.Start.Index, period.End.Index, stageDigest,
                startedAt.ToUnixTimeMilliseconds(), receivedAt.ToUnixTimeMilliseconds());
            InsertPartitions(connection, stageId, importBase, partitions, cancellationToken);
            return 0;
        }, cancellationToken);
    }

    public bool Publish(long runId, CancellationToken cancellationToken)
    {
        // A conferência relê todas as linhas e pode demorar; ocorre fora da transação de gravação.
        var (planned, identicalTo) = Read(connection =>
        {
            using var snapshot = connection.BeginTransaction(deferred: true);
            var run = RequireBuilding(connection, runId);
            var members = PlannedMembers(connection, runId, run.Period);
            StoreVerifier.Verify(connection, members, cancellationToken);
            return (members, FindIdenticalActive(connection, run, members, cancellationToken));
        }, cancellationToken);

        var published = Write(connection =>
        {
            var run = RequireBuilding(connection, runId);
            if (!PlannedMembers(connection, runId, run.Period).SequenceEqual(planned))
            {
                throw new StagingIntegrityException("As etapas mudaram durante a preparação da publicação.");
            }

            var (checkedPublication, checkedAt) = CheckedPublication(connection);
            if (checkedPublication != run.Publication)
            {
                throw new ImportStoreException("A publicação desta execução ainda não foi conferida.");
            }

            var active = StoreMapping.ReadRevision(connection, Catalog, null);
            var changed = identicalTo is null || active?.Id != identicalTo;
            if (changed)
            {
                Activate(connection, runId, run, planned, checkedAt);
            }

            connection.Execute("UPDATE runs SET status='complete' WHERE id=$1", runId);
            connection.Execute(
                "UPDATE catalogs SET last_full_sync=$1, state=$2, error='', reextract_required=0 WHERE id=$3", Now(), nameof(SyncState.Ready), _catalogId);
            cancellationToken.ThrowIfCancellationRequested();
            return changed;
        }, cancellationToken);

        try
        {
            // Remover fatos antigos pode ser bem mais lento do que trocar o manifesto. Uma falha aqui
            // não transforma uma revisão aceita em erro; a limpeza volta a ocorrer na próxima execução.
            Write(connection => Cleanup(connection));
        }
        catch (ImportStoreException exception)
        {
            _logger.LogWarning(exception, "A revisão foi publicada; a limpeza local foi adiada.");
        }

        return published;
    }

    public string? GetCheckpoint(string key) => Read(connection =>
    {
        using var command = connection.Command("SELECT payload, digest FROM checkpoints WHERE catalog_id=$1 AND key=$2", _catalogId, key);
        using var reader = command.ExecuteReader();
        return reader.Read() && StoreMapping.Hash(reader.GetString(0)) == reader.GetString(1) ? reader.GetString(0) : null;
    });

    public void PutCheckpoint(string key, string payload)
    {
        if (payload.Length > CheckpointLimit || key.Length is 0 or > 200)
        {
            throw new ImportStoreException("O checkpoint de atualização é inválido.");
        }

        Write(connection => connection.Execute(
            "INSERT OR REPLACE INTO checkpoints VALUES($1,$2,$3,$4)", _catalogId, key, payload, StoreMapping.Hash(payload)));
    }

    public void ClearCheckpoint(string key) => Write(connection =>
        connection.Execute("DELETE FROM checkpoints WHERE catalog_id=$1 AND key=$2", _catalogId, key));

    private sealed record RunRow(string Publication, MonthRange Period);

    private sealed record ArrangedPartition(Month Month, IReadOnlyList<TradeFact> Facts, string Digest);

    private List<ArrangedPartition> Arrange(ImportBase importBase, MonthRange period, IReadOnlyList<TradeFact> facts, CancellationToken cancellationToken)
    {
        var allowed = Catalog.CodesFor(importBase).ToHashSet(StringComparer.Ordinal);
        var months = period.Months.ToDictionary(month => month, _ => new SortedDictionary<string, TradeFact>(StringComparer.Ordinal));
        for (var index = 0; index < facts.Count; index++)
        {
            if (index % 1024 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var fact = facts[index].Validated();
            if (fact.Base != importBase || !allowed.Contains(fact.Code))
            {
                throw new ImportContractException($"A fonte retornou o código {fact.Code}, que não fazia parte do pedido.");
            }

            if (!months.TryGetValue(fact.Month, out var month))
            {
                throw new ImportContractException($"A fonte retornou o mês {fact.Month} fora da etapa solicitada.");
            }

            if (!month.TryAdd(fact.Identity, fact) && month[fact.Identity] != fact)
            {
                throw new ImportContractException("A fonte retornou registros duplicados com valores divergentes.");
            }
        }

        return [.. months.OrderBy(pair => pair.Key).Select(pair =>
        {
            using var digest = new PartitionDigest(importBase, pair.Key);
            foreach (var (identity, fact) in pair.Value)
            {
                digest.Add(identity, fact);
            }

            return new ArrangedPartition(pair.Key, [.. pair.Value.Values], digest.Finish());
        })];
    }

    private static void InsertPartitions(
        SqliteConnection connection, long stageId, ImportBase importBase, List<ArrangedPartition> partitions, CancellationToken cancellationToken)
    {
        var dimensions = LoadDimensions(connection);
        using var insertDimension = connection.Command(
            "INSERT INTO dimensions(kind, code, source, display, search_key, sort_key) VALUES($1,$2,$3,$4,$5,$6) RETURNING id", 0, "", "", "", "", "");
        long Id(DimensionKind kind, string code, string source)
        {
            var dimension = new Dimension(kind, code, source);
            if (!dimensions.TryGetValue(dimension, out var id))
            {
                var display = dimension.Display;
                var values = new object[] { (int)kind, code, source, display, dimension.SearchKey(display), Core.SearchText.Key(display) };
                for (var index = 0; index < values.Length; index++)
                {
                    insertDimension.Parameters[index].Value = values[index];
                }

                dimensions[dimension] = id = (long)insertDimension.ExecuteScalar()!;
            }

            return id;
        }

        using var insertFact = connection.Command(
            "INSERT INTO facts VALUES($1,$2,$3,$4,$5,$6,$7,$8,$9,$10)", 0L, 0L, 0L, 0L, 0L, 0L, 0L, 0L, 0L, 0L);
        insertFact.Prepare();
        foreach (var partition in partitions)
        {
            var partitionId = connection.Scalar<long>(
                "INSERT INTO partitions(stage_id, base, month, rows, digest) VALUES($1,$2,$3,$4,$5) RETURNING id",
                stageId, (int)importBase, partition.Month.Index, partition.Facts.Count, partition.Digest);
            var used = new HashSet<long>();
            for (var position = 0; position < partition.Facts.Count; position++)
            {
                if (position % 512 == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var fact = partition.Facts[position];
                ReadOnlySpan<long> ids =
                [
                    Id(Dimension.Product(importBase), fact.Code, fact.Description), Id(DimensionKind.State, "", fact.State),
                    Id(DimensionKind.Country, "", fact.Country), Id(Dimension.Place(importBase), "", fact.Place),
                ];
                var parameters = insertFact.Parameters;
                parameters[0].Value = partitionId;
                parameters[1].Value = (long)position;
                for (var index = 0; index < ids.Length; index++)
                {
                    parameters[index + 2].Value = ids[index];
                    used.Add(ids[index]);
                }

                parameters[6].Value = fact.FobCents;
                parameters[7].Value = (object?)fact.FreightCents ?? DBNull.Value;
                parameters[8].Value = (object?)fact.InsuranceCents ?? DBNull.Value;
                parameters[9].Value = fact.Kg;
                insertFact.ExecuteNonQuery();
            }

            foreach (var id in used)
            {
                connection.Execute("INSERT INTO partition_dimensions VALUES($1,$2)", partitionId, id);
            }
        }
    }

    private static Dictionary<Dimension, long> LoadDimensions(SqliteConnection connection)
    {
        var dimensions = new Dictionary<Dimension, long>();
        using var command = connection.Command("SELECT id, kind, code, source FROM dimensions");
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            dimensions[new Dimension((DimensionKind)reader.GetInt32(1), reader.GetString(2), reader.GetString(3))] = reader.GetInt64(0);
        }

        return dimensions;
    }

    private RunRow RequireBuilding(SqliteConnection connection, long runId)
    {
        using var command = connection.Command(
            "SELECT publication, start_month, end_month FROM runs WHERE id=$1 AND catalog_id=$2 AND status='building'", runId, _catalogId);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new RunRow(reader.GetString(0), new MonthRange(Month.FromIndex(reader.GetInt32(1)), Month.FromIndex(reader.GetInt32(2))))
            : throw new ImportStoreException("A execução não está mais disponível para atualização.");
    }

    private static void RequireStageWindow(RunRow run, MonthRange period)
    {
        if (!run.Period.CalendarYears().Contains(period))
        {
            throw new ImportStoreException("A etapa não corresponde à janela anual planejada.");
        }
    }

    private static List<PartitionMember> PlannedMembers(SqliteConnection connection, long runId, MonthRange period)
    {
        var members = StoreVerifier.ReadMembers(
            connection,
            "SELECT p.id, p.base, p.month, p.rows, p.digest FROM partitions p JOIN stages s ON s.id=p.stage_id WHERE s.run_id=$1 ORDER BY p.base, p.month",
            runId);
        return StoreVerifier.Covers(members, period)
            ? members
            : throw new CoverageUnavailableException("A carga ainda não terminou nas duas bases.");
    }

    private long? FindIdenticalActive(SqliteConnection connection, RunRow run, List<PartitionMember> planned, CancellationToken cancellationToken)
    {
        var active = StoreMapping.ReadRevision(connection, Catalog, null);
        if (active is null || active.Coverage != run.Period || StoreMapping.Serialize(active.Publication) != run.Publication
            || active.Digest != Digest(run, planned))
        {
            return null;
        }

        try
        {
            // O resumo gravado não prova que os fatos aceitos continuam íntegros. Uma auditoria com a
            // mesma publicação ainda precisa substituir uma partição danificada pela cópia boa.
            var accepted = StoreVerifier.ActiveMembers(connection, active.Id);
            if (!StoreVerifier.Covers(accepted, active.Coverage) || active.Digest != Digest(run, accepted))
            {
                return null;
            }

            StoreVerifier.Verify(connection, accepted, cancellationToken);
            return active.Id;
        }
        catch (StagingIntegrityException exception)
        {
            _logger.LogWarning(exception, "A revisão ativa falhou na conferência e será substituída pela cópia adquirida.");
            return null;
        }
    }

    private string Digest(RunRow run, IEnumerable<PartitionMember> members) =>
        StoreMapping.RevisionDigest(Catalog.Key, run.Publication, members.Select(member => (member.Base, member.Month, member.Digest)));

    private void Activate(SqliteConnection connection, long runId, RunRow run, List<PartitionMember> members, long checkedAt)
    {
        var revisionId = connection.Scalar<long>(
            """
            INSERT INTO revisions(catalog_id, run_id, publication, start_month, end_month, digest, accepted_at, checked_at)
            VALUES($1,$2,$3,$4,$5,$6,$7,$8) RETURNING id
            """, _catalogId, runId, run.Publication, run.Period.Start.Index, run.Period.End.Index, Digest(run, members), Now(), checkedAt);
        foreach (var member in members)
        {
            connection.Execute("INSERT INTO manifest VALUES($1,$2,$3,$4)", revisionId, (int)member.Base, member.Month.Index, member.PartitionId);
        }

        connection.Execute(
            "INSERT INTO active VALUES($1,$2) ON CONFLICT(catalog_id) DO UPDATE SET revision_id=excluded.revision_id", _catalogId, revisionId);
    }

    private (string? Publication, long CheckedAt) CheckedPublication(SqliteConnection connection)
    {
        using var command = connection.Command("SELECT checked_publication, last_check FROM catalogs WHERE id=$1", _catalogId);
        using var reader = command.ExecuteReader();
        return reader.Read() && !reader.IsDBNull(0) && !reader.IsDBNull(1) ? (reader.GetString(0), reader.GetInt64(1)) : (null, 0);
    }

    private PendingRun? ReadPending(SqliteConnection connection)
    {
        using var command = connection.Command(
            """
            SELECT r.id, r.publication, r.start_month, r.end_month, (SELECT count(*) FROM stages s WHERE s.run_id=r.id)
            FROM runs r WHERE r.catalog_id=$1 AND r.status='building'
            """, _catalogId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var period = new MonthRange(Month.FromIndex(reader.GetInt32(2)), Month.FromIndex(reader.GetInt32(3)));
        return new PendingRun(
            reader.GetInt64(0), StoreMapping.ParsePublication(reader.GetString(1)), period, reader.GetInt32(4), period.CalendarYears().Count() * 2);
    }

    /// <summary>Mantém a revisão ativa e a anterior; execuções abandonadas são removidas com seus fatos.</summary>
    private int Cleanup(SqliteConnection connection)
    {
        connection.Execute(
            """
            DELETE FROM revisions WHERE catalog_id=$1 AND id NOT IN (SELECT revision_id FROM active)
              AND id NOT IN (SELECT id FROM revisions WHERE catalog_id=$1 ORDER BY id DESC LIMIT $2)
            """, _catalogId, RetainedRevisions);
        return connection.Execute(
            "DELETE FROM runs WHERE catalog_id=$1 AND status<>'building' AND id NOT IN (SELECT run_id FROM revisions)", _catalogId);
    }

    private long Now() => _time.GetUtcNow().ToUnixTimeMilliseconds();

    private T Read<T>(Func<SqliteConnection, T> action, CancellationToken cancellationToken = default) => Guarded(() =>
    {
        using var connection = Connect();
        using var interrupt = connection.InterruptOn(cancellationToken);
        connection.Execute("PRAGMA query_only=ON");
        return action(connection);
    }, cancellationToken);

    private T Write<T>(Func<SqliteConnection, T> action, CancellationToken cancellationToken = default) => Guarded(() =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = Connect();
        using var interrupt = connection.InterruptOn(cancellationToken);
        using var transaction = connection.BeginTransaction(deferred: false);
        var result = action(connection);
        transaction.Commit();
        return result;
    }, cancellationToken);

    private static T Guarded<T>(Func<T> action, CancellationToken cancellationToken = default)
    {
        try
        {
            return action();
        }
        catch (SqliteException exception)
        {
            throw SqliteAccess.Translate(exception, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ImportStoreException("Não foi possível acessar o arquivo da base local.", exception);
        }
    }
}
