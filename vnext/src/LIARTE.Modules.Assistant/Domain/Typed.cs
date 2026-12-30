using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using LIARTE.Core;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Iguala os sinais do que foi digitado ou colado, para "U$", "E.U.A." e "2914-11-00" valerem o mesmo que "US$", "EUA" e "2914.11.00".</summary>
internal static partial class Typed
{
    /// <returns>O mesmo texto, com uma só forma para cada sinal. Repetir a limpeza não muda o resultado.</returns>
    public static string Clean(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = Quiet(Spaces().Replace(Characters(text), " ").Trim());
        text = Edges().Replace(text, "");
        text = Loose().Replace(Elided().Replace(text, "'"), "");
        text = Is().Replace(text, "é");
        text = Seems().Replace(text, "está");
        text = Dollar().Replace(text, "US$$");
        text = DollarPerWeight().Replace(text, "usd/kg");
        text = DollarBeforeNumber().Replace(text, "$$");
        text = PerKilo().Replace(text, "$1/kg");
        text = Ncm().Replace(text, "$1.$2$3.$4");
        text = NumberSign().Replace(text, "");
        text = Added().Replace(text, "$1 e ");
        text = Listed().Replace(text, "$1$2, ");
        text = AndOr().Replace(text, "e");
        text = Dotted().Replace(text, match => match.Value.Replace(".", "", StringComparison.Ordinal));
        text = SpacedInitials().Replace(text, "$1$2");
        text = Saint().Replace(text, match => match.Groups[1].Value.StartsWith('p') || match.Groups[1].Value.StartsWith('P') ? "São " : "Santa ");
        text = Holy().Replace(text, "Espírito ");
        text = Mines().Replace(text, "Minas ");
        text = Grande().Replace(text, "Rio Grande ");
        text = Union().Replace(text, "União Europeia");
        text = Kingdom().Replace(text, "Reino Unido");
        text = Possessive().Replace(text, "");
        text = Half().Replace(text, match => match.Value[0] == '1' ? "primeira " : "segunda ");
        text = Normal().Replace(text, "n ");
        return Prefix().Replace(text, "$1$2");
    }

