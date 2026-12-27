using System.Text;
using System.Text.RegularExpressions;

namespace LIARTE.Modules.Imports.Domain;

/// <summary>Normalização dos rótulos publicados, preservando o texto original na base.</summary>
public static partial class SourceLabels
{
    private const int MaximumLength = 32_767;

    private static readonly Dictionary<string, string> States = new(StringComparer.Ordinal)
    {
        ["ACRE"] = "AC",
        ["ALAGOAS"] = "AL",
        ["AMAPA"] = "AP",
        ["AMAZONAS"] = "AM",
        ["BAHIA"] = "BA",
        ["CEARA"] = "CE",
        ["DISTRITO FEDERAL"] = "DF",
        ["ESPIRITO SANTO"] = "ES",
        ["GOIAS"] = "GO",
        ["MARANHAO"] = "MA",
        ["MATO GROSSO"] = "MT",
        ["MATO GROSSO DO SUL"] = "MS",
        ["MINAS GERAIS"] = "MG",
        ["PARA"] = "PA",
        ["PARAIBA"] = "PB",
        ["PARANA"] = "PR",
        ["PERNAMBUCO"] = "PE",
        ["PIAUI"] = "PI",
        ["RIO DE JANEIRO"] = "RJ",
        ["RIO GRANDE DO NORTE"] = "RN",
        ["RIO GRANDE DO SUL"] = "RS",
        ["RONDONIA"] = "RO",
        ["RORAIMA"] = "RR",
        ["SANTA CATARINA"] = "SC",
        ["SAO PAULO"] = "SP",
        ["SERGIPE"] = "SE",
        ["TOCANTINS"] = "TO",
    };

    private static readonly HashSet<string> StateCodes = [.. States.Values, "ND", "EX"];
    private static readonly HashSet<string> NotDeclared = ["NAO DECLARADA", "NAO DECLARADO", "NAO IDENTIFICADA", "NAO IDENTIFICADO", "ND", "99"];

    /// <summary>Nome da UF, sem acentos e em maiúsculas, e sua sigla.</summary>
    public static IReadOnlyDictionary<string, string> StateNames => States;

    public static bool IsStateCode(string value) => StateCodes.Contains(value);

    public static string Clean(string? value)
    {
        if (value is null)
        {
            return "";
        }

        var text = Whitespace().Replace(IllegalCharacters().Replace(value.Trim(), ""), " ").Trim();
        return text.Length <= MaximumLength ? text : text[..MaximumLength];
    }

    public static string State(string value)
    {
        var label = Clean(value);
        if (label.Length == 2 && label.All(char.IsAsciiLetter) && StateCodes.Contains(label.ToUpperInvariant()))
        {
            return label.ToUpperInvariant();
        }

        var key = SearchText.Key(label).ToUpperInvariant();
        return States.TryGetValue(key, out var code) ? code
            : NotDeclared.Contains(key) ? "ND"
            : key is "EXTERIOR" or "98" ? "EX"
            : throw new ImportContractException($"UF não reconhecida na resposta da fonte: {label[..Math.Min(80, label.Length)]}.");
    }

    public static string Country(string value)
    {
        var label = Clean(value);
        return SearchText.Key(label) switch
        {
            "holanda" or "paises baixos" or "paises baixos (holanda)" => "Holanda",
            "taiwan" or "taiwan (formosa)" => "Taiwan",
            _ => label,
        };
    }

    public static string Ncm(string? value)
    {
        var digits = Digits(value, "NCM");

        // Somente o zero inicial pode ter se perdido; códigos menores são incompletos.
        digits = digits.Length == 7 ? "0" + digits : digits;
        return digits.Length == 8 ? digits : throw new FormatException("NCM inválido: são esperados oito dígitos.");
    }

    public static string Heading(string? value)
    {
        var digits = Digits(value, "SH4").PadLeft(4, '0');
        return digits.Length == 4 ? digits : throw new FormatException("SH4 inválido: são esperados quatro dígitos.");
    }

    private static string Digits(string? value, string name)
    {
        var text = value?.Trim() ?? "";
        if (WholeNumber().Match(text) is { Success: true } whole)
        {
            return whole.Groups[1].Value;
        }

        if (!FormattedCode().IsMatch(text))
        {
            throw new FormatException($"Código {name} inválido.");
        }

        var digits = new StringBuilder(text.Length);
        foreach (var character in text.Where(char.IsAsciiDigit))
        {
            digits.Append(character);
        }

        return digits.Length > 0 ? digits.ToString() : throw new FormatException($"Código {name} vazio.");
    }

    [GeneratedRegex(@"^([0-9]+)(?:\.0+)?$")]
    private static partial Regex WholeNumber();

    [GeneratedRegex(@"^[0-9.\-/\s]+$")]
    private static partial Regex FormattedCode();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex("[\x00-\x08\x0b\x0c\x0e-\x1f\x7f-\x84\x86-\x9f]")]
    private static partial Regex IllegalCharacters();
}
