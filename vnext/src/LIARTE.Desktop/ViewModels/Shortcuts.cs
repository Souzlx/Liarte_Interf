namespace LIARTE.Desktop.ViewModels;

/// <summary>Atalho mostrado na lista (F1).</summary>
public sealed record Shortcut(string Title, string Combination)
{
    public IReadOnlyList<string> Keys => Split(Combination);

    public static IReadOnlyList<string> Split(string combination) => combination.Split('+', StringSplitOptions.RemoveEmptyEntries);
}

/// <summary>Atalhos de um mesmo assunto.</summary>
public sealed record ShortcutGroup(string Title, IReadOnlyList<Shortcut> Shortcuts);

/// <summary>A lista completa de atalhos da janela. Os gestos ficam em MainWindow; um teste confere que cada um funciona.</summary>
public static class Shortcuts
{
    public static IReadOnlyList<ShortcutGroup> Actions { get; } =
    [
        new("Consultas", [new("Buscar", "Ctrl+K"), new("Salvar consulta", "Ctrl+S"), new("Exportar", "Ctrl+E"), new("Atualizar", "F5"), new("Lia ao lado", "Ctrl+L")]),
        new("Tamanho", [new("Aumentar", "Ctrl+mais"), new("Diminuir", "Ctrl+menos"), new("Voltar a 100 %", "Ctrl+0")]),
    ];

    public static IReadOnlyList<ShortcutGroup> Screens { get; } =
    [
        new("Telas",
        [
            new("Início", "Ctrl+1"), new("Importações", "Ctrl+2"), new("Estoque", "Ctrl+3"), new("Lia", "Ctrl+4"), new("Preferências", "Ctrl+5"),
            new("Tela cheia", "F11"), new("Sair ou cancelar", "Esc"), new("Atalhos", "F1"),
        ]),
    ];
}
