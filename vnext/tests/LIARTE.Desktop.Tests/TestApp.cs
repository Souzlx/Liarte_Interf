using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using LIARTE.Desktop.Services;
using LIARTE.Desktop.Views;

[assembly: AvaloniaTestApplication(typeof(LIARTE.Desktop.Tests.TestApp))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace LIARTE.Desktop.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public static async Task WaitUntilAsync(Func<bool> condition, string expectation)
    {
        var limit = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < limit, "Tempo esgotado: " + expectation);
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Dispatcher.UIThread.RunJobs();
    }
}

/// <summary>Nenhum teste chega à rede, mesmo por engano.</summary>
public sealed class NoNetworkHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Teste tentou acessar a rede: " + request.RequestUri);
}

/// <summary>Perfil temporário que pode ser fechado e reaberto, como o aplicativo faria.</summary>
public sealed class TestProfile(string name = "demo", HttpMessageHandler? transport = null, IAppUpdates? updates = null) : IAsyncDisposable
{
    private AppHost? _host;
    private Window? _window;

    public string Folder { get; } = Path.Combine(Path.GetTempPath(), "liarte-vnext-testes", Guid.NewGuid().ToString("N"));

    public async Task<(AppHost Host, MainWindow Window)> OpenAsync(double width = 1440, double height = 900)
    {
        await CloseAsync();
        var profile = AppProfile.Resolve(name, Folder);
        profile.Prepare();
        _host = AppHost.Create(profile, stageLatency: TimeSpan.Zero, transport: transport ?? new NoNetworkHandler(), updates: updates);
        // Uma tela baixa com a interface ampliada mostra menos conteúdo que a janela mínima a 100 %.
        var window = new MainWindow { DataContext = _host.Shell, Width = width, Height = height, MinHeight = Math.Min(590, height) };
        _window = window;
        window.Show();
        await TestApp.WaitUntilAsync(() => !_host.Shell.Imports.IsLoading && !_host.Shell.Inventory.IsLoading && !_host.Synchronization.IsRunning, "abertura");
        return (_host, window);
    }

    public async Task CloseAsync()
    {
        _window?.Close();
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        (_host, _window) = (null, null);
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        for (var attempt = 1; ; attempt++)
        {
            // Uma leitura em segundo plano ainda pode estar soltando o arquivo.
            Dispatcher.UIThread.RunJobs();
            try
            {
                Directory.Delete(Folder, recursive: true);
                return;
            }
            catch (IOException) when (attempt < 50)
            {
                await Task.Delay(50);
            }
        }
    }
}
