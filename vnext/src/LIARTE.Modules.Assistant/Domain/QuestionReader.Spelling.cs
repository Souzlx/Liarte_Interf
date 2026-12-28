using System.Text.RegularExpressions;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Nomes escritos longe demais do certo para corrigir sozinho. A Lia pergunta de volta, em vez de responder sobre um
/// produto que talvez não seja o pedido.
/// </summary>
public sealed partial class QuestionReader
{
    private static readonly string[] Links = ["de", "da", "do", "dos", "das", "na", "no", "em"];

    /// <summary>
    /// A palavra certa, quando só uma é possível: uma letra trocada, a mais ou a menos, ou o mesmo som. O som aproxima
    /// demais as palavras comuns ("incluindo" e "excluindo"), então só vale para nomes e termos do assunto.
    /// </summary>
    internal string? Corrected(string key, IReadOnlyCollection<string>? more = null)
    {
        var stem = Singular(key);
        if (key.Length < 3 || key.Any(letter => !char.IsAsciiLetter(letter)) || Words.Common.Contains(key) || CommonWords.Knows(key) || Chemicals.Others.Contains(key) || Chemicals.Others.Contains(stem)
            || _vocabulary.Contains(key) || _vocabulary.Contains(stem) || _municipalWords.Contains(stem) || _countryWords.Contains(stem))
        {
            return null;
        }

        var near = key.Length < 5 ? null : Only(more is null ? _vocabulary : _vocabulary.Union(more), word => word.Length >= 5 && IsOneEditAway(key, word));
        if (near is not null)
        {
            return near;
        }

        // "Mandaro" e "chegaro" são como se fala "mandaram" e "chegaram"; "diaa" só estica o fim.
        string[] spoken = [key.EndsWith("ro", StringComparison.Ordinal) ? key[..^1] + "am" : "", key[^1] == key[^2] && key[^1] is 'a' or 'e' or 'i' or 'o' or 'u' ? key[..^1] : ""];
        if (Array.Find(spoken, word => word.Length > 2 && (_vocabulary.Contains(word) || Words.Common.Contains(word))) is { } plain)
        {
            return plain;
        }

        var sound = Spelling.Sound(key);
        return Only(_sounds.Keys, word => Math.Abs(word.Length - key.Length) <= 2 && _sounds[word] == sound)
            ?? (key.Length < 7 ? null : Only(_sounds.Keys, word => word.Length >= 7 && IsOneEditAway(sound, _sounds[word])));
    }

    /// <summary>Do assunto ou da base: tem significado aqui e não pode ser só um jeito de falar.</summary>
    private bool IsOwn(string key) => _vocabulary.Contains(key) || _vocabulary.Contains(Singular(key)) || _municipalWords.Contains(Singular(key)) || _countryWords.Contains(Singular(key));

    /// <summary>"Dachina": preposição e nome sem espaço.</summary>
    private (string Link, string Word)? Glued(string key)
    {
        var link = key.Length < 7 || _vocabulary.Contains(key) || _vocabulary.Contains(Singular(key)) || Words.Common.Contains(key) || CommonWords.Knows(key) || Chemicals.Others.Contains(key) || _municipalWords.Contains(Singular(key)) || _countryWords.Contains(Singular(key))
            ? null : Array.Find(Links, item => key.StartsWith(item, StringComparison.Ordinal) && key.Length - item.Length >= 5 && _names.ContainsKey(key[item.Length..]));
        return link is null ? null : (link, key[link.Length..]);
    }

    /// <summary>A palavra, se só uma servir; o plural conta como a mesma.</summary>
    private static string? Only(IEnumerable<string> words, Func<string, bool> fits)
    {
        var near = words.Where(fits).GroupBy(Singular, StringComparer.Ordinal).Take(2).ToArray();
        return near.Length == 1 ? near[0].First() : null;
    }

    private static bool IsOneEditAway(string left, string right) => Math.Abs(left.Length - right.Length) <= 1 && Spelling.Distance(left, right) == 1;

    /// <returns>A mesma frase com o nome mais parecido no lugar, ou vazio se não houver um só, ou se ela não for entendida.</returns>
    public string Respell(string text, string unknown, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(unknown);
        foreach (var said in RawWord().Matches(unknown).Select(match => match.Value))
        {
            if (Nearest(SearchText.Key(said)) is { } name)
            {
                text = Regex.Replace(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(said)}(?![\p{{L}}\p{{N}}])", name);
            }
        }

        return text.Length <= MaximumLength && Read(text, null, today).Question is not null ? text : "";
    }

