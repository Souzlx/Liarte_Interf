using System.Text.Json;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.Infrastructure;

/// <summary>Guarda no perfil uma cópia idêntica do último arquivo aceito.</summary>
/// <param name="directory">Pasta de dados do perfil.</param>
/// <param name="simulated">Quando informado, só aceita bases sintéticas (verdadeiro) ou reais (falso).</param>
/// <param name="initial">Base usada enquanto nenhuma foi escolhida. Só o perfil de demonstração fornece uma.</param>
public sealed class InventoryFileStore(string directory, bool? simulated = null, Func<InventoryData>? initial = null) : IInventoryStore
{
    private readonly string _path = Path.Combine(directory, "estoque.liarte");

    public Task<InventoryData?> LoadAsync(CancellationToken cancellationToken) => Task.Run(() =>
    {
        if (!File.Exists(_path))
        {
            return initial?.Invoke();
        }

        return InventoryReader.Read(ReadFile(_path), cancellationToken);
    }, cancellationToken);

    public Task<InventoryData> ImportAsync(string path, CancellationToken cancellationToken) => Task.Run(() =>
    {
        // O que é validado é exatamente o que fica guardado, mesmo que o original mude no meio.
        var content = ReadFile(path);
        var data = InventoryReader.Read(content, cancellationToken);
        if (simulated is { } expected && data.IsSimulated != expected)
        {
            throw new InventoryException(expected ? "A demonstração só abre bases sintéticas. Use o LIARTE normal para esta base." : "Esta base é de demonstração e não pode ser usada como estoque real.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            AtomicFile.Write(_path, content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InventoryException("Não foi possível guardar a base de estoque. Confira o espaço em disco.", exception);
        }

        return data;
    }, cancellationToken);

    private static byte[] ReadFile(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > InventoryReader.MaximumCompressed)
            {
                throw new InventoryException("A base ultrapassa o tamanho permitido.");
            }

            var content = new byte[stream.Length];
            stream.ReadExactly(content);
            return content;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InventoryException("Não foi possível abrir o arquivo. Confira se ele ainda existe e se você tem acesso.", exception);
        }
    }
}

/// <summary>Um arquivo ausente ou danificado volta aos limites padrão; é uma preferência, não um dado.</summary>
public sealed class AlertPolicyStore(string directory) : IAlertPolicyStore
{
    private readonly string _path = Path.Combine(directory, "estoque-alertas.json");

    public AlertPolicy Load()
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(_path));
            return new AlertPolicy(document.RootElement.GetProperty("staleDays").GetInt32(), document.RootElement.GetProperty("coverageDays").GetInt32());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException
            or InvalidOperationException or FormatException or ArgumentOutOfRangeException)
        {
            return AlertPolicy.Default;
        }
    }

    public void Save(AlertPolicy policy)
    {
        try
        {
            AtomicFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(new { staleDays = policy.StaleDays, coverageDays = policy.CoverageDays }));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Os limites continuam valendo nesta sessão.
        }
    }
}
