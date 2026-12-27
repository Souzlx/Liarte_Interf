using Avalonia;
using LIARTE.Desktop.Services;
using Microsoft.Extensions.Logging;
using Velopack;

namespace LIARTE.Desktop;

/// <summary>Entrada do executável: trata a instalação e as atualizações, garante uma janela por perfil e inicia a interface.</summary>
internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Primeiro de tudo: na instalação, atualização e remoção o executável é chamado só para isto e termina aqui.
        // A versão baixada não é aplicada agora porque outra janela pode estar aberta.
        var restartedByUpdate = false;
        VelopackApp.Build().SetAutoApplyOnStartup(false).OnRestarted(_ => restartedByUpdate = true).Run();
        LaunchOptions options;
        try
        {
            options = LaunchOptions.Parse(args);
            options.Profile.Prepare();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return StartupFailure.Show(exception.Message);
        }

        using var instance = SingleInstance.TryAcquire(options.Profile.Root);
        if (instance is null)
        {
            return 0;
        }

        using var log = new FileLoggerProvider(options.Profile.LogDirectory, TimeProvider.System);
        var logger = log.CreateLogger("LIARTE");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => logger.LogCritical(e.ExceptionObject as Exception, "Falha não tratada.");
        AppHost? host = null;
        try
        {
            var updates = new VelopackAppUpdates(options.Updates, args, logger);
            // Se a instalação falhou, tentar de novo agora prenderia o usuário em um ciclo de reinícios.
            if (updates.Ready is not null && !restartedByUpdate)
            {
                updates.ApplyAndRestart();
                return 0;
            }

            host = AppHost.Create(options.Profile, log, updates: updates.IsInstalled ? updates : null);
            return BuildAvaloniaApp(host, instance).StartWithClassicDesktopLifetime([]);
        }
        catch (Exception exception)
        {
            logger.LogCritical(exception, "O aplicativo foi encerrado por uma falha.");
            return StartupFailure.Show($"{exception.Message}\n\nDetalhes em {options.Profile.LogDirectory}");
        }
        finally
        {
            // Encerra a atualização em andamento; etapas aceitas permanecem para a próxima abertura.
            host?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    private static AppBuilder BuildAvaloniaApp(AppHost host, SingleInstance instance) =>
        AppBuilder.Configure(() => new App(host, instance)).UsePlatformDetect().WithInterFont().LogToTrace();
}
