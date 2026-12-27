using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using LIARTE.Desktop.Services;
using LIARTE.Desktop.ViewModels;
using LIARTE.Desktop.Views;

namespace LIARTE.Desktop;

/// <summary>Aplicação Avalonia: carrega os estilos e abre a janela principal com o que o <see cref="Services.AppHost"/> montou.</summary>
public sealed partial class App : Application
{
    private readonly AppHost? _host;
    private readonly SingleInstance? _instance;

    public App()
    {
    }

    internal App(AppHost host, SingleInstance instance) => (_host, _instance) = (host, instance);

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (_host is { } host && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            RequestedThemeVariant = PreferencesViewModel.Variant(host.Settings.Load().Theme);
            var window = new MainWindow { DataContext = host.Shell };
            desktop.MainWindow = window;
            host.Shell.RestartRequested += () => desktop.TryShutdown();
            _instance!.Activated += () => Dispatcher.UIThread.Post(() =>
            {
                window.WindowState = window.WindowState == WindowState.Minimized ? WindowState.Normal : window.WindowState;
                window.Activate();
            });
        }

        base.OnFrameworkInitializationCompleted();
    }
}
