using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Exportação do resultado que está na tela. Corre em segundo plano, uma por vez, e pode ser cancelada.</summary>
public sealed partial class ExportViewModel(IImportExporter exporter, ILogger<ExportViewModel> logger) : ObservableObject, IAsyncDisposable
{
    private CancellationTokenSource? _current;
    private Task _running = Task.CompletedTask;
    private ImportQueryResult? _result;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport), nameof(CanExportPdf))]
    [NotifyCanExecuteChangedFor(nameof(ExportFullCommand), nameof(ExportSelectionCommand), nameof(ExportPdfCommand), nameof(CancelCommand))]
    private bool _isExporting;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _error = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFile), nameof(FileSummary))]
    private ExportResult? _file;

    /// <summary>Pergunta onde salvar; nulo quando o usuário desiste. Fornecido pela janela.</summary>
    public Func<ExportFormat, string, Task<string?>>? AskDestination { get; set; }

    /// <summary>Abre um arquivo ou pasta com o aplicativo padrão do sistema. Fornecido pela janela.</summary>
    public Func<string, Task<bool>>? OpenPath { get; set; }

    public bool HasError => Error.Length > 0;
    public bool HasFile => File is not null;
    public bool CanExport => _result is not null && !IsExporting;
    public bool CanExportPdf => CanExport && _result!.Selection.Base == ImportBase.General;
    public string FileSummary => File is not { } file ? ""
        : $"{Path.GetFileName(file.Path)} · {(file.Pages is { } pages ? $"{ExactNumbers.Format(file.Rows)} linhas em {pages} {(pages == 1 ? "página" : "páginas")}" : $"{ExactNumbers.Format(file.Records)} registros conferidos")}";
    public string PdfHint => _result?.Selection.Base == ImportBase.Municipal
        ? "Disponível na base geral, que publica NCM, URF e CIF"
        : "Relação comercial em A4 com os filtros atuais: só registros acima de 1.000 kg, sem aeroportos";

    /// <summary>O próximo arquivo usa exatamente este resultado, mesmo que a base seja atualizada depois.</summary>
    public void Use(ImportQueryResult result)
    {
        _result = result;
        OnPropertyChanged(nameof(CanExport));
        OnPropertyChanged(nameof(CanExportPdf));
        OnPropertyChanged(nameof(PdfHint));
        ExportFullCommand.NotifyCanExecuteChanged();
        ExportSelectionCommand.NotifyCanExecuteChanged();
        ExportPdfCommand.NotifyCanExecuteChanged();
    }

    public async ValueTask DisposeAsync()
    {
        if (_current is { } current)
        {
            await current.CancelAsync().ConfigureAwait(false);
        }

        // O arquivo temporário precisa ser removido antes de o processo terminar.
        await _running.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportFullAsync() => ExportAsync(ExportFormat.Excel, ExportScope.FullPeriod);

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportSelectionAsync() => ExportAsync(ExportFormat.Excel, ExportScope.Selection);

    [RelayCommand(CanExecute = nameof(CanExportPdf))]
    private Task ExportPdfAsync() => ExportAsync(ExportFormat.Pdf, ExportScope.Selection);

    [RelayCommand(CanExecute = nameof(IsExporting))]
    private void Cancel() => _current?.Cancel();

    [RelayCommand]
    private void Dismiss() => (File, Error) = (null, "");

    [RelayCommand]
    private Task OpenFileAsync() => OpenAsync(File?.Path);

    [RelayCommand]
    private Task OpenFolderAsync() => OpenAsync(Path.GetDirectoryName(File?.Path));

    private async Task OpenAsync(string? path)
    {
        if (path is not null && OpenPath is { } open && !await open(path))
        {
            Error = $"O sistema não conseguiu abrir {path}. O arquivo foi salvo.";
        }
    }

    private async Task ExportAsync(ExportFormat format, ExportScope scope)
    {
        if (_result is not { } result || AskDestination is not { } ask)
        {
            return;
        }

        var destination = await ask(format, ExportRequest.FileName(format, scope, result.Selection.Period, result.Revision.IsSimulated));
        if (destination is null || IsExporting)
        {
            return;
        }

        Dismiss();
        IsExporting = true;
        (Progress, Message) = (0, "Preparando");
        using var cancellation = _current = new CancellationTokenSource();
        try
        {
            var progress = new Progress<ExportProgress>(item => (Progress, Message) = (item.Fraction * 100, item.Message));
            var running = exporter.ExportAsync(new ExportRequest(format, scope, result.Selection, result.Revision.Id, destination), progress, cancellation.Token);
            _running = running;
            File = await running;
        }
        catch (OperationCanceledException)
        {
            // Cancelar é uma escolha; o arquivo anterior, se havia, continua lá.
        }
        catch (Exception exception) when (exception is ExportException or CoverageUnavailableException or ImportStoreException)
        {
            Error = exception.Message;
            logger.LogWarning(exception, "Exportação não concluída.");
        }
        finally
        {
            _current = null;
            IsExporting = false;
        }
    }
}
