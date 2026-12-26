using Avalonia;
using LIARTE.Core;
using LIARTE.Desktop.Services;
using Microsoft.Extensions.Logging;

namespace LIARTE.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        AppProfile profile;
        try
        {
            profile = LaunchOptions.Parse(args);
            profile.Prepare();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return StartupFailure.Show(exception.Message);
        }

        using var log = new FileLoggerProvider(profile.LogDirectory, TimeProvider.System);
        var logger = log.CreateLogger("LIARTE");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => logger.LogCritical(e.ExceptionObject as Exception, "Falha não tratada.");
        AppHost? host = null;
        try
        {
            host = AppHost.Create(profile, log);
            return BuildAvaloniaApp(host).StartWithClassicDesktopLifetime([]);
        }
        catch (Exception exception)
        {
            logger.LogCritical(exception, "O aplicativo foi encerrado por uma falha.");
            return StartupFailure.Show($"{exception.Message}\n\nDetalhes em {profile.LogDirectory}");
        }
        finally
        {
            // Encerra a atualização em andamento; etapas aceitas permanecem para a próxima abertura.
            host?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    private static AppBuilder BuildAvaloniaApp(AppHost host) =>
        AppBuilder.Configure(() => new App(host)).UsePlatformDetect().WithInterFont().LogToTrace();
}
