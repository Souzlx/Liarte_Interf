using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LIARTE.Modules.UI.ViewModels;

/// <summary>Uma exportação por vez, em segundo plano e cancelável. Cada módulo define o que exportar.</summary>
public abstract partial class ExportJobViewModel : ObservableObject, IAsyncDisposable
{
    private CancellationTokenSource? _current;
    private Task _running = Task.CompletedTask;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport), nameof(HasStatus))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isExporting;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(HasStatus))]
    private string _error = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFile), nameof(FileSummary), nameof(HasStatus))]
    private ExportResult? _file;

    /// <summary>Pergunta onde salvar; nulo quando o usuário desiste. Fornecido pela janela.</summary>
    public Func<ExportFormat, string, Task<string?>>? AskDestination { get; set; }

    /// <summary>Abre um arquivo ou pasta com o aplicativo padrão do sistema. Fornecido pela janela.</summary>
    public Func<string, Task<bool>>? OpenPath { get; set; }

    public bool HasError => Error.Length > 0;
    public bool HasFile => File is not null;
    public bool HasStatus => IsExporting || HasFile || HasError;
    public string FileSummary => File is { } file ? Path.GetFileName(file.Path) : "";
    public bool CanExport => HasSource && !IsExporting;

    /// <summary>Há um resultado na tela para exportar.</summary>
    protected abstract bool HasSource { get; }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (_current is { } current)
        {
            await current.CancelAsync().ConfigureAwait(false);
        }

        // O arquivo temporário precisa ser removido antes de o processo terminar.
        await _running.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    /// <summary>Os comandos que dependem de <see cref="CanExport"/> precisam ser reavaliados.</summary>
    protected abstract void NotifyExportCommands();

    /// <returns>Mensagem para o usuário, ou nulo quando a falha é um defeito e deve subir.</returns>
    protected abstract string? Explain(Exception exception);

    protected async Task RunAsync(ExportFormat format, string name, Func<string, IProgress<ExportProgress>, CancellationToken, Task<ExportResult>> export)
    {
        if (!HasSource || AskDestination is not { } ask)
        {
            return;
        }

        var destination = await ask(format, name);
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
            var running = export(destination, progress, cancellation.Token);
            _running = running;
            File = await running;
        }
        catch (OperationCanceledException)
        {
            // Cancelar é uma escolha; o arquivo anterior, se havia, continua lá.
        }
        catch (Exception exception) when (Explain(exception) is { } message)
        {
            Error = message;
        }
        finally
        {
            _current = null;
            IsExporting = false;
        }
    }

    partial void OnIsExportingChanged(bool value) => NotifyExportCommands();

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
}
