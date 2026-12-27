using Avalonia.Controls;
using LIARTE.Desktop.ViewModels;

namespace LIARTE.Desktop.Views;

/// <summary>Lista dos atalhos do teclado (F1).</summary>
public sealed partial class ShortcutsView : Overlay
{
    public ShortcutsView() => InitializeComponent();

    protected override Control First => CloseButton;

    protected override void Close() => (DataContext as ShellViewModel)?.CloseShortcutsCommand.Execute(null);
}
