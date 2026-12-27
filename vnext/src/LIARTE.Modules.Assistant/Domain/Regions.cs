using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Regiões do mundo e do Brasil. Os continentes seguem a divisão das tabelas oficiais de comércio exterior,
/// em que o Oriente Médio não faz parte da Ásia; por isso não se sobrepõem e podem ser comparados.
/// </summary>
internal static class Regions
{
    public const string Elsewhere = "Outras origens";
    public const string NoRegion = "Sem região";
    private const string SouthAmerica = "América do Sul";
    private const string NorthAmerica = "América do Norte";
    private const string CentralAmerica = "América Central e Caribe";
    private const string Europe = "Europa";
    private const string Asia = "Ásia sem Oriente Médio";
    private const string MiddleEast = "Oriente Médio";
    private const string Africa = "África";
    private const string Oceania = "Oceania";

    /// <summary>Nomes como a fonte os escreve, em qualquer ordem: "República Tcheca" e "Tcheca, República".</summary>
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, string> Continents = Index(
        (SouthAmerica, "Argentina; Bolívia; Bolívia, Estado Plurinacional da; Chile; Colômbia; Equador; Falkland; Malvinas; Guiana; Guiana Francesa; Paraguai; Peru; Suriname; Uruguai; Venezuela; Brasil"),
        (NorthAmerica, "Estados Unidos; Canadá; México; Bermudas; Groenlândia; São Pedro e Miquelão; São Pedro e Miquelon"),
        (CentralAmerica, "Anguilla; Antígua e Barbuda; Antilhas Holandesas; Aruba; Bahamas; Barbados; Belize; Bonaire; Bonaire, Saint Eustatius e Saba; Cayman; Costa Rica; Cuba; Curaçao; Dominica; El Salvador; Granada; Guadalupe; Guatemala; Haiti; Honduras; Jamaica; Martinica; Montserrat; Nicarágua; Panamá; Porto Rico; República Dominicana; Santa Lúcia; São Bartolomeu; São Cristóvão e Névis; São Cristóvão e Neves; Saint Kitts e Nevis; São Martinho; São Vicente e Granadinas; Trinidad e Tobago; Zona do Canal do Panamá; Turcas e Caicos; Virgens; Virgens Americanas; Virgens Britânicas"),
        (Europe, "Aland; Albânia; Alemanha; Andorra; Áustria; Belarus; Bielorrússia; Bélgica; Bósnia-Herzegovina; Bulgária; Chipre; Croácia; Dinamarca; Eslováquia; Eslovênia; Espanha; Estônia; Feroe; Faroe; Canal; Finlândia; França; Gibraltar; Grécia; Guernsey; Holanda; Países Baixos; Hungria; Inglaterra; Irlanda; Islândia; Itália; Jersey; Kosovo; Letônia; Liechtenstein; Lituânia; Luxemburgo; Macedônia; Macedônia do Norte; Malta; Ilha de Man; Moldávia; Moldova; Mônaco; Montenegro; Noruega; Polônia; Portugal; Reino Unido; Romênia; Rússia; Federação da Rússia; San Marino; Sérvia; Suécia; Suíça; Svalbard e Jan Mayen; Tcheca; Tchéquia; Turquia; Ucrânia; Vaticano"),
        (Asia, "Afeganistão; Armênia; Azerbaijão; Azerbaidjão; Bangladesh; Brunei; Butão; Camboja; Cazaquistão; China; Cingapura; Singapura; Coreia do Norte; Coreia do Sul; Filipinas; Geórgia; Hong Kong; Índia; Indonésia; Japão; Laos; Macau; Malásia; Maldivas; Mianmar; Myanmar; Mongólia; Nepal; Paquistão; Quirguistão; Quirguiz; Sri Lanka; Tadjiquistão; Tailândia; Taiwan; Timor Leste; Turcomenistão; Uzbequistão; Vietnã"),
        (MiddleEast, "Arábia Saudita; Bahrein; Barein; Catar; Coveite; Kuweit; Kuwait; Emirados Árabes Unidos; Iêmen; Irã; Iraque; Israel; Jordânia; Líbano; Omã; Palestina; Síria"),
        (Africa, "África do Sul; Angola; Argélia; Benin; Botsuana; Burkina Faso; Burundi; Cabo Verde; Camarões; Chade; Comores; Congo; Congo, República Democrática; Costa do Marfim; Djibuti; Egito; Eritreia; Essuatíni; Eswatini; Suazilândia; Etiópia; Gabão; Gâmbia; Gana; Guiné; Guiné Equatorial; Guiné-Bissau; Lesoto; Libéria; Líbia; Madagascar; Malavi; Mali; Marrocos; Maurício; Mauritânia; Mayotte; Moçambique; Namíbia; Níger; Nigéria; Quênia; República Centro-Africana; Reunião; Ruanda; Saara Ocidental; Santa Helena; São Tomé e Príncipe; Senegal; Serra Leoa; Seicheles; Seychelles; Território Britânico do Oceano Índico; Somália; Sudão; Sudão do Sul; Tanzânia; Togo; Tunísia; Uganda; Zâmbia; Zimbábue"),
        (Oceania, "Austrália; Ilhas Cook; Ilha Christmas; Ilhas Cocos; Ilhas do Pacífico; Ilhas Johnston; Ilhas Midway; Ilha Wake; Fiji; Guam; Kiribati; Marianas do Norte; Marshall; Micronésia; Nauru; Niue; Norfolk; Nova Caledônia; Nova Zelândia; Palau; Papua Nova Guiné; Pitcairn; Polinésia Francesa; Salomão; Samoa; Samoa Americana; Tonga; Toquelau; Tuvalu; Vanuatu; Wallis e Futuna"),
        (Elsewhere, "Não Declarados; Não Declarado; Não Informado; Provisão de Navios e Aeronaves; Bancos Centrais; Organizações Internacionais; Antártica; Ilha Bouvet; Terras Austrais Francesas; A Designar"));