    /// <summary>
    /// A mesma pergunta sem uma palavra que não muda as importações: "acetona girassol em 2025". Nunca tira um nome que
    /// possa ser um filtro ("importações de girassol") nem uma palavra que mude o pedido.
    /// </summary>
    /// <returns>Vazio quando o que sobra não é uma pergunta completa.</returns>
    public string Without(string text, string unknown, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(unknown);
        var isStrange = false;
        for (var attempt = 0; attempt < 4 && unknown.Length > 0; attempt++)
        {
            var at = text.IndexOf(unknown, StringComparison.OrdinalIgnoreCase);
            string[] keys = Split(unknown);
            if (at < 0 || keys.Any(key => key.Any(char.IsAsciiDigit) || Chemicals.Others.Contains(key) || Chemicals.Others.Contains(Singular(key)) || CommonWords.Goods.Contains(key) || Words.Known.Contains(key)
                || ((CommonWords.Matters(key) || Associations.Knows(key)) && !Associations.IsAside(key))))
            {
                return "";
            }

            isStrange |= !keys.All(CommonWords.Knows);
            var before = Leading().Replace(text[..at], "");
            if (Naming().IsMatch(SearchText.Key(before)))
            {
                return "";
            }

            text = Gaps().Replace($"{before} {text[(at + unknown.Length)..]}", " ").Trim(' ', ',', ';', '-');
            text = LooseComma().Replace(text, "$1");
            var read = Read(text, null, today);
            if (read.Question is { } question)
            {
                // "Quero viajar para a China" sem "viajar" não é uma pergunta sobre importações.
                return question.Selection.Codes.Count > 0 || (!isStrange && Trade().IsMatch(SearchText.Key(text))) ? text : "";
            }

            unknown = read.Unknown;
        }

        return "";
    }

    /// <summary>"Para minha tia" sai inteiro.</summary>
    [GeneratedRegex(@"(?<![\p{L}])(?:(?:para|pra|pro|com|feito|tipo)\s+)?(?:(?:o|a|os|as|um|uma|meu|minha|meus|minhas|seu|sua|nosso|nossa|esse|essa|este|esta)\s+)*$", RegexOptions.IgnoreCase)]
    private static partial Regex Leading();

    /// <summary>Depois destas palavras vem o nome de alguma coisa.</summary>
    [GeneratedRegex(@"\b(de|do|da|dos|das|em|no|na|nos|nas|por|pelo|pela|cada|qual|quais|que|sem|exceto|menos|mais|nao|entre|contra)\s*$")]
    private static partial Regex Naming();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Gaps();

    [GeneratedRegex(@"\s+([,.;:?!])")]
    private static partial Regex LooseComma();

    private string? Nearest(string key)
    {
        if (key.Length < 4 || _names.ContainsKey(key) || Words.Known.Contains(key) || CommonWords.Knows(key) || key.Any(char.IsAsciiDigit))
        {
            return null;
        }

        var sound = Spelling.Sound(key);
        var limit = key.Length >= 10 ? 3 : key.Length >= 6 ? 2 : 1;
        var near = _names.Where(name => name.Key.Length >= 5 && Math.Abs(name.Key.Length - key.Length) <= limit + 1)
            .Select(name => (name.Value, Distance: Math.Min(Spelling.Distance(key, name.Key), 1 + Spelling.Distance(sound, Spelling.Sound(name.Key))))).Where(item => item.Distance <= limit).OrderBy(item => item.Distance).Take(2).ToArray();
        return near.Length == 1 || (near.Length == 2 && near[0].Distance < near[1].Distance) ? near[0].Value : null;
    }

    /// <summary>Cada palavra dos nomes da base, sem acentos, e como ela se escreve.</summary>
    private static Dictionary<string, string> Spelled(IEnumerable<string> names) =>
        names.SelectMany(name => RawWord().Matches(name).Select(match => match.Value)).Select(word => (Key: SearchText.Key(word), Word: word.ToLowerInvariant() == word || word.All(char.IsUpper) ? word.ToLowerInvariant() : word))
            .Where(word => word.Key.Length >= 5 && !Words.Known.Contains(word.Key)).DistinctBy(word => word.Key).ToDictionary(word => word.Key, word => word.Word, StringComparer.Ordinal);
}
