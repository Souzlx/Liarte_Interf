using System.Security.Cryptography;

namespace LIARTE.Documents;

/// <summary>Gera ao lado, confere e só então publica. O arquivo anterior permanece até a troca final.</summary>
internal static class DocumentFile
{
    /// <param name="path">Arquivo escolhido pelo usuário.</param>
    /// <param name="extension">Extensão obrigatória, com ponto.</param>
    /// <param name="produce">Grava e confere o arquivo temporário recebido.</param>
    /// <param name="cancellationToken">Cancelar antes da troca não deixa vestígio.</param>
    /// <returns>Caminho completo, SHA-256 do arquivo publicado e o resultado de <paramref name="produce"/>.</returns>
    public static async Task<(string Path, string Sha256, T Result)> PublishAsync<T>(string path, string extension, Func<string, Task<T>> produce, CancellationToken cancellationToken)
    {
        var destination = Path.GetFullPath(path);
        if (!string.Equals(Path.GetExtension(destination), extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new ExportException($"Escolha um arquivo {extension}.");
        }

        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".liarte-{Guid.NewGuid():N}{Path.GetExtension(destination)}");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            var result = await produce(temporary).ConfigureAwait(false);
            string digest;
            await using (var stream = File.OpenRead(temporary))
            {
                digest = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, destination, overwrite: true);
            return (destination, digest, result);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new ExportException($"Não foi possível salvar {Path.GetFileName(destination)}. Se ele estiver aberto, feche-o e tente novamente.", exception);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Xml.XmlException)
        {
            throw new ExportException($"Não foi possível salvar {Path.GetFileName(destination)}. Confira o espaço em disco e, se o arquivo estiver aberto, feche-o.", exception);
        }
        finally
        {
            Discard(temporary);
        }
    }

    public static FileStream Create(string path) => new(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 16);

    private static void Discard(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
