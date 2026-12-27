using Avalonia.Controls;
using Avalonia.Threading;

namespace LIARTE.Modules.UI.Views;

/// <summary>Ajuste do comportamento dos menus suspensos.</summary>
public static class FlyoutExtensions
{
    /// <summary>
    /// Fecha o menu depois que o clique terminar. O evento Click vem antes do comando, e fechar o menu
    /// nesse momento desfaz a ligação do botão com o comando, que deixaria de ser executado.
    /// </summary>
    public static void CloseAfterClick(this Button owner) => Dispatcher.UIThread.Post(() => owner.Flyout?.Hide());
}
