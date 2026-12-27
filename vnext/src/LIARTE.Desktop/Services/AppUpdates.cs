using System.Reflection;
using Microsoft.Extensions.Logging;
using Velopack;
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

/// <summary>Procura uma versão nova ao abrir e a cada duas horas, para quem deixa a janela aberta.</summary>
public sealed class UpdateWatch(IAppUpdates updates, TimeProvider time)
{
    /// <summary>O GitHub aceita 60 consultas por hora de cada endereço de internet, que um escritório inteiro divide.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(2);

    /// <summary>Termina quando há uma versão pronta para instalar, e a devolve.</summary>
    public async Task<string> WaitAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        while (true)
        {
            await Task.Run(() => updates.CheckAsync(cancellationToken), cancellationToken);
            if (updates.Ready is { } version)
            {
                return version;
            }

            await timer.WaitForNextTickAsync(cancellationToken);
        }
    }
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
            else
            {
                _logger.LogInformation("Nenhuma versão mais nova que a {Version}.", AppVersion.Current);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Qualquer falha fica no registro. Uma que escapasse encerraria as próximas verificações.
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
