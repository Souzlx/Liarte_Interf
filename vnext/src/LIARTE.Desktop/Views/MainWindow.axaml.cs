using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
    /// <summary>Abaixo disso o menu vira um trilho de ícones, e a tela fica com a largura.</summary>
    private const double CompactWidth = 1380;

    /// <summary>Menor janela que comporta uma tela e a Lia lado a lado.</summary>
    private const double SideWidth = 1180;

    /// <summary>Espaço dos quatro botões da janela.</summary>
    private const double WindowButtonsWidth = 190;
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
        TopRow.ColumnDefinitions[0].MaxWidth = 620;
        SizeChanged += (_, _) => FitContent();
        // A busca cobre só a tela; um clique no menu ou na Lia também a fecha.
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (_shell is { Palette.IsOpen: true } shell && (e.Source as Visual)?.FindAncestorOfType<PaletteView>(includeSelf: true) is null)
            {
                shell.Palette.Close();
            }
        }, RoutingStrategies.Tunnel);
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
        _shell?.PropertyChanged -= OnShellChanged;
        _shell = DataContext as ShellViewModel;
        _shell?.Preferences.PropertyChanged += OnPreferenceChanged;
        _shell?.FullScreenRequested += ToggleFullScreen;
        _shell?.PropertyChanged += OnShellChanged;
        ApplyScale();
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.ShowsLia))
        {
            FitContent();
        }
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
        var width = ClientSize.Width / Scale;
        Classes.Set("compact", width < CompactWidth);
        var margin = WindowDecorationMargin * (1 / Scale);
        Body.Margin = new Thickness(margin.Left, 0, margin.Right, margin.Bottom);
        Side.Padding = new Thickness(0, margin.Top, 0, 0);
        _shell?.HasRoomForLia = width >= SideWidth;
        var buttons = margin.Top > 0 && _shell?.ShowsLia != true ? WindowButtonsWidth / Scale : 0;
        TopRow.Margin = new Thickness(28, 0, 28 + buttons, 0);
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
