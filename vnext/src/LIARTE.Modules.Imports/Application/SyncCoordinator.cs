using LIARTE.Modules.Imports.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Imports.Application;

/// <param name="Name">Identifica a cópia dentro da pasta de cópias.</param>
/// <param name="Coverage">Período coberto pela revisão copiada.</param>
/// <param name="Bytes">Tamanho em disco.</param>
public sealed record BackupInfo(string Name, long Revision, MonthRange Coverage, DateTimeOffset CreatedAt, long Bytes);

/// <summary>Cópia de recuperação da revisão aceita.</summary>
public interface IBackupService
{
    /// <summary>Cópias legíveis desta base, da mais recente para a mais antiga. Não confere o conteúdo.</summary>
    IReadOnlyList<BackupInfo> List();

    /// <summary>Confere a cópia por inteiro; falha com <see cref="ImportStoreException"/> quando ela não serve.</summary>
    void Check(string name, CancellationToken cancellationToken);

    /// <summary>
    /// Confere a cópia por inteiro e a coloca no lugar da base local. O arquivo substituído é guardado
    /// e nunca excluído. Recusa enquanto houver atualização ou consulta em andamento.
    /// </summary>
    /// <returns>Pasta com a base substituída; nulo quando não havia base.</returns>
    string? Restore(string name, CancellationToken cancellationToken);

    /// <summary>Cria a cópia verificada da revisão ativa, se ainda não existir. Nulo quando não há revisão.</summary>
    string? EnsureBackup(CancellationToken cancellationToken);
}

/// <summary>
/// Executa a sincronização fora da interface: agrupa pedidos simultâneos, repete no intervalo de
/// verificação e respeita a pausa da fonte. As consultas não dependem deste serviço.
/// </summary>
public sealed class SyncCoordinator(
    ImportSynchronizer synchronizer, IImportStore store, IBackupService backup, SyncOptions options, ILogger<SyncCoordinator> logger, TimeProvider? time = null)
    : IAsyncDisposable
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _shutdown = new();
    private CancellationTokenSource? _current;
    private Task<SyncOutcome?>? _running;
    private Task? _loop;
    private DateTimeOffset _notBefore;

    /// <summary>Emitido em uma thread de trabalho a cada mudança de estado ou andamento.</summary>
    public event Action? Changed;

    public SyncProgress? Progress { get; private set; }

    /// <summary>Última cópia verificada nesta sessão.</summary>
    public string? LastBackup { get; private set; }

    public bool IsRunning
    {
        get
        {
            lock (_lock)
            {
                return _running is { IsCompleted: false };
            }
        }
    }

    public SyncStatus GetStatus() => store.GetStatus();

    public void Start()
    {
        lock (_lock)
        {
            _loop ??= Task.Run(LoopAsync);
        }
    }

    /// <summary>Pedidos feitos durante uma atualização aguardam a mesma execução. Nulo indica falha ou cancelamento, já registrados no estado.</summary>
    public Task<SyncOutcome?> RequestAsync(bool force = false, bool audit = false)
    {
        lock (_lock)
        {
            if (_running is { IsCompleted: false } running)
            {
                return running;
            }

            if (_shutdown.IsCancellationRequested || _time.GetUtcNow() < _notBefore)
            {
                return Task.FromResult<SyncOutcome?>(null);
            }

            _current?.Dispose();
            _current = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
            var token = _current.Token;
            _running = Task.Run(() => RunAsync(force, audit, token));

            // Só depois da conclusão: um assinante precisa observar IsRunning falso.
            _ = _running.ContinueWith(_ => Changed?.Invoke(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            return _running;
        }
    }

    public void Cancel()
    {
        lock (_lock)
        {
            if (_running is { IsCompleted: false })
            {
                _current?.Cancel();
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _shutdown.CancelAsync().ConfigureAwait(false);
        Task?[] pending;
        lock (_lock)
        {
            pending = [_loop, _running];
        }

        foreach (var task in pending.OfType<Task>())
        {
            await task.ConfigureAwait(false);
        }

        _current?.Dispose();
        _shutdown.Dispose();
    }

    private async Task LoopAsync()
    {
        using var timer = new PeriodicTimer(options.CheckInterval, _time);
        try
        {
            do
            {
                await RequestAsync().ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(_shutdown.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task<SyncOutcome?> RunAsync(bool force, bool audit, CancellationToken cancellationToken)
    {
        SyncOutcome? outcome = null;
        try
        {
            outcome = await synchronizer.SynchronizeAsync(force, audit, new Reporter(this), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("A atualização das importações foi cancelada.");
        }
        catch (SourceRateLimitException exception)
        {
            _notBefore = _time.GetUtcNow() + exception.RetryAfter;
            logger.LogWarning("{Message}", exception.Message);
        }
        catch (Exception exception)
        {
            // Uma falha de atualização nunca interrompe as consultas; ela fica visível no estado.
            logger.LogWarning(exception, "A atualização das importações não foi concluída.");
        }

        try
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                LastBackup = backup.EnsureBackup(cancellationToken) ?? LastBackup;
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Não foi possível criar a cópia de recuperação.");
        }

        Progress = null;
        return outcome;
    }

    private sealed class Reporter(SyncCoordinator owner) : IProgress<SyncProgress>
    {
        public void Report(SyncProgress value)
        {
            owner.Progress = value;
            owner.Changed?.Invoke();
        }
    }
}
