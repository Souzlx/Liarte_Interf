using LIARTE.Modules.Imports.Application;
using Microsoft.Data.Sqlite;

namespace LIARTE.Modules.Imports.Infrastructure;

/// <summary>Migrações somente para frente. Cada versão é aplicada em uma transação.</summary>
internal static class Schema
{
    /// <summary>"LVNX": impede abrir por engano um arquivo de outro aplicativo.</summary>
    public const int ApplicationId = 0x4C564E58;

    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE catalogs(
            id INTEGER PRIMARY KEY, key TEXT NOT NULL UNIQUE, contract TEXT NOT NULL,
            state TEXT NOT NULL DEFAULT 'Idle', error TEXT NOT NULL DEFAULT '',
            checked_publication TEXT, last_check INTEGER, last_full_sync INTEGER,
            reextract_required INTEGER NOT NULL DEFAULT 0
        ) STRICT;
        CREATE TABLE runs(
            id INTEGER PRIMARY KEY, catalog_id INTEGER NOT NULL REFERENCES catalogs(id),
            publication TEXT NOT NULL, start_month INTEGER NOT NULL, end_month INTEGER NOT NULL,
            status TEXT NOT NULL CHECK(status IN ('building','complete','abandoned')), created_at INTEGER NOT NULL
        ) STRICT;
        CREATE UNIQUE INDEX one_building_run ON runs(catalog_id) WHERE status='building';
        CREATE TABLE stages(
            id INTEGER PRIMARY KEY, run_id INTEGER NOT NULL REFERENCES runs(id) ON DELETE CASCADE,
            base INTEGER NOT NULL CHECK(base IN (0,1)), start_month INTEGER NOT NULL, end_month INTEGER NOT NULL,
            digest TEXT NOT NULL, started_at INTEGER NOT NULL, received_at INTEGER NOT NULL,
            UNIQUE(run_id, base, start_month), CHECK(received_at >= started_at)
        ) STRICT;
        CREATE TABLE partitions(
            id INTEGER PRIMARY KEY, stage_id INTEGER NOT NULL REFERENCES stages(id) ON DELETE CASCADE,
            base INTEGER NOT NULL, month INTEGER NOT NULL, rows INTEGER NOT NULL, digest TEXT NOT NULL,
            UNIQUE(stage_id, month)
        ) STRICT;
        CREATE TABLE dimensions(
            id INTEGER PRIMARY KEY, kind INTEGER NOT NULL, code TEXT NOT NULL, source TEXT NOT NULL,
            display TEXT NOT NULL, search_key TEXT NOT NULL, sort_key TEXT NOT NULL,
            UNIQUE(kind, code, source)
        ) STRICT;
        CREATE TABLE facts(
            partition_id INTEGER NOT NULL REFERENCES partitions(id) ON DELETE CASCADE, position INTEGER NOT NULL,
            product_id INTEGER NOT NULL, state_id INTEGER NOT NULL, country_id INTEGER NOT NULL, place_id INTEGER NOT NULL,
            fob INTEGER NOT NULL CHECK(fob >= 0), freight INTEGER CHECK(freight >= 0), insurance INTEGER CHECK(insurance >= 0),
            kg INTEGER NOT NULL CHECK(kg >= 0),
            PRIMARY KEY(partition_id, position), CHECK((freight IS NULL) = (insurance IS NULL))
        ) STRICT, WITHOUT ROWID;
        CREATE TABLE partition_dimensions(
            partition_id INTEGER NOT NULL REFERENCES partitions(id) ON DELETE CASCADE, dimension_id INTEGER NOT NULL,
            PRIMARY KEY(partition_id, dimension_id)
        ) STRICT, WITHOUT ROWID;
        CREATE TABLE revisions(
            id INTEGER PRIMARY KEY AUTOINCREMENT, catalog_id INTEGER NOT NULL REFERENCES catalogs(id),
            run_id INTEGER NOT NULL REFERENCES runs(id), publication TEXT NOT NULL,
            start_month INTEGER NOT NULL, end_month INTEGER NOT NULL, digest TEXT NOT NULL,
            accepted_at INTEGER NOT NULL, checked_at INTEGER NOT NULL
        ) STRICT;
        CREATE TABLE manifest(
            revision_id INTEGER NOT NULL REFERENCES revisions(id) ON DELETE CASCADE,
            base INTEGER NOT NULL, month INTEGER NOT NULL, partition_id INTEGER NOT NULL REFERENCES partitions(id),
            PRIMARY KEY(revision_id, base, month)
        ) STRICT, WITHOUT ROWID;
        CREATE INDEX manifest_partition ON manifest(partition_id);
        CREATE INDEX revision_run ON revisions(run_id);
        CREATE TABLE active(
            catalog_id INTEGER PRIMARY KEY REFERENCES catalogs(id), revision_id INTEGER NOT NULL REFERENCES revisions(id)
        ) STRICT;
        CREATE TABLE checkpoints(
            catalog_id INTEGER NOT NULL REFERENCES catalogs(id), key TEXT NOT NULL, payload TEXT NOT NULL, digest TEXT NOT NULL,
            PRIMARY KEY(catalog_id, key)
        ) STRICT, WITHOUT ROWID;
        """,
    ];

    public static int CurrentVersion => Migrations.Length;

    public static void Ensure(SqliteConnection connection)
    {
        var version = connection.Scalar<long>("PRAGMA user_version");
        var application = connection.Scalar<long>("PRAGMA application_id");
        var tables = connection.Scalar<long>("SELECT count(*) FROM sqlite_master");
        if (application != ApplicationId && tables > 0)
        {
            throw new ImportStoreException("O arquivo selecionado não é uma base de importações do LIARTE VNext.");
        }

        if (version > CurrentVersion)
        {
            throw new ImportStoreException("A base local foi criada por uma versão mais nova do LIARTE.");
        }

        if (version == CurrentVersion)
        {
            // Abrir um leitor não disputa a reserva de gravação de uma sincronização em andamento.
            return;
        }

        connection.Execute("PRAGMA journal_mode=WAL");
        using var transaction = connection.BeginTransaction(deferred: false);
        for (var next = (int)connection.Scalar<long>("PRAGMA user_version"); next < CurrentVersion; next++)
        {
            connection.Execute(Migrations[next]);
            connection.Execute($"PRAGMA user_version={next + 1}");
        }

        connection.Execute($"PRAGMA application_id={ApplicationId}");
        transaction.Commit();
    }
}
