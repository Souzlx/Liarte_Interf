using System.Text.RegularExpressions;

namespace LIARTE.Modules.Assistant.Domain;

/// <param name="Topic">Identificador do assunto, para os testes.</param>
/// <param name="Message">Resposta pronta.</param>
/// <param name="Screen">Tela em que a pessoa faz o que perguntou; nenhuma quando não há.</param>
public sealed record Help(string Topic, string Message, AssistantCommand Screen)
{
    /// <summary>"O que tem no estoque?" quer uma explicação; "como abro o estoque?" é atendido abrindo.</summary>
    public bool Explains { get; init; }

    /// <summary>Pergunta como, onde ou por quê, ou só pode ser sobre o aplicativo. Sem isso, um número que a leitura de perguntas encontre vem primeiro.</summary>
    public bool IsClear { get; init; }

    /// <summary>A frase disse mais de uma ideia do assunto, então dificilmente é outra coisa.</summary>
    public bool IsSpecific { get; init; }
}

/// <summary>
/// Responde dúvidas sobre o uso do aplicativo com textos escritos e conferidos: "como exporto?", "onde ficam as cópias?".
/// Cada palavra é reduzida a uma ideia, e cada assunto diz quais ideias precisam aparecer juntas.
/// </summary>
public static partial class UsageHelp
{
    private const int LongestPhrase = 5;

    /// <summary>"~" numa regra: a frase pergunta como fazer. "Quais são as origens" não vale; "como vejo as origens" vale. "?" exige também que a leitura de perguntas tenha desistido.</summary>
    private static readonly string[] Doing = ["como", "onde", "pode", "erro"];

    /// <summary>Ideias que mostram uma dúvida; sozinhas não dizem qual.</summary>
    private static readonly HashSet<string> Asking = Set("como onde pode oque porque nao erro sumiu existe quando qual quantos ajuda quero");

    /// <summary>Quem mexe na tela: "onde mudo?". "Como foi a acetona em 2025?" não mexe em nada.</summary>
    private static readonly string[] Handling = ["mudar", "colocar", "filtro", "limpar", "onde", "nao", "lista", "acompanhar", "tela", "falar"];
    private static readonly string[] Program = ["aplicativo", "menu", "interface", "atalho", "tema"];
    private static readonly string[] Explaining = ["oque", "existe", "porque"];

    private static readonly Dictionary<string, string> Ideas = Read(IdeaTable);
    private static readonly HashSet<string> Fillers = Set(FillerTable);
    private static readonly (string Idea, string Word, string Sound)[] Spoken =
        [.. Ideas.Where(pair => pair.Key.Length >= 5 && !pair.Key.Contains(' ', StringComparison.Ordinal)).Select(pair => (pair.Value, pair.Key, Spelling.Sound(pair.Key)))];

    private static readonly Entry[] Entries = Write();
    private static readonly Rule[] Rules = [.. Entries.SelectMany((entry, order) => entry.Rules.Select(rule => new Rule(entry, order, rule)))];

    /// <summary>Todos os assuntos, para os testes conferirem cada texto.</summary>
    public static IReadOnlyList<Help> All { get; } = [.. Entries.Select(Answer)];

    /// <summary>Ideias citadas numa regra e sem nenhuma palavra que as diga: a regra nunca valeria.</summary>
    public static IReadOnlyList<string> UnreachableIdeas => [.. Rules.SelectMany(rule => rule.Ideas).Where(idea => !Ideas.ContainsValue(idea)).Distinct(StringComparer.Ordinal)];

    /// <summary>Uma dúvida sobre o aplicativo que nenhum assunto explica: melhor dizer isso do que falar de importações.</summary>
    public const string NotCovered = "Isso eu ainda não sei explicar. Conheço bem filtros, gráficos, exportação, consultas salvas, atualização dos dados, cópias, aparência e a tela de Estoque.";

    /// <summary>"Como o aplicativo faz tal coisa?", mesmo sem saber responder.</summary>
    public static bool Mentions(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var words = Words(text);
        var ideas = Enumerable.Range(0, words.Count).Select(index => IdeaAt(words, index).Idea).ToHashSet(StringComparer.Ordinal);
        return ideas.Overlaps(Program) && (ideas.Overlaps(Doing) || ideas.Overlaps(Explaining));
    }

