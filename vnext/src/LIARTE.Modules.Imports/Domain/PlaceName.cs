using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LIARTE.Modules.Imports.Domain;

/// <summary>
/// Nome de leitura de um porto, aeroporto ou unidade da alfândega. A fonte publica "0817800 - PORTO DE SANTOS"; a tela
/// mostra "Porto de Santos". O nome publicado continua sendo a chave dos filtros e aparece na dica.
/// </summary>
public static partial class PlaceName
{
    private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly ConcurrentDictionary<string, string> Known = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Small = new(["de", "do", "da", "dos", "das", "e"], StringComparer.Ordinal);

    /// <summary>Palavras que a fonte publica sem acento ou abreviadas.</summary>
    private static readonly Dictionary<string, string> Spelled = new(StringComparer.Ordinal)
    {
        ["aerop."] = "Aeroporto",
        ["intern."] = "Internacional",
        ["internac."] = "Internacional",
        ["dep."] = "Deputado",
        ["sao"] = "São",
        ["belem"] = "Belém",
        ["brasilia"] = "Brasília",
        ["pecem"] = "Pecém",
        ["maceio"] = "Maceió",
        ["niteroi"] = "Niterói",
        ["iguacu"] = "Iguaçu",
        ["itaguai"] = "Itaguaí",
        ["vitoria"] = "Vitória",
        ["jose"] = "José",
        ["sebastiao"] = "Sebastião",
        ["paranagua"] = "Paranaguá",
        ["florianopolis"] = "Florianópolis",
        ["dionisio"] = "Dionísio",
        ["itajai"] = "Itajaí",
        ["jaguarao"] = "Jaguarão",
        ["bage"] = "Bagé",
        ["chui"] = "Chuí",
        ["luis"] = "Luís",
        ["guaira"] = "Guaíra",
        ["corumba"] = "Corumbá",
        ["pora"] = "Porã",
        ["joao"] = "João",
        ["macapa"] = "Macapá",
        ["cuiaba"] = "Cuiabá",
        ["goiania"] = "Goiânia",
        ["anapolis"] = "Anápolis",
        ["uberlandia"] = "Uberlândia",
        ["ribeirao"] = "Ribeirão",
        ["santarem"] = "Santarém",
        ["caceres"] = "Cáceres",
        ["ilheus"] = "Ilhéus",
        ["macae"] = "Macaé",
        ["quarai"] = "Quaraí",
        ["epitaciolandia"] = "Epitaciolândia",
        ["oiapoque"] = "Oiapoque",
        ["taubate"] = "Taubaté",
        ["marilia"] = "Marília",
        ["aracatuba"] = "Araçatuba",
        ["maringa"] = "Maringá",
        ["londrina"] = "Londrina",
        ["aracaju"] = "Aracaju",
        ["capao"] = "Capão",
        ["mauá"] = "Mauá",
        ["maua"] = "Mauá",
        ["divisao"] = "Divisão",
        ["nao"] = "Não",
        ["informacao"] = "Informação",
        ["regiao"] = "Região",
    };

    /// <summary>Código publicado na frente do nome; vazio quando não há, como nos municípios.</summary>
    public static string Code(string published) => Prefix().Match(published) is { Success: true } match ? match.Groups[1].Value : "";

    public static string Of(string published) => Known.GetOrAdd(published, Read);

    /// <summary>Dois locais de uma mesma lista podem ter o mesmo nome de leitura; nesse caso o código os separa.</summary>
    public static IReadOnlyDictionary<string, string> Of(IEnumerable<string> published) =>
        published.Distinct(StringComparer.Ordinal).GroupBy(Of, StringComparer.Ordinal)
            .SelectMany(group => group.Select(place => (place, Name: group.Skip(1).Any() && Code(place).Length > 0 ? $"{group.Key} ({Code(place)})" : group.Key)))
            .ToDictionary(item => item.place, item => item.Name, StringComparer.Ordinal);

    private static string Read(string published)
    {
        if (Code(published).Length == 0)
        {
            return published;
        }

        var name = Prefix().Replace(published, "").Trim();
        var unit = Unit().Match(name);
        name = Title(unit.Success ? name[unit.Length..] : name).Replace("Aeroporto Internacional", "Aeroporto", StringComparison.Ordinal);
        name = name == "Aeroporto de São Paulo/Guarulhos" ? "Aeroporto de Guarulhos" : name;
        var isNamed = name.StartsWith("Aeroporto", StringComparison.Ordinal) || (name.StartsWith("Porto ", StringComparison.Ordinal) && !name.StartsWith("Porto Alegre", StringComparison.Ordinal));
        return !unit.Success || isNamed ? name : $"{(unit.Value.StartsWith("ALF", StringComparison.Ordinal) ? "Alfândega" : "Inspetoria")} de {name}";
    }

    private static string Title(string text) => Word().Replace(text, match =>
    {
        var word = match.Value.ToLower(Brazil);
        return Spelled.TryGetValue(word, out var known) ? known
            : Small.Contains(word) && match.Index > 0 ? word
            : match.Value.Length == 2 && IsState(text, match.Index) ? match.Value
            : char.ToUpper(word[0], Brazil) + word[1..];
    });

    /// <summary>A sigla do estado vem entre parênteses ou depois de um traço.</summary>
    private static bool IsState(string text, int index) => index > 0 && (text[index - 1] == '(' || (index > 1 && text[index - 2] == '-'));

    [GeneratedRegex("^([0-9]{7}) - ")]
    private static partial Regex Prefix();

    [GeneratedRegex(@"^(ALF|IRF)( - |/| )")]
    private static partial Regex Unit();

    [GeneratedRegex(@"\p{L}+\.?")]
    private static partial Regex Word();
}
