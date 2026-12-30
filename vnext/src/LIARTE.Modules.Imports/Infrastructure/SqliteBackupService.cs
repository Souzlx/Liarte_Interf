using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace LIARTE.Modules.Imports.Infrastructure;

/// <summary>Acompanha cada cópia de segurança e identifica catálogo, revisão, período e SHA-256 do arquivo.</summary>
public sealed record BackupManifest(int Schema, string Catalog, long Revision, string Digest, string Start, string End, string Sha256);

/// <summary>
/// Cópias pela API de backup do SQLite, que inclui o conteúdo confirmado no WAL. Só recebem o nome
/// definitivo depois de conferidas. A restauração guarda a base substituída em vez de excluí-la.
/// </summary>
public sealed class SqliteBackupService(string databasePath, ImportCatalog catalog, string directory, int keep = 5) : IBackupService
{
    private const string DatabaseName = "importacoes.sqlite3";
    private const string ManifestName = "manifesto.json";
    private const int PagesPerStep = 2048;

    /// <summary>Uma tela que ainda carrega ou um antivírus soltam o arquivo em instantes.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(150);

    private string Prefix => catalog.Key[..16] + "-";

    public string? EnsureBackup(CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(keep, 1);
        try
        {
            using var source = SqliteAccess.Open(databasePath, SqliteOpenMode.ReadWrite);
            using var snapshot = source.BeginTransaction(deferred: true);
            var revision = StoreMapping.ReadRevision(source, catalog, null);
            if (revision is null)
            {
                return null;
            }

            var destination = Path.Combine(directory, $"{Prefix}{revision.Id:D8}-{revision.Digest[..16]}");
            if (Directory.Exists(destination))
            {
                return destination;
            }

            Directory.CreateDirectory(directory);
            var temporary = Path.Combine(directory, ".backup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporary);
            try
            {
                var copy = Path.Combine(temporary, DatabaseName);
                Copy(source, copy, cancellationToken);
                var manifest = new BackupManifest(
                    1, catalog.Key, revision.Id, revision.Digest, revision.Coverage.Start.ToString(), revision.Coverage.End.ToString(), Digest(copy));
                AtomicFile.Write(Path.Combine(temporary, ManifestName), JsonSerializer.SerializeToUtf8Bytes(manifest));
                Verify(temporary, cancellationToken);
                Directory.Move(temporary, destination);
            }
            finally
            {
                if (Directory.Exists(temporary))
                {
                    Directory.Delete(temporary, recursive: true);
                }
            }

            Retain(destination);
            return destination;
        }
        catch (SqliteException exception)
        {
            throw SqliteAccess.Translate(exception, cancellationToken);
        }
    }

    public IReadOnlyList<BackupInfo> List()
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var copies = new List<BackupInfo>();
        foreach (var folder in Directory.GetDirectories(directory, Prefix + "*"))
        {
            try
            {
                var file = new FileInfo(Path.Combine(folder, ManifestName));
                var manifest = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllBytes(file.FullName));
                if (manifest is { Schema: 1 } && manifest.Catalog == catalog.Key)
                {
                    copies.Add(new BackupInfo(
                        Path.GetFileName(folder), manifest.Revision, new MonthRange(Month.Parse(manifest.Start), Month.Parse(manifest.End)),
                        file.LastWriteTimeUtc));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or FormatException)
            {
                // Uma cópia ilegível não impede o uso das demais.
            }
        }

        return [.. copies.OrderByDescending(copy => copy.CreatedAt).ThenByDescending(copy => copy.Name, StringComparer.Ordinal)];
    }

    private string Locate(string name) => name == Path.GetFileName(name) && name.StartsWith(Prefix, StringComparison.Ordinal)
        ? Path.Combine(directory, name)
        : throw new ImportStoreException("Cópia de recuperação desconhecida.");