    /// <param name="text">O que foi escrito.</param>
    /// <param name="isLoose">
    /// Aceita palavras desconhecidas. Só vale depois que a leitura de perguntas desistiu, para uma dúvida de uso nunca
    /// tomar o lugar de um número.
    /// </param>
    /// <param name="isDoubt">
    /// A frase conta como pergunta mesmo sem dizer "como" ou "onde". Também só depois da leitura de perguntas. O sinal
    /// de interrogação não é usado: muita gente não escreve, e a resposta precisa ser a mesma.
    /// </param>
    /// <returns>Nulo quando o texto não é uma dúvida conhecida.</returns>
    public static Help? Read(string text, bool isLoose = false, bool isDoubt = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        var words = Words(text);
        HashSet<string> ideas = new(StringComparer.Ordinal);
        var (unknown, isClear, has) = (0, false, false);
        for (var index = 0; index < words.Count;)
        {
            var (length, idea) = IdeaAt(words, index);
            if (isLoose && length == 0 && IsPeriod(words[index]))
            {
                (length, idea) = (1, "periodo");
            }

            if (idea.Length > 0)
            {
                ideas.Add(idea);

                // "De onde veio mais?" quer a origem, não um lugar da tela.
                has |= idea == "existe";
                isClear |= ((Doing.Contains(idea) && !IsRequest(words, index + length)) || (idea != "existe" && Explaining.Contains(idea)) || idea == "baixar") && (idea != "onde" || index == 0 || words[index - 1] != "de");
            }
            else if (length == 0)
            {
                unknown++;
            }

            index += Math.Max(1, length);
        }

        // "Tem modo escuro?" é uma dúvida; "qual produto tem o menor preço?" pede um número.
        isClear |= has && !ideas.Contains("qual") && !ideas.Contains("quantos");
        if (ideas.Count == 0 || (unknown > 0 && !isLoose))
        {
            return null;
        }

        var asks = ideas.Overlaps(Asking) || (unknown == 0 && (isLoose || isDoubt));

        // "Quanto entrou de navio?" pede um número, mesmo com uma palavra que também é do aplicativo.
        var counts = ideas.Contains("quantos") && !ideas.Overlaps(Doing) && !ideas.Overlaps(Explaining);
        if (counts && unknown > 0)
        {
            return null;
        }

        var best = Rules.Where(rule => rule.Fits(ideas) && (!counts || rule.Ideas.Contains("quantos")) && (!rule.NeedsLoose || (isLoose && !ideas.Contains("qual") && !ideas.Contains("quantos") && ideas.Overlaps(Handling))) && (asks || rule.StandsAlone) && (unknown == 0 || rule.IsUnmistakable || (asks && rule.Ideas.Any(idea => !Asking.Contains(idea) && !Program.Contains(idea)))))
            .OrderByDescending(rule => rule.Weight).ThenBy(rule => rule.Order).FirstOrDefault();
        return best is null ? null : Answer(best.Entry) with { Explains = ideas.Overlaps(Explaining), IsSpecific = best.Subjects >= 2, IsClear = isClear || best.StandsAlone };
    }

    /// <summary>"Consegue me dizer o valor?" é um pedido educado, não uma dúvida sobre o que dá para fazer.</summary>
    private static bool IsRequest(List<string> words, int next) => next + 1 < words.Count && words[next] is "me" or "nos"
        && words[next + 1] is "dizer" or "falar" or "informar" or "mostrar" or "passar" or "responder" or "contar" or "trazer" or "dar" or "listar" or "calcular";

    private static Help Answer(Entry entry) => new(entry.Topic, entry.Message, entry.Screen);

    private static List<string> Words(string text)
    {
        List<string> words = [];
        foreach (Match match in Word().Matches(text))
        {
            var key = Shorthand.Unstretched(SearchText.Key(match.Value));
            if (Shorthand.Word(key) is { } written)
            {
                words.AddRange(written.Select(SearchText.Key));
            }
            else
            {
                words.Add(key);
            }
        }

        return words;
    }

    /// <summary>"Como te uso, Lia?" chama por ela; "a Lia aprende?" fala dela.</summary>
    private static readonly HashSet<string> Pointers = Set("a o ao da do na no pra para com de e");

