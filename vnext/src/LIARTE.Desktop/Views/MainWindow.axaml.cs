using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using LIARTE.Desktop.ViewModels;

namespace LIARTE.Desktop.Views;

/// <summary>Imagens da marca, carregadas uma vez.</summary>
public static class Brand
{
    public static readonly Bitmap Logo = Load("liarte-logo-transparente.png");
    public static readonly Bitmap Symbol = Load("liarte-simbolo.png");

    private static Bitmap Load(string name)
    {
        using var stream = AssetLoader.Open(new Uri("avares://LIARTE.Desktop/Assets/" + name));
        return new Bitmap(stream);
    }
}

/// <summary>Janela principal, com o menu e a tela do módulo aberto.</summary>
public sealed partial class MainWindow : Window
{
    private const double CompactWidth = 1080;
    private WindowState _beforeFullScreen = WindowState.Normal;

    static MainWindow() => WindowButtons.Translate();

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Classes.Set("compact", e.NewSize.Width < CompactWidth);
        Opened += async (_, _) =>
        {
            if (DataContext is ShellViewModel shell)
            {
                await shell.StartAsync();
            }
        };
    }

    /// <summary>F11 entra e sai da tela cheia; Esc sai, se nenhum menu aberto usou a tecla antes.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && (e.Key == Key.F11 || (e.Key == Key.Escape && WindowState == WindowState.FullScreen)))
        {
            WindowState = WindowState == WindowState.FullScreen ? _beforeFullScreen : WindowState.FullScreen;
            e.Handled = true;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != WindowStateProperty)
        {
            return;
        }

        if (change.GetNewValue<WindowState>() == WindowState.FullScreen)
        {
            _beforeFullScreen = change.GetOldValue<WindowState>() == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
        }
        else if (change.GetOldValue<WindowState>() == WindowState.FullScreen && change.GetNewValue<WindowState>() == WindowState.Normal
            && _beforeFullScreen == WindowState.Maximized)
        {
            // O botão de sair da biblioteca sempre volta para o tamanho normal.
            Dispatcher.UIThread.Post(() => WindowState = WindowState.Maximized);
        }
    }
}
