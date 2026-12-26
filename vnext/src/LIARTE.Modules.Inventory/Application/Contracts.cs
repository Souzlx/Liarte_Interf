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
}

/// <summary>Limites dos alertas escolhidos pelo usuário.</summary>
public interface IAlertPolicyStore
{
    AlertPolicy Load();

    void Save(AlertPolicy policy);
}

public interface IInventoryExporter
{
    Task<ExportResult> ExportAsync(InventoryData data, StockAnalysis analysis, StockAlerts alerts, string destination, IProgress<ExportProgress>? progress, CancellationToken cancellationToken);
}
