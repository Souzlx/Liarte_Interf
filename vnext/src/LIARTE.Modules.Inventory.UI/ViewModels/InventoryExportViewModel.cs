using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Inventory.UI.ViewModels;

/// <summary>Excel do resultado que está na tela.</summary>
public sealed partial class InventoryExportViewModel(IInventoryExporter exporter, ILogger<InventoryExportViewModel> logger) : ExportJobViewModel
{
    private Func<StockReport>? _source;

    protected override bool HasSource => _source is not null;

    /// <param name="source">Monta o relatório na hora de exportar, com as escolhas que estiverem na tela.</param>
    public void Use(Func<StockReport> source)
    {
        _source = source;
        OnPropertyChanged(nameof(CanExport));
        NotifyExportCommands();
    }

    protected override void NotifyExportCommands() => ExportCommand.NotifyCanExecuteChanged();

    protected override string? Explain(Exception exception)
    {
        if (exception is not ExportException)
        {
            return null;
        }

        logger.LogWarning(exception, "Exportação do estoque não concluída.");
        return exception.Message;
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportAsync()
    {
        if (_source is not { } source)
        {
            return Task.CompletedTask;
        }

        var report = source();

        var name = string.Create(CultureInfo.InvariantCulture, $"{(report.Data.IsSimulated ? "DEMONSTRACAO_" : "")}ESTOQUE_{report.Data.AsOf:yyyy-MM-dd}.xlsx");
        return RunAsync(ExportFormat.Excel, name, (destination, progress, cancellationToken) =>
            exporter.ExportAsync(report, destination, progress, cancellationToken));
    }
}
