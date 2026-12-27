using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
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
}
