using System.Text.Json;
using LIARTE.Modules.UI.ViewModels;

namespace LIARTE.Desktop.Services;

/// <summary>Colunas escondidas de cada tabela, no perfil. Um arquivo ilegível volta a mostrar todas.</summary>
public sealed class ColumnStore(string path) : IColumnStore
{
    private readonly Lock _gate = new();

    public IReadOnlyList<string> Load(string table)
    {
        lock (_gate)
        {
            return Read().GetValueOrDefault(table) ?? [];
        }
    }

    public void Save(string table, IReadOnlyList<string> hidden)
    {
        lock (_gate)
        {
            var tables = Read();
            tables[table] = [.. hidden];
            try
            {
                AtomicFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(tables));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A escolha vale até fechar o aplicativo.
            }
        }
    }

    private Dictionary<string, string[]> Read()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllBytes(path)) ?? [] : [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }
}
