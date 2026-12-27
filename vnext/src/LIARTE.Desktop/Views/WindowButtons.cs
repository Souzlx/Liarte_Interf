using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace LIARTE.Desktop.Views;

/// <summary>Nomes em português dos botões da janela. A biblioteca só os traz em inglês e não oferece tradução.</summary>
internal static class WindowButtons
{
    private static readonly Dictionary<string, (string Name, string Tip)> Names = new(StringComparer.Ordinal)
    {
        ["Fullscreen"] = ("Tela cheia", "Tela cheia (F11)"),
        ["ExitFullscreen"] = ("Sair da tela cheia", "Sair da tela cheia (Esc)"),
        ["Minimize"] = ("Minimizar", "Minimizar"),
        ["Maximize"] = ("Maximizar ou restaurar", "Maximizar ou restaurar"),
        ["Close"] = ("Fechar", "Fechar"),
        ["FullscreenClose"] = ("Fechar", "Fechar"),
    };

    /// <summary>Vale para todas as janelas; chamado uma vez, antes de abrir a primeira.</summary>
    public static void Translate() => Control.LoadedEvent.AddClassHandler<Button>((button, _) =>
    {
        if (AutomationProperties.GetAutomationId(button) is { } id && Names.TryGetValue(id, out var text))
        {
            AutomationProperties.SetName(button, text.Name);
            ToolTip.SetTip(button, text.Tip);
        }
    });
}
