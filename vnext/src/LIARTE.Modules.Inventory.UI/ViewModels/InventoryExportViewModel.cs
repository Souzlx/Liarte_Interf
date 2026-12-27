using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Inventory.UI.ViewModels;

/// <summary>Excel do resultado que está na tela.</summary>
public sealed partial class InventoryExportViewModel(IInventoryExporter exporter, ILogger<InventoryExportViewModel> logger) : ExportJobViewModel
{
    private InventoryPresentation? _view;
    private StockAlerts? _alerts;

    protected override bool HasSource => _view is not null;

    public void Use(InventoryPresentation view, StockAlerts alerts)
    {
        (_view, _alerts) = (view, alerts);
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
        if (_view is not { } view || _alerts is not { } alerts)
        {
            return Task.CompletedTask;
        }

        var name = string.Create(CultureInfo.InvariantCulture, $"{(view.Data.IsSimulated ? "DEMONSTRACAO_" : "")}ESTOQUE_{view.Data.AsOf:yyyy-MM-dd}.xlsx");
        return RunAsync(ExportFormat.Excel, name, (destination, progress, cancellationToken) =>
            exporter.ExportAsync(view.Data, view.Analysis, alerts, destination, progress, cancellationToken));
    }
}
