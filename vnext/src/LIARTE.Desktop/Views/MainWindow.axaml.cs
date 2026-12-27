using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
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

/// <summary>Janela principal, com o menu, a tela do módulo aberto e o tamanho da interface.</summary>
public sealed partial class MainWindow : Window
{
    private const double CompactWidth = 1080;
    private static readonly Size Smallest = new(760, 590);
    private WindowState _beforeFullScreen = WindowState.Normal;

    private ShellViewModel? _shell;

    static MainWindow()
    {
        WindowButtons.Translate();

        // Menus, listas e dicas são janelas próprias: sem isto, abririam no tamanho de 100 %.
        Popup.PlacementTargetProperty.Changed.AddClassHandler<Popup>((popup, _) => popup.InheritsTransform = true);
    }

    private double Scale => (_shell?.Preferences.Scale ?? 100) / 100d;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => FitContent();
        Opened += async (_, _) =>
        {
            if (DataContext is ShellViewModel shell)
            {
                await shell.StartAsync();
            }
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _shell?.Preferences.PropertyChanged -= OnPreferenceChanged;
        _shell?.FullScreenRequested -= ToggleFullScreen;
        _shell = DataContext as ShellViewModel;
        _shell?.Preferences.PropertyChanged += OnPreferenceChanged;
        _shell?.FullScreenRequested += ToggleFullScreen;
        ApplyScale();
    }

    private void OnPreferenceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PreferencesViewModel.Scale))
        {
            ApplyScale();
        }
    }

    /// <summary>Amplia tudo por igual. O tamanho mínimo da janela acompanha, sem passar do que a tela comporta.</summary>
    private void ApplyScale()
    {
        Zoom.LayoutTransform = Scale == 1 ? null : new ScaleTransform(Scale, Scale);
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        var room = screen is null ? Smallest : screen.WorkingArea.Size.ToSize(screen.Scaling);
        MinWidth = Math.Max(Smallest.Width, Math.Min(Smallest.Width * Scale, room.Width));
        MinHeight = Math.Max(Smallest.Height, Math.Min(Smallest.Height * Scale, room.Height));
        FitContent();
    }

    /// <summary>A largura que conta é a do conteúdo, e os botões da janela não crescem com ele.</summary>
    private void FitContent()
    {
        Classes.Set("compact", ClientSize.Width / Scale < CompactWidth);
        Host.Margin = WindowDecorationMargin * (1 / Scale);
    }

    private void ToggleFullScreen() => WindowState = WindowState == WindowState.FullScreen ? _beforeFullScreen : WindowState.FullScreen;

    /// <summary>F11 entra e sai da tela cheia; Esc sai, se nenhum menu aberto usou a tecla antes.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && (e.Key == Key.F11 || (e.Key == Key.Escape && WindowState == WindowState.FullScreen)))
        {
            ToggleFullScreen();
            e.Handled = true;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowDecorationMarginProperty && Host is not null)
        {
            FitContent();
        }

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
