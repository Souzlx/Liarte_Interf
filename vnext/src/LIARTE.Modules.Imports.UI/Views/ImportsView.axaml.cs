using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using LIARTE.Modules.Imports.UI.ViewModels;

namespace LIARTE.Modules.Imports.UI.Views;

/// <summary>Tela Importações: consultas salvas, filtros, abas e menu Exportar.</summary>
public sealed partial class ImportsView : UserControl
{
    private ImportsViewModel? _attached;

    public ImportsView() => InitializeComponent();

    /// <summary>A tela é recriada a cada visita; só a que está na janela responde aos atalhos.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is ImportsViewModel view)
        {
            _attached = view;
            view.MenuRequested += OpenMenu;
            view.Saved.Finished += CloseSave;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_attached is { } view)
        {
            view.MenuRequested -= OpenMenu;
            view.Saved.Finished -= CloseSave;
            _attached = null;
        }
    }

    private void OpenMenu(ImportsMenu menu)
    {
        var button = menu == ImportsMenu.Export ? ExportButton : SaveButton;
        if (button.IsEffectivelyVisible && button.IsEffectivelyEnabled)
        {
            button.Flyout?.ShowAt(button);
        }
    }

    private void OnSaveOpened(object? sender, EventArgs e)
    {
        (DataContext as ImportsViewModel)?.Saved.Begin();
        SavedName.Focus();
        SavedName.SelectAll();
    }

    /// <summary>IsDefault não recebe a tecla dentro de um painel suspenso.</summary>
    private void OnSaveKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.Source is TextBox && DataContext is ImportsViewModel { Saved: { } saved } && saved.SaveCommand.CanExecute(null))
        {
            e.Handled = true;
            saved.SaveCommand.Execute(null);
        }
    }

    private void OnSaveCancelled(object? sender, RoutedEventArgs e) => CloseSave();

    private void CloseSave() => SaveButton.CloseAfterClick();

    private void OnExportSelected(object? sender, RoutedEventArgs e) => ExportButton.CloseAfterClick();

    private void OnBaseSelected(object? sender, RoutedEventArgs e) => BasePill.CloseAfterClick();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is ImportsViewModel view)
        {
            view.CopyText = async text => await (TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(text) ?? Task.CompletedTask);
        }
    }
}
