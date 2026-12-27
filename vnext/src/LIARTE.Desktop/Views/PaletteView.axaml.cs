using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LIARTE.Desktop.ViewModels;

namespace LIARTE.Desktop.Views;

/// <summary>Painel "Ir para". As setas escolhem sem tirar o foco da busca.</summary>
public sealed partial class PaletteView : Overlay
{
    public PaletteView() => InitializeComponent();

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
