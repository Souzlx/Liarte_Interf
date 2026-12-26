using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LIARTE.Desktop.Services;
using LIARTE.Desktop.ViewModels;
using LIARTE.Desktop.Views;

namespace LIARTE.Desktop;

public sealed partial class App(AppHost? host) : Application
{
    public App()
        : this(null)
    {
    }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (host is not null && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            RequestedThemeVariant = PreferencesViewModel.Variant(host.Settings.Load().Theme);
            desktop.MainWindow = new MainWindow { DataContext = host.Shell };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
