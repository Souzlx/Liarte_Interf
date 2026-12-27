using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Modules.Imports.Application;
using Microsoft.Extensions.Logging;

namespace LIARTE.Desktop.ViewModels;

/// <summary>Linha da lista de cópias de segurança: data local e período coberto.</summary>
public sealed record BackupRow(BackupInfo Info)
{
    public string Title => $"{Info.CreatedAt.ToLocalTime():dd/MM/yyyy HH:mm}";
    public string Detail => Info.Coverage.Label;
}

/// <summary>Cópias de recuperação: criar e restaurar, sempre com conferência. Uma operação por vez, fora da interface.</summary>
public sealed partial class BackupsViewModel(IBackupService service, ILogger<BackupsViewModel> logger) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private IReadOnlyList<BackupRow> _copies = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand), nameof(AskRestoreCommand), nameof(ConfirmRestoreCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    private bool _hasFailure;

    /// <summary>Cópia escolhida que aguarda a confirmação.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConfirming), nameof(Question))]
    private BackupRow? _pending;

    /// <summary>A base local passou a ser outra; as telas precisam ler de novo.</summary>
    public event Action? Restored;

    public bool IsEmpty => Copies.Count == 0;
    public bool IsConfirming => Pending is not null;
    public string Question => Pending is null ? ""
        : $"Voltar para a cópia de {Pending.Title}? Os dados atuais serão guardados.";

    private bool IsIdle => !IsBusy;

    public void Refresh()
    {
        var copies = service.List();
        if (!copies.SequenceEqual(Copies.Select(row => row.Info)))
        {
            Copies = [.. copies.Select(info => new BackupRow(info))];
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task CreateAsync() => RunAsync("Criando a cópia", () =>
        service.EnsureBackup(CancellationToken.None) is null
            ? "Ainda não há dados para copiar."
            : "Cópia em dia.");

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void AskRestore(BackupRow row) => Pending = row;

    [RelayCommand]
    private void DismissRestore() => Pending = null;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ConfirmRestoreAsync()
    {
        if (Pending is not { } row)
        {
            return;
        }

        Pending = null;
        var restored = false;
        await RunAsync("Restaurando", () =>
        {
            var previous = service.Restore(row.Info.Name, CancellationToken.None);
            restored = true;
            return previous is null ? "Cópia restaurada." : $"Cópia restaurada. Dados anteriores em {previous}";
        });
        if (restored)
        {
            Restored?.Invoke();
        }
    }

    private async Task RunAsync(string running, Func<string> action)
    {
        (IsBusy, HasFailure, Message) = (true, false, running);
        try
        {
            Message = await Task.Run(action);
        }
        catch (Exception exception) when (exception is ImportStoreException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Operação com cópia de recuperação não concluída.");
            (HasFailure, Message) = (true, exception.Message);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }
}