    /// <returns>Quantas palavras foram lidas e a ideia; ideia vazia quando a palavra só acompanha, e nenhuma palavra quando é desconhecida.</returns>
    private static (int Length, string Idea) IdeaAt(List<string> words, int start)
    {
        var word = words[start];
        if (SpokenName.Is(word) && (start == 0 || !Pointers.Contains(words[start - 1])))
        {
            return (1, "");
        }

        for (var length = Math.Min(LongestPhrase, words.Count - start); length > 0; length--)
        {
            if (Ideas.TryGetValue(length == 1 ? words[start] : string.Join(' ', words.Skip(start).Take(length)), out var idea))
            {
                return (length, idea);
            }
        }

        return Fillers.Contains(word) || CommonWords.Accompanies(word, start == 0 ? "" : words[start - 1]) ? (1, "") : Guess(word) is { Length: > 0 } guessed ? (1, guessed) : (0, "");
    }

    /// <summary>"Ezportar" e "configurassao". Uma palavra certa de outro assunto, como "importar", não é corrigida.</summary>
    private static string Guess(string word)
    {
        if (word.Length < 5 || TradeTerms.All.ContainsKey(word) || Domain.Words.Known.Contains(word) || Domain.Words.Common.Contains(word))
        {
            return "";
        }

        // Uma palavra comum só vale pelo plural ou pelo singular: "pessoa" é "pessoas", mas "aperta" não é "alerta".
        if (CommonWords.Knows(word))
        {
            return Array.Find(Spoken, item => item.Word == word + "s" || word == item.Word + "s").Idea ?? "";
        }

        var sound = Spelling.Sound(word);
        string[] same = [.. Spoken.Where(item => item.Sound == sound).Select(item => item.Idea).Distinct(StringComparer.Ordinal).Take(2)];
        if (same.Length == 0 && word.Length > 5)
        {
            same = [.. Spoken.Where(item => Math.Abs(item.Word.Length - word.Length) <= 1 && item.Word[0] == word[0] && Spelling.Distance(item.Word, word) == 1).Select(item => item.Idea).Distinct(StringComparer.Ordinal).Take(2)];
        }

        return same.Length == 1 ? same[0] : "";
    }

    /// <summary>"Como vejo só 2025?" e "não tem outubro".</summary>
    private static bool IsPeriod(string word) => Domain.Words.Months.ContainsKey(word) || (word.Length == 4 && word.StartsWith("20", StringComparison.Ordinal) && word.All(char.IsAsciiDigit));

    private static HashSet<string> Set(string words) => [.. words.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>Cada linha tem uma ideia e as palavras que a dizem; vírgulas separam as expressões.</summary>
    private static Dictionary<string, string> Read(string table) => table.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.Split(':')).SelectMany(parts => parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries).SelectMany((group, index) =>
            index == 0 ? group.Split(' ', StringSplitOptions.RemoveEmptyEntries) : [group.Trim()]).Select(said => (said, idea: parts[0].Trim())))
        .ToDictionary(pair => pair.said, pair => pair.idea, StringComparer.Ordinal);

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    /// <param name="Topic">Identificador.</param>
    /// <param name="Screen">Tela oferecida abaixo da resposta.</param>
    /// <param name="Message">Texto mostrado. Nomes de botões vão entre aspas, e um teste confere se existem.</param>
    /// <param name="Rules">Ideias que precisam aparecer juntas. "!" no fim dispensa a palavra de pergunta; "!!" dispensa também conhecer o resto da frase.</param>
    private sealed record Entry(string Topic, AssistantCommand Screen, string Message, params string[] Rules);

    /// <summary>Um dos jeitos de chegar a um assunto. Vence o mais específico; no empate, o que vem antes na lista.</summary>
    private sealed class Rule
    {
        public Rule(Entry entry, int order, string text)
        {
            (Entry, Order) = (entry, order);
            StandsAlone = text.EndsWith('!');
            IsUnmistakable = text.EndsWith("!!", StringComparison.Ordinal);
            NeedsLoose = text.StartsWith('?');
            NeedsDoing = text.TrimStart('?').StartsWith('~');
            Ideas = Set(text.Trim('!', '~', '?'));
            Subjects = Ideas.Count(idea => !Asking.Contains(idea));
            Weight = (Subjects * 2) + (Ideas.Count - Subjects);
        }

        public bool Fits(HashSet<string> said) => Ideas.IsSubsetOf(said) && (!NeedsDoing || said.Overlaps(Doing));

        public Entry Entry { get; }
        public int Order { get; }
        public HashSet<string> Ideas { get; }
        public bool NeedsLoose { get; }
        public bool NeedsDoing { get; }
        public bool StandsAlone { get; }
        public bool IsUnmistakable { get; }
        public int Subjects { get; }
        public int Weight { get; }
    }
}
