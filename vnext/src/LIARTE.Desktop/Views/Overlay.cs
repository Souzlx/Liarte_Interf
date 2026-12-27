using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

namespace LIARTE.Desktop.Views;

/// <summary>Painel sobre a janela inteira. Recebe o foco ao abrir e o devolve ao fechar; Esc e um clique fora fecham.</summary>
public abstract class Overlay : UserControl
{
    private IInputElement? _before;

    protected Overlay()
    {
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        AddHandler(KeyDownEvent, (_, e) => OnKey(e), RoutingStrategies.Tunnel);
    }

    /// <summary>Ícones pelo nome, para que as listas não conheçam desenhos.</summary>
    public static readonly IValueConverter Icons = new FuncValueConverter<string, Geometry?>(key =>
        key is not null && Application.Current is { } application && application.TryGetResource(key, null, out var icon) ? icon as Geometry : null);

    /// <summary>Controle que recebe o foco ao abrir.</summary>
    protected abstract Control First { get; }

    protected abstract void Close();

    protected virtual void OnKey(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    protected void OnBackdropPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source == sender)
        {
            Close();
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsVisibleProperty || TopLevel.GetTopLevel(this) is not { } window)
        {
            return;
        }

        if (IsVisible)
        {
            _before = window.FocusManager?.GetFocusedElement();
            Dispatcher.UIThread.Post(() => First.Focus());
        }
        else
        {
            _before?.Focus();
            _before = null;
        }
    }
}
