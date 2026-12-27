using System.Globalization;
using LIARTE.Modules.Imports.Application;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace LIARTE.Modules.Imports.Infrastructure;

/// <summary>Abertura e configuração das conexões SQLite, iguais para leitura, gravação e cópia.</summary>
internal static class SqliteAccess
{
    public static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            ForeignKeys = true,
            DefaultTimeout = 5,

            // Conexões reaproveitadas conservariam PRAGMAs e manteriam o arquivo aberto.
            Pooling = false,
        }.ToString());
        try
        {
            connection.Open();
            connection.CreateFunction<long, long, byte[]?>("price_key", PriceKey.Create, isDeterministic: true);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>Reserva de gravação entre processos, usada pela sincronização e pela restauração.</summary>
    public static IDisposable AcquireWriter(string databasePath)
    {
        try
        {
            // O compartilhamento exclusivo é liberado pelo sistema mesmo após uma queda do processo.
            return new FileStream(databasePath + ".sync.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new StoreBusyException("Outra atualização desta base já está em andamento.", exception);
        }
    }

    /// <summary>
    /// O provedor ADO.NET executa de forma síncrona e ignora Cancel; a interrupção nativa do SQLite
    /// encerra a consulta em andamento sem afetar outras conexões.
    /// </summary>
    public static CancellationTokenRegistration InterruptOn(this SqliteConnection connection, CancellationToken cancellationToken)
    {
        var handle = connection.Handle!;
        return cancellationToken.Register(() => raw.sqlite3_interrupt(handle));
    }

    public static SqliteCommand Command(this SqliteConnection connection, string sql, params ReadOnlySpan<object?> parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        for (var index = 0; index < parameters.Length; index++)
        {
            command.Parameters.AddWithValue("$" + (index + 1).ToString(CultureInfo.InvariantCulture), parameters[index] ?? DBNull.Value);
        }

        return command;
    }

    public static int Execute(this SqliteConnection connection, string sql, params ReadOnlySpan<object?> parameters)
    {
        using var command = connection.Command(sql, parameters);
        return command.ExecuteNonQuery();
    }

    public static T? Scalar<T>(this SqliteConnection connection, string sql, params ReadOnlySpan<object?> parameters)
    {
        using var command = connection.Command(sql, parameters);
        return command.ExecuteScalar() is T value ? value : default;
    }

    public static Exception Translate(SqliteException exception, CancellationToken cancellationToken = default) => exception.SqliteErrorCode switch
    {
        raw.SQLITE_INTERRUPT when cancellationToken.IsCancellationRequested => new OperationCanceledException(cancellationToken),
        raw.SQLITE_BUSY or raw.SQLITE_LOCKED => new StoreBusyException("A base local está sendo atualizada por outra operação.", exception),
        raw.SQLITE_FULL => new ImportStoreException("Não há espaço em disco para a base local.", exception),
        raw.SQLITE_CORRUPT or raw.SQLITE_NOTADB => new ImportStoreException("O arquivo da base local está danificado. Restaure uma cópia verificada.", exception),
        _ => new ImportStoreException("Não foi possível acessar a base local de importações.", exception),
    };
}

/// <summary>Chave binária que ordena valor/kg de forma exata, sem ponto flutuante.</summary>
internal static class PriceKey
{
    /// <summary>
    /// floor(valor × 2^127 / kg) em 24 bytes, do mais ao menos significativo. Duas razões distintas
    /// com denominadores menores que 2^63 diferem em mais de 2^-126, portanto nunca recebem a mesma
    /// chave; razões iguais sempre recebem. Peso zero não tem preço.
    /// </summary>
    public static byte[]? Create(long value, long kg)
    {
        if (kg == 0)
        {
            return null;
        }

        var divisor = (UInt128)kg;
        var (whole, rest) = UInt128.DivRem((UInt128)value, divisor);
        (var high, rest) = UInt128.DivRem(rest << 64, divisor);
        var low = (rest << 63) / divisor;
        var key = new byte[24];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64BigEndian(key, (ulong)whole);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64BigEndian(key.AsSpan(8), (ulong)high);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64BigEndian(key.AsSpan(16), (ulong)low);
        return key;
    }
}