    public string? Restore(string name, CancellationToken cancellationToken)
    {
        var backup = Locate(name);
        var temporary = databasePath + ".restaurando-" + Guid.NewGuid().ToString("N");
        try
        {
            Verify(backup, cancellationToken);
            using var writer = SqliteAccess.AcquireWriter(databasePath);
            File.Copy(Path.Combine(backup, DatabaseName), temporary);
            using (var connection = SqliteAccess.Open(temporary, SqliteOpenMode.ReadWrite))
            {
                connection.Execute("PRAGMA journal_mode=WAL");
                Schema.Ensure(connection);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Replace(temporary, cancellationToken);
        }
        catch (SqliteException exception)
        {
            throw SqliteAccess.Translate(exception, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ImportStoreException("A base local está em uso ou não pôde ser substituída. Ela foi preservada; tente novamente.", exception);
        }
        finally
        {
            foreach (var suffix in Sidecars.Prepend(""))
            {
                File.Delete(temporary + suffix);
            }
        }
    }

    private static readonly string[] Sidecars = ["-wal", "-shm"];

    private string? Replace(string prepared, CancellationToken cancellationToken)
    {
        if (!File.Exists(databasePath))
        {
            File.Move(prepared, databasePath);
            return null;
        }

        var previous = Path.Combine(directory, "substituidas", $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}");
        var kept = Path.Combine(previous, DatabaseName);
        var start = Stopwatch.GetTimestamp();
        while (true)
        {
            try
            {
                Settle();
                Swap(prepared, previous, kept);
                return previous;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or StoreBusyException or SqliteException { SqliteErrorCode: raw.SQLITE_BUSY or raw.SQLITE_LOCKED })
            {
                // O Windows pode parar no meio da troca, com a base já guardada e o lugar dela vazio.
                if (!File.Exists(databasePath) && File.Exists(kept))
                {
                    File.Move(kept, databasePath);
                }

                if (Stopwatch.GetElapsedTime(start) < Patience && !cancellationToken.WaitHandle.WaitOne(Pause))
                {
                    continue;
                }

                if (exception is IOException or UnauthorizedAccessException)
                {
                    // A base fica, e volta a aceitar leitores durante gravações.
                    using var connection = SqliteAccess.Open(databasePath, SqliteOpenMode.ReadWrite);
                    connection.Execute("PRAGMA journal_mode=WAL");
                }

                cancellationToken.ThrowIfCancellationRequested();
                throw;
            }
        }
    }

    private void Swap(string prepared, string previous, string kept)
    {
        Directory.CreateDirectory(previous);

        // Um diário antigo ao lado do arquivo novo seria aplicado a ele; por isso sai antes da troca.
        foreach (var suffix in Sidecars.Where(suffix => File.Exists(databasePath + suffix)))
        {
            File.Move(databasePath + suffix, Path.Combine(previous, DatabaseName + suffix));
        }

        File.Replace(prepared, databasePath, kept);
    }

    /// <summary>
    /// Incorpora o diário ao arquivo e confirma que ninguém mais o usa. Uma base danificada não permite
    /// isso e é guardada como está, junto com o diário.
    /// </summary>
    private void Settle()
    {
        try
        {
            using var connection = SqliteAccess.Open(databasePath, SqliteOpenMode.ReadWrite);
            if (connection.Scalar<string>("PRAGMA journal_mode=DELETE") != "delete")
            {
                throw new StoreBusyException("A base local está em uso. Aguarde a consulta terminar e tente novamente.");
            }
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode is raw.SQLITE_CORRUPT or raw.SQLITE_NOTADB)
        {
        }
    }

    /// <summary>Confere checksum, estrutura do SQLite, revisão e cada fato da cópia.</summary>
    public BackupManifest Verify(string backup, CancellationToken cancellationToken)
    {
        try
        {
            var manifest = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllBytes(Path.Combine(backup, ManifestName)));
            var copy = Path.Combine(backup, DatabaseName);
            if (manifest is not { Schema: 1 } || manifest.Catalog != catalog.Key || Digest(copy) != manifest.Sha256)
            {
                throw new ImportStoreException("A cópia de recuperação falhou na verificação de integridade.");
            }

            using var connection = SqliteAccess.Open(copy, SqliteOpenMode.ReadOnly);
            using var interrupt = connection.InterruptOn(cancellationToken);
            var revision = StoreMapping.ReadRevision(connection, catalog, null);
            if (connection.Scalar<string>("PRAGMA quick_check") != "ok" || connection.Scalar<object>("PRAGMA foreign_key_check") is not null
                || revision is null || revision.Id != manifest.Revision || revision.Digest != manifest.Digest)
            {
                throw new ImportStoreException("A cópia de recuperação está inválida.");
            }

            var members = StoreVerifier.ActiveMembers(connection, revision.Id);
            if (!StoreVerifier.Covers(members, revision.Coverage)
                || revision.Digest != StoreMapping.RevisionDigest(
                    catalog.Key, StoreMapping.Serialize(revision.Publication), members.Select(member => (member.Base, member.Month, member.Digest))))
            {
                throw new ImportStoreException("A cobertura da cópia de recuperação está divergente.");
            }

            StoreVerifier.Verify(connection, members, cancellationToken);
            return manifest;
        }
        catch (SqliteException exception)
        {
            throw SqliteAccess.Translate(exception, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            throw new ImportStoreException("A cópia de recuperação está incompleta.", exception);
        }
    }

    /// <summary>Recupera para um nome novo; a base atual nunca é substituída.</summary>
    public void RestoreToNewFile(string backup, string destination, CancellationToken cancellationToken)
    {
        Verify(backup, cancellationToken);
        if (new[] { "", "-wal", "-shm" }.Any(suffix => File.Exists(destination + suffix)))
        {
            throw new ImportStoreException("Escolha um arquivo novo; a base atual será preservada.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var temporary = destination + ".restaurando-" + Guid.NewGuid().ToString("N");
        try
        {
            File.Copy(Path.Combine(backup, DatabaseName), temporary);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, destination, overwrite: false);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static void Copy(SqliteConnection source, string path, CancellationToken cancellationToken)
    {
        using var target = SqliteAccess.Open(path, SqliteOpenMode.ReadWriteCreate);
        using (var backup = raw.sqlite3_backup_init(target.Handle!, "main", source.Handle!, "main"))
        {
            if (backup.IsInvalid)
            {
                throw new ImportStoreException("Não foi possível iniciar a cópia de recuperação.");
            }

            int status;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                status = raw.sqlite3_backup_step(backup, PagesPerStep);
            }
            while (status == raw.SQLITE_OK);
            if (status != raw.SQLITE_DONE)
            {
                throw new ImportStoreException("Não foi possível concluir a cópia de recuperação.");
            }
        }

        // A cópia é um arquivo único, sem depender de WAL ou memória compartilhada.
        target.Execute("PRAGMA journal_mode=DELETE");
    }

    private void Retain(string current)
    {
        foreach (var older in Directory.GetDirectories(directory, Prefix + "*")
            .Where(candidate => !string.Equals(candidate, current, StringComparison.OrdinalIgnoreCase))
            .OrderDescending(StringComparer.Ordinal).Skip(keep - 1))
        {
            Directory.Delete(older, recursive: true);
        }
    }

    private static string Digest(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
}
