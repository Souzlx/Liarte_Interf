namespace LIARTE.Modules.Assistant.Domain;

/// <summary>O nome da assistente. Chamá-la, em qualquer ponto da frase, não muda o pedido.</summary>
public static class SpokenName
{
    public const string Name = "Lia";

    /// <summary>"Oi, Lia, e da Índia?": o cumprimento sai junto com o nome.</summary>
    private static readonly HashSet<string> Greetings = ["oi", "ola", "ei", "bom", "boa", "dia", "tarde", "noite"];

    public static bool Is(string key) => key is "lia" or "assistente";

    public static bool IsGreeting(string key) => Greetings.Contains(key);
}
