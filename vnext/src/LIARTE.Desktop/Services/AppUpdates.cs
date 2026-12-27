using System.Reflection;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Exceptions;
using Velopack.Sources;

namespace LIARTE.Desktop.Services;

/// <summary>Atualização do próprio aplicativo. Baixa em segundo plano e nunca reinicia sem um comando.</summary>
public interface IAppUpdates
{
    /// <summary>Versão baixada e conferida, à espera de reinício. Nula quando não há.</summary>
    string? Ready { get; }

    /// <summary>Procura e baixa a versão mais nova. Falhas ficam só no registro: o aplicativo continua útil sem elas.</summary>
    Task CheckAsync(CancellationToken cancellationToken);

    void ApplyAndRestart();
}

/// <summary>Execução pelo código-fonte ou em testes: não há instalação para atualizar.</summary>
public sealed class NoAppUpdates : IAppUpdates
{
    public string? Ready => null;

    public Task CheckAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void ApplyAndRestart()
    {
    }
}

/// <summary>Atualiza a instalação feita pelo Velopack a partir das versões publicadas no GitHub.</summary>
public sealed class VelopackAppUpdates : IAppUpdates
{
    public const string Repository = "https://github.com/Souzlx/Liarte_Interf";
    private readonly UpdateManager _manager;
    private readonly string[] _arguments;
    private readonly ILogger _logger;

    /// <param name="folder">Pasta de pacotes para ensaio; nula usa o repositório.</param>
    /// <param name="arguments">Opções repassadas ao reabrir, para voltar ao mesmo perfil.</param>
    /// <param name="logger">Registro técnico.</param>
    public VelopackAppUpdates(string? folder, string[] arguments, ILogger logger)
    {
        // Quem usa uma versão de teste recebe as próximas versões de teste; quem usa a estável, só as estáveis.
        IUpdateSource source = folder is null
            ? new GithubSource(Repository, null, prerelease: AppVersion.IsPrerelease)
            : new SimpleFileSource(new DirectoryInfo(folder));
        _manager = new UpdateManager(source);
        _arguments = arguments;
        _logger = logger;
    }

    public bool IsInstalled => _manager.IsInstalled;

    public string? Ready => _manager.IsInstalled ? _manager.UpdatePendingRestart?.Version.ToString() : null;

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        if (!_manager.IsInstalled || Ready is not null)
        {
            return;
        }

        try
        {
            if (await _manager.CheckForUpdatesAsync().WaitAsync(cancellationToken).ConfigureAwait(false) is { } update)
            {
                await _manager.DownloadUpdatesAsync(update, cancelToken: cancellationToken).ConfigureAwait(false);
                _logger.LogInformation("Versão {Version} baixada.", update.TargetFullRelease.Version);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException or OperationCanceledException
            or ChecksumFailedException or AcquireLockFailedException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Não foi possível verificar uma nova versão.");
        }
    }

    public void ApplyAndRestart()
    {
        if (_manager.IsInstalled && _manager.UpdatePendingRestart is { } pending)
        {
            _logger.LogInformation("Aplicando a versão {Version}.", pending.Version);

            // O atualizador espera o encerramento normal; a base é fechada antes da troca dos arquivos.
            _manager.WaitExitThenApplyUpdates(pending, silent: true, restart: true, _arguments);
        }
    }
}

/// <summary>Versão deste executável, como aparece em Preferências. Um sufixo, como "-beta.5", indica prévia.</summary>
public static class AppVersion
{
    public static string Current { get; } =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    public static bool IsPrerelease => Current.Contains('-', StringComparison.Ordinal);
}
