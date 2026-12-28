using CommunityToolkit.Mvvm.Input;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Exportação do resultado que está na tela.</summary>
public sealed partial class ExportViewModel(IImportExporter exporter, ILogger<ExportViewModel> logger) : ExportJobViewModel
{
    private ImportQueryResult? _result;

    public bool CanExportPdf => CanExport && _result!.Selection.Base == ImportBase.General;
    public string PdfHint => _result?.Selection.Base == ImportBase.Municipal
        ? "Disponível só na base geral"
        : "Registros acima de 1.000 kg, sem aeroportos";

    protected override bool HasSource => _result is not null;

    /// <summary>O próximo arquivo usa exatamente este resultado, mesmo que a base seja atualizada depois.</summary>
    public void Use(ImportQueryResult result)
    {
        _result = result;
        OnPropertyChanged(nameof(CanExport));
        OnPropertyChanged(nameof(PdfHint));
        NotifyExportCommands();
    }

    protected override void NotifyExportCommands()
    {
        OnPropertyChanged(nameof(CanExportPdf));
        ExportFullCommand.NotifyCanExecuteChanged();
        ExportSelectionCommand.NotifyCanExecuteChanged();
        ExportPdfCommand.NotifyCanExecuteChanged();
    }

    protected override string? Explain(Exception exception)
    {
        if (exception is not (ExportException or CoverageUnavailableException or ImportStoreException))
        {
            return null;
        }

        logger.LogWarning(exception, "Exportação não concluída.");
        return exception.Message;
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportFullAsync() => ExportAsync(ExportFormat.Excel, ExportScope.FullPeriod);

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportSelectionAsync() => ExportAsync(ExportFormat.Excel, ExportScope.Selection);

    [RelayCommand(CanExecute = nameof(CanExportPdf))]
    private Task ExportPdfAsync() => ExportAsync(ExportFormat.Pdf, ExportScope.Selection);

    /// <summary>Um mês escolhido no gráfico é um filtro: o arquivo do período completo não o considera.</summary>
    private static Selection Scoped(Selection selection, ExportScope scope) =>
        selection.Timeline is null ? selection : scope == ExportScope.FullPeriod ? selection with { Period = selection.Span, Timeline = null } : selection with { Timeline = null };

    private Task ExportAsync(ExportFormat format, ExportScope scope) => _result is not { } result ? Task.CompletedTask
        : RunAsync(format, ExportRequest.FileName(format, scope, Scoped(result.Selection, scope).Period, result.Revision.IsSimulated),
            (destination, progress, cancellationToken) =>
                exporter.ExportAsync(new ExportRequest(format, scope, Scoped(result.Selection, scope), result.Revision.Id, destination), progress, cancellationToken));
}
