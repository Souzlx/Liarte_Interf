using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.Application;

/// <summary>
/// De onde vem a base. O módulo só conhece uma base completa e validada; trocar o arquivo por BI, ERP ou SQL
/// é trocar quem implementa esta interface.
/// </summary>
public interface IInventoryStore
{
    /// <summary>Última base aceita, ou nulo quando ainda não há nenhuma.</summary>
    /// <exception cref="InventoryException">A cópia local existe e não pode ser lida.</exception>
    Task<InventoryData?> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Valida o arquivo escolhido e só então o torna a base ativa. O original nunca é alterado.</summary>
    /// <exception cref="InventoryException">O arquivo foi recusado; a base anterior continua ativa.</exception>
    Task<InventoryData> ImportAsync(string path, CancellationToken cancellationToken);

    /// <summary>Bases que já foram substituídas, da mais recente para a mais antiga, sem a que está em uso.</summary>
    Task<IReadOnlyList<InventoryCopy>> CopiesAsync(CancellationToken cancellationToken);

    /// <summary>Volta a usar uma base anterior. A atual passa a ser uma cópia.</summary>
    /// <exception cref="InventoryException">A cópia não existe mais ou foi alterada; nada muda.</exception>
    Task<InventoryData> RestoreAsync(InventoryCopy copy, CancellationToken cancellationToken);
}

/// <summary>Limites dos alertas escolhidos pelo usuário.</summary>
public interface IAlertPolicyStore
{
    AlertPolicy Load();

    void Save(AlertPolicy policy);
}

/// <param name="Id">Nome do arquivo na pasta de cópias.</param>
/// <param name="AsOf">Data da posição.</param>
/// <param name="ReplacedAt">Quando deixou de ser a base em uso.</param>
public sealed record InventoryCopy(string Id, DateOnly AsOf, DateTimeOffset ReplacedAt);

/// <summary>Tudo que está na tela, calculado da mesma base e do mesmo recorte.</summary>
public sealed record StockReport(InventoryData Data, StockAnalysis Analysis, StockAlerts Alerts, PerformanceReport Performance, IReadOnlyList<Comparison> Comparisons);

/// <summary>Gera o Excel de Estoque a partir do mesmo relatório que está na tela.</summary>
public interface IInventoryExporter
{
    Task<ExportResult> ExportAsync(StockReport report, string destination, IProgress<ExportProgress>? progress, CancellationToken cancellationToken);
}
