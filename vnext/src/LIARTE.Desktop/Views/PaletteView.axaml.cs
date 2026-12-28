using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LIARTE.Desktop.ViewModels;

namespace LIARTE.Desktop.Views;

/// <summary>Busca aberta, no mesmo lugar do campo do alto da janela. As setas escolhem sem tirar o foco da busca.</summary>
public sealed partial class PaletteView : Overlay
{
    public static readonly StyledProperty<double> BoxWidthProperty = AvaloniaProperty.Register<PaletteView, double>(nameof(BoxWidth), double.NaN);

    public PaletteView() => InitializeComponent();

    /// <summary>Largura do campo do alto, para que abrir a busca não o mova.</summary>
    public double BoxWidth
    {
        get => GetValue(BoxWidthProperty);
        set => SetValue(BoxWidthProperty, value);
    }

    protected override Control First => SearchBox;

    protected override void Close() => (DataContext as PaletteViewModel)?.Close();

    protected override void OnKey(KeyEventArgs e)
    {
        base.OnKey(e);
        if (e.Handled || DataContext is not PaletteViewModel palette)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Down or Key.Up:
                e.Handled = true;
                palette.Move(e.Key == Key.Down ? 1 : -1);
                Dispatcher.UIThread.Post(() => Results.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.DataContext == palette.Selected)?.BringIntoView());
                break;
            case Key.Enter:
                e.Handled = true;
                palette.RunCommand.Execute(null);
                break;
        }
    }
}