    private static readonly HashSet<string> EuropeanUnion = Index(("", "Alemanha; Áustria; Bélgica; Bulgária; Chipre; Croácia; Dinamarca; Eslováquia; Eslovênia; Espanha; Estônia; Finlândia; França; Grécia; Holanda; Países Baixos; Hungria; Irlanda; Itália; Letônia; Lituânia; Luxemburgo; Malta; Polônia; Portugal; Romênia; Suécia; Tcheca; Tchéquia")).Keys.ToHashSet(StringComparer.Ordinal);
    private static readonly HashSet<string> Mercosul = Index(("", "Argentina; Bolívia; Bolívia, Estado Plurinacional da; Paraguai; Uruguai")).Keys.ToHashSet(StringComparer.Ordinal);
    private static readonly HashSet<string> LatinNorth = Index(("", "México")).Keys.ToHashSet(StringComparer.Ordinal);

    private static readonly Dictionary<string, string[]> States = new(StringComparer.Ordinal)
    {
        ["Norte"] = ["AC", "AM", "AP", "PA", "RO", "RR", "TO"],
        ["Nordeste"] = ["AL", "BA", "CE", "MA", "PB", "PE", "PI", "RN", "SE"],
        ["Centro-Oeste"] = ["DF", "GO", "MS", "MT"],
        ["Sudeste"] = ["ES", "MG", "RJ", "SP"],
        ["Sul"] = ["PR", "RS", "SC"],
    };

    /// <summary>Jeitos de dizer cada região, do mais longo para o mais curto.</summary>
    public static readonly (string[] Said, string Name)[] Phrases =
    [
        (["america", "central", "e", "caribe"], CentralAmerica), (["america", "do", "sul"], SouthAmerica), (["america", "do", "norte"], NorthAmerica), (["america", "central"], CentralAmerica),
        (["america", "latina"], "América Latina"), (["uniao", "europeia"], "União Europeia"), (["oriente", "medio"], MiddleEast), (["mercosul"], "Mercosul"), (["caribe"], CentralAmerica),
        (["europa"], Europe), (["europeu"], Europe), (["europeus"], Europe), (["europeia"], Europe), (["europeias"], Europe),
        (["asia"], Asia), (["asiatico"], Asia), (["asiaticos"], Asia), (["asiatica"], Asia), (["asiaticas"], Asia),
        (["africa"], Africa), (["africano"], Africa), (["africanos"], Africa), (["africana"], Africa), (["africanas"], Africa), (["oceania"], Oceania),
        (["centro", "oeste"], "Centro-Oeste"), (["nordeste"], "Nordeste"), (["sudeste"], "Sudeste"), (["norte"], "Norte"), (["sul"], "Sul"),
    ];

    /// <summary>Países que existem, estejam ou não na base; separa "não conheço" de "não há importações de lá".</summary>
    public static IReadOnlyList<string> Countries { get; } = [.. Continents.Where(item => item.Value != Elsewhere).Select(item => Names[item.Key]).Where(name => name != "Brasil")];

    /// <summary>Na fonte, "Ásia" não inclui o Oriente Médio; a Turquia é o país grande que mais gera dúvida.</summary>
    public const string Disputed = "Turquia";

    public static bool IsBrazilian(string region) => States.ContainsKey(region);

    public static bool IsContinent(string region) => Continents.ContainsValue(region);

    public static string ContinentOf(string country) => Continents.GetValueOrDefault(Canonical(country), Elsewhere);

    public static bool Knows(string country) => Continents.ContainsKey(Canonical(country));

    public static string RegionOf(string state) => States.FirstOrDefault(region => region.Value.Contains(state)).Key ?? NoRegion;

    public static IReadOnlyList<string> StatesOf(string region) => States[region];

    public static bool Contains(string region, string country)
    {
        var name = Canonical(country);
        return region switch
        {
            "União Europeia" => EuropeanUnion.Contains(name),
            "Mercosul" => Mercosul.Contains(name),
            "América Latina" => ContinentOf(country) is SouthAmerica or CentralAmerica || LatinNorth.Contains(name),
            _ => ContinentOf(country) == region,
        };
    }

    public static string Canonical(string country)
    {
        var open = country.IndexOf('(', StringComparison.Ordinal);
        var words = SearchText.Key(open > 0 ? country[..open] : country).Split([' ', ',', '-', '.', '\''], StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words.Where(word => word is not ("de" or "do" or "da" or "dos" or "das" or "e" or "a" or "ilha" or "ilhas" or "republica")).Order(StringComparer.Ordinal));
    }

    private static string Remember(string name)
    {
        var key = Canonical(name);
        Names.TryAdd(key, name);
        return key;
    }

    private static Dictionary<string, string> Index(params (string Region, string Names)[] groups) =>
        groups.SelectMany(group => group.Names.Split("; ").Select(name => (Name: Remember(name), group.Region))).DistinctBy(item => item.Name).ToDictionary(item => item.Name, item => item.Region, StringComparer.Ordinal);
}