    /// <summary>Um texto colado de PDF ou do macOS traz o acento separado da letra, traços longos e espaços invisíveis.</summary>
    private static string Characters(string text)
    {
        // Um par substituto quebrado não tem forma normal, mas também não é acento.
        try
        {
            text = text.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
        }

        var builder = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            switch (character)
            {
                case '\u200d':
                    // Une as partes de uma figurinha.
                    builder.Append(character);
                    break;
                case '°':
                    builder.Append('º');
                    break;
                case '×':
                    builder.Append(" x ");
                    break;
                case '−':
                case var _ when CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.DashPunctuation:
                    builder.Append('-');
                    break;
                case '≠':
                    builder.Append(" sem ");
                    break;
                case '‘' or '’':
                    builder.Append('\'');
                    break;
                default:
                    if (char.IsWhiteSpace(character))
                    {
                        builder.Append(' ');
                    }
                    else if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.Format)
                    {
                        builder.Append(character);
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    /// <summary>Quem escreve com o Caps Lock ligado diz o mesmo. Só a sigla de um estado continua em maiúsculas.</summary>
    private static string Quiet(string text)
    {
        if (text.Any(char.IsLower) || !Shouted().IsMatch(text))
        {
            return text;
        }

        return Letters().Replace(text, match => match.Length == 2 && match.Value != "RS" && SourceLabels.IsStateCode(match.Value) && !Words.Neutral.Contains(SearchText.Key(match.Value)) ? match.Value : match.Value.ToLowerInvariant());
    }

    /// <summary>Mais de uma palavra, e uma delas é maior que uma sigla.</summary>
    [GeneratedRegex(@"\p{L}{4,}.*\s.*\p{L}|\p{L}.*\s.*\p{L}{4,}")]
    private static partial Regex Shouted();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Letters();

    [GeneratedRegex(@" {2,}")]
    private static partial Regex Spaces();

    /// <summary>O que sobra nas pontas de uma linha copiada.</summary>
    [GeneratedRegex(@"^[\s.…•·>*-]+(?=[\p{L}\p{N}])|(?<=[\p{L}\p{N}?!.])\s*[-;:,/~\s]+$")]
    private static partial Regex Edges();

    /// <summary>"O que e NCM" e "o que è NCM".</summary>
    [GeneratedRegex(@"(?<=\b(?:o|a)\s+q(?:ue)?\s)e(?=\s+(?!quant|quando\b|onde\b|como\b|quem\b|qual|que\b|por\s)\p{L})|(?<![\p{L}\p{N}])[èêÈÊ](?![\p{L}\p{N}])", RegexOptions.IgnoreCase)]
    private static partial Regex Is();

    [GeneratedRegex(@"\best[àâ]\b", RegexOptions.IgnoreCase)]
    private static partial Regex Seems();

    /// <summary>O acento que saiu solto do teclado: "importac~ao", "so´".</summary>
    [GeneratedRegex(@"(?<=\p{L})[~´`^¨]|[~´`^¨](?=\p{L})")]
    private static partial Regex Loose();

    /// <summary>"Costa d´Ivoire".</summary>
    [GeneratedRegex(@"(?<=\bd)[´`](?=\p{L})", RegexOptions.IgnoreCase)]
    private static partial Regex Elided();

    /// <summary>"U$", "U $" e "US $".</summary>
    [GeneratedRegex(@"\bUS?\s?\$", RegexOptions.IgnoreCase)]
    private static partial Regex Dollar();

    /// <summary>"US$/kg" e "$ por quilo" são preço, não peso. O preço é sempre por quilo, mesmo pedido por tonelada.</summary>
    [GeneratedRegex(@"(?:(?<!R\s?)(?:\bUS)?\$|\busd)\s*(?:/|\bpor\b|\bp/)\s*(?:kgs?|kilos?|quilos?|tons?|toneladas?|t)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DollarPerWeight();

    [GeneratedRegex(@"\bUS\$\s*(?=\d)", RegexOptions.IgnoreCase)]
    private static partial Regex DollarBeforeNumber();

    /// <summary>"CIF / kg" e "FOB-kg".</summary>
    [GeneratedRegex(@"\b(cif|fob|pre[cç]o|valor|d[oó]lar|usd)\s*[/-]\s*(?:kgs?|kilos?|quilos?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PerKilo();

    /// <summary>"2914-11-00" e "2914 11 00"; "2025-01-15" é uma data.</summary>
    [GeneratedRegex(@"(?<![\d.,/-])(?!20[0-3]\d)(\d{4})(?:[.\s-](\d{2})[.\s-]|[.-](\d{2}))(\d{2})(?![\d/-]|[.,]\d)")]
    private static partial Regex Ncm();

    [GeneratedRegex(@"\bn\.?\s?º\.?\s?(?=\d)", RegexOptions.IgnoreCase)]
    private static partial Regex NumberSign();

    /// <summary>"Valor + peso" pede os dois números.</summary>
    [GeneratedRegex(@"\b(valor|peso|pre[cç]o|cif|fob|volume|quantidade|kg)\s*[&+]\s*(?=(?:o\s+|a\s+)?(?:valor|peso|pre[cç]o|cif|fob|volume|quantidade|kg)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Added();

    /// <summary>"Valor peso e preço" é uma lista sem a vírgula. "Valor frete" pode ser o valor do frete.</summary>
    [GeneratedRegex(@"\b(?:(valor|peso|pre[cç]o|volume|quantidade)\s+(?=(?:o\s+|a\s+)?(?:valor|peso|pre[cç]o|volume|quantidade)\b)|(peso|pre[cç]o|frete|seguro)\s+(?=(?:o\s+)?(?:frete|seguro|pre[cç]o)\b))", RegexOptions.IgnoreCase)]
    private static partial Regex Listed();

    [GeneratedRegex(@"\be\s?/\s?ou\b", RegexOptions.IgnoreCase)]
    private static partial Regex AndOr();

    /// <summary>"E.U.A.", "C.I.F." e "M.E.K".</summary>
    [GeneratedRegex(@"(?<![\p{L}\p{N}.])\p{L}(?:\.\p{L}){1,4}(?![\p{L}\p{N}])\.?")]
    private static partial Regex Dotted();

    /// <summary>"R. J."</summary>
    [GeneratedRegex(@"(?<![\p{L}.])(\p{Lu})\.\s(\p{Lu})\.(?!\p{L})")]
    private static partial Regex SpacedInitials();

    [GeneratedRegex(@"\bs(?:ta|to)?\.?\s?(?=(paulo|catarina)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Saint();

    [GeneratedRegex(@"\besp?\.\s?(?=santo\b)|\be\.\s?(?=santo\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Holy();

    [GeneratedRegex(@"\bm\.\s?(?=gerais\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Mines();

    [GeneratedRegex(@"\br(?:io)?\.?\s?g(?:de)?\.?\s+(?=do\s+(?:sul|norte)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Grande();

    /// <summary>"Acetona da UE". Sozinho, "ué" é espanto, e "o que é UE?" pede a explicação.</summary>
    [GeneratedRegex(@"(?<!\bque\s+(?:é|e)\s+a\s+)(?<=\b(?:da|na|pela|sem\s+a|com\s+a|menos\s+a|exceto\s+a|e\s+a)\s+)ue\b", RegexOptions.IgnoreCase)]
    private static partial Regex Union();

    [GeneratedRegex(@"\buk\b", RegexOptions.IgnoreCase)]
    private static partial Regex Kingdom();

    /// <summary>"Kg's" e "NCM's".</summary>
    [GeneratedRegex(@"(?<=\b(?:kg|ton|ncm|uf|cif|fob))'s\b", RegexOptions.IgnoreCase)]
    private static partial Regex Possessive();

    /// <summary>"1ª metade de 2025".</summary>
    [GeneratedRegex(@"\b[12]\s?[ªa]\s+(?=metade\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Half();

    /// <summary>"N-butanol" é o butanol.</summary>
    [GeneratedRegex(@"(?<![\p{L}\p{N}-])n-(?=(?:but|prop|pent|hex|hept|oct)an)", RegexOptions.IgnoreCase)]
    private static partial Regex Normal();

    /// <summary>"Iso-butanol" e "di-etanolamina" também se escrevem sem o hífen.</summary>
    [GeneratedRegex(@"\b(?:(iso)[\s-](?=(?:but|prop|oct|pent|hex)\p{L}{3,})|(di|tri)-(?=\p{L}{5,}))", RegexOptions.IgnoreCase)]
    private static partial Regex Prefix();
}
