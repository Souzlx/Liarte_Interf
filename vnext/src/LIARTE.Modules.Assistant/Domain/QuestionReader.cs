using System.Globalization;
using System.Text.RegularExpressions;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Um pedido entendido ou o motivo de não ter sido.</summary>
/// <param name="Question">Pedido fechado; nulo quando a pergunta não foi entendida.</param>
/// <param name="Message">Motivo, para mostrar ao usuário.</param>
/// <param name="Unknown">Trecho que ninguém ensinou ainda, quando foi esse o motivo.</param>
/// <param name="Follows">Completou-se com a pergunta anterior.</param>
public sealed record Interpretation(ImportQuestion? Question, string Message = "", string Unknown = "", bool Follows = false)
{
    /// <summary>Produto que existe e não é acompanhado. Pode ser um engano de quem escreveu.</summary>
    public string Untracked { get; init; } = "";

    /// <summary>A mensagem é a própria resposta, e não uma recusa.</summary>
    public bool Informs { get; init; }

    /// <summary>Faltou entender a frase. Uma recusa com motivo, como um período fora da base, não é uma frase mal entendida.</summary>
    public bool IsLost => Question is null && (Unknown.Length > 0 || Message == QuestionReader.Help);
}

/// <summary>
/// Lê perguntas em português sobre Importações, sem serviço externo. A regra central é não adivinhar: uma
/// palavra desconhecida interrompe a resposta, porque ignorá-la responderia a outra pergunta.
/// </summary>
public sealed partial class QuestionReader
{
    public const int MaximumLength = 300;

    public const string ReasonHint = "A base mostra os números, não os motivos.";
    public const string ReadOnlyHint = "Eu só consulto. Nada é alterado por aqui.";
    public const string ScopeHint = "Por enquanto, só respondo sobre Importações.";

    /// <summary>Recusa de um "não" sem o que excluir, que muitas vezes é uma queixa: "não tem outubro ainda".</summary>
    public const string ExclusionHint = "Só sei excluir origem, produto, UF ou local, como “sem a China”.";

    /// <summary>Recusa de "importações em excel"; uma dúvida de uso explica melhor.</summary>
    public const string ExportHint = "A exportação fica em Importações.";
    private const int DefaultMonths = 12;
    internal const string Help = "Pergunte sobre preço, valor, peso, origem ou destino das importações. Também abro telas e mudo o tema.";

    private readonly MonthRange _coverage;
    private readonly ImportCatalog _catalog;
    private readonly (string Code, HashSet<string> Words)[] _products;
    private readonly HashSet<string> _productWords;
    private readonly (string[] Words, string Ncm)[] _internalProducts;
    private readonly (string Name, string[] Words)[] _countries;
    private readonly (string Name, string[] Words)[] _spokenCountries;
    private readonly (string Name, string[] Words)[] _absentCountries;
    private readonly string[] _stateCodes;
    private readonly (string Code, string[] Words)[] _states;
    private readonly (string Name, HashSet<string> Words)[] _generalPlaces;
    private readonly (string Name, HashSet<string> Words)[] _municipalPlaces;
    private readonly HashSet<string> _vocabulary;
    private readonly HashSet<string> _municipalWords;

    /// <summary>Palavras certas que não servem para corrigir outras: "Chile" não é "chinês" com uma letra trocada.</summary>
    private readonly HashSet<string> _countryWords;
    private readonly Dictionary<string, string> _sounds;
    private readonly Dictionary<string, string> _names;

    public QuestionReader(MonthRange coverage, ImportCatalog catalog, FilterOptions general, FilterOptions municipal)
    {
        _coverage = coverage;
        _catalog = catalog;
        _products = [.. catalog.Codes.Select(code => (code, Split(ImportCatalog.ProductName(code, code)).Where(IsNameWord).Select(Singular).ToHashSet(StringComparer.Ordinal)))];
        _productWords = [.. _products.SelectMany(product => product.Words)];
        _internalProducts = [.. catalog.Products.Select(item => (Split(item.Product), item.Ncm)).OrderByDescending(item => item.Item1.Length)];
        _countries = [.. general.Countries.Union(municipal.Countries, StringComparer.Ordinal).Select(name => (name, Split(name).Select(Singular).ToArray()))];
        string[] names = [.. _countries.Select(country => country.Name)];
        string[] Stems(string text) => [.. Split(text).Select(Singular)];
        _spokenCountries = CountryNames.Spoken(names, Stems);
        var present = _spokenCountries.Select(form => string.Join(' ', form.Words)).ToHashSet(StringComparer.Ordinal);
        _absentCountries = [.. CountryNames.Spoken([.. Regions.Countries.Where(name => !names.Any(country => Regions.Canonical(country) == Regions.Canonical(name)))], Stems).Where(form => !present.Contains(string.Join(' ', form.Words)))];
        _stateCodes = [.. general.States.Union(municipal.States, StringComparer.Ordinal)];
        _states = [.. SourceLabels.StateNames.Select(pair => (pair.Value, Split(pair.Key))).OrderByDescending(item => item.Item2.Length)];
        _generalPlaces = Places(general.Places);
        _municipalPlaces = Places(municipal.Places);
        _vocabulary =
        [
            .. Words.Known, .. _productWords, .. _countries.SelectMany(country => country.Words), .. _states.SelectMany(state => state.Words),
            .. _generalPlaces.SelectMany(place => place.Words),
        ];
        _names = Spelled(catalog.Codes.Select(code => ImportCatalog.ProductName(code, code).ToLowerInvariant()).Concat(names).Concat(SourceLabels.StateNames.Select(pair => pair.Key)));
        _sounds = _names.Keys.Concat(Words.Spoken).Distinct(StringComparer.Ordinal).ToDictionary(word => word, Spelling.Sound, StringComparer.Ordinal);
        _countryWords = [.. _spokenCountries.Concat(_absentCountries).SelectMany(country => country.Words)];
        _municipalWords = [.. _municipalPlaces.SelectMany(place => place.Words)];
    }

    /// <param name="text">Pergunta digitada.</param>
    /// <param name="previous">Última pergunta respondida; só completa uma continuação, como "e da China?".</param>
    /// <param name="today">Data do computador, para "este ano" e "mês passado".</param>
    public Interpretation Read(string text, ImportQuestion? previous, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaximumLength)
        {
            return new Interpretation(null, $"Use até {MaximumLength} caracteres.");
        }

        try
        {
            if (TradeTerms.Define(text) is { } meaning)
            {
                return new Interpretation(null, meaning) { Informs = true };
            }

            if (new Reading(this, text, today) is { Tokens.Count: > 0 } about && about.Inform() is { } fact)
            {
                return new Interpretation(null, fact) { Informs = true };
            }

            var reading = new Reading(this, text, today);
            return reading.Tokens.Count == 0 ? new Interpretation(null, "Faça uma pergunta sobre Importações.") : new Interpretation(reading.Build(previous), Follows: reading.Follows);
        }
        catch (NotUnderstoodException exception)
        {
            return new Interpretation(null, exception.Message, exception.Unknown) { Untracked = exception.Untracked };
        }
    }

    private static (string Name, HashSet<string> Words)[] Places(IReadOnlyList<string> places) =>
        [.. places.Select(place => (place, Split(Application.ImportOperations.PlaceName(place)).Where(word => word.Length > 2 && !word.All(char.IsAsciiDigit)).Select(Singular).ToHashSet(StringComparer.Ordinal)))];

    private static bool IsNameWord(string word) => word.Length > 1 && !Words.Links.Contains(word);

    private static string[] Split(string text) => [.. Word().Matches(SearchText.Key(text)).Select(match => match.Value)];

    /// <summary>Basta para comparar "acetonas" com "acetona"; os dois lados passam pela mesma regra.</summary>
    internal static string Singular(string word) => word.Length > 4 && word[^1] == 's' ? word[..^1] : word;

    private sealed class NotUnderstoodException(string message, string unknown = "", string untracked = "") : Exception(message)
    {
        public string Unknown => unknown;
        public string Untracked => untracked;
    }

    /// <param name="Raw">Texto digitado.</param>
    /// <param name="Key">Sem acentos e em minúsculas.</param>
    /// <param name="Before">O que separa esta palavra da anterior.</param>
    private sealed record Token(string Raw, string Key, string Before)
    {
        public string Stem => Singular(Key);
        public bool IsNumber => Key.All(char.IsAsciiDigit);
        public int Number => IsNumber && Key.Length <= 4 ? int.Parse(Key, CultureInfo.InvariantCulture) : -1;
        public int Year => Key.Length == 4 && Number is >= 1997 and <= 2100 ? Number : 0;
        public bool Joined(char separator) => Before.Length == 1 && Before[0] == separator;
    }

    /// <summary>Mês, ano ou os dois.</summary>
    private readonly record struct Point(int? Number, int? Year, int Next);

    private sealed record Span(Point From, Point? To, bool Open = false);

    /// <summary>Um filtro dito, onde ele está na frase e, se for o caso, a região que o resumiu.</summary>
    private sealed record Mention(Dimension Dimension, int Start, int End, IReadOnlyList<string> Values, string Region = "");

    private enum Reference
    {
        None,
        Preceding,
        PreviousMonth,
        PreviousYear,
    }

    /// <summary>Uma leitura. Cada regra marca as palavras que usou; o que sobra decide se a pergunta foi entendida.</summary>
    private sealed partial class Reading
    {
        private readonly QuestionReader _owner;
        private readonly DateOnly _today;
        private readonly bool _isShouting;
        private readonly bool[] _used;
        private readonly List<string> _codes = [];
        private readonly List<string> _countries = [];
        private readonly List<string> _states = [];
        private readonly List<string> _places = [];
        private readonly List<string> _found = [];
        private readonly List<Mention> _mentions = [];
        private readonly List<Mention> _regions = [];
        private readonly List<Mention> _without = [];
        private readonly bool _isMunicipal;
        private bool _opensWithout;
        private int _referenceMonths;
        private Reference _reference;
        private bool _counts;

        public Reading(QuestionReader owner, string text, DateOnly today)
        {
            _owner = owner;
            _today = today;
            _isShouting = !text.Any(char.IsLower);
            var cleaned = Spelled(FormattedNcm().Replace(text, "$1$2$3"));
            cleaned = ShortQuarter().Replace(cleaned, match =>
                $"{match.Groups[1].Value}o {(match.Groups[2].Value is "T" or "t" ? "trimestre" : "semestre")} de {(match.Groups[3].Length == 2 ? "20" : "")}{match.Groups[3].Value}");
            cleaned = Reais().Replace(cleaned, "reais ");
            cleaned = GluedTop().Replace(cleaned, "top $1");
            var end = 0;
            foreach (Match match in RawWord().Matches(cleaned))
            {
                var key = SearchText.Key(match.Value);
                Tokens.Add(new Token(match.Value, key, cleaned[end..match.Index]));
                end = match.Index + match.Length;
            }

            DropName();
            Unfold();
            JoinSplitNames();
            FixTypos();
            JoinHolland();
            JoinSteps();
            TurnRecent();
            TurnCompare();
            DropOpeners();
            JoinRegions();
            SpreadParts();
            _used = new bool[Tokens.Count];
            _isMunicipal = Any(Words.Municipal);
        }

        public List<Token> Tokens { get; } = [];
        public bool Follows { get; private set; }

        public ImportQuestion Build(ImportQuestion? previous)
        {
            if (previous is not null && Resume(previous) is { } resumed)
            {
                return resumed;
            }

            RefuseOtherSubjects();
            ReadCodes();
            ReadPlaces(qualifiedOnly: true);
            ReadStates();
            ReadRegions();
            ReadCountries();
            ReadProducts();
            ReadPlaces(qualifiedOnly: false);
            Settle();
            JoinSides();
            var periods = ReadPeriods();
            var said = ReadMeasures();
            var measure = ReadMeasure();
            if (said.Count > 1)
            {
                (measure, _also) = (said[0], said[1..]);
            }

            RefuseMixedShare();
            var compares = Take(Words.Compare) || Overtakes();
            var declines = Take(Words.Decline);
            var grows = Take(Words.Growth) || declines;
            var evolves = Take(Words.Evolution) || Contains("mes", "a", "mes") || Contains("por", "mes") || Contains("cada", "mes");
            _sharesMove = (grows || evolves) && Any("participacao", "participacoes", "fatia", "share");
            if (_sharesMove)
            {
                // A participação mudou, não o valor.
                (grows, declines, evolves) = (false, false, false);
            }

            ReadTurnover();
            if (_turnover < 0 && Any("quanto", "quantas", "quantos"))
            {
                // "Quanto deixamos de importar" é o tamanho da queda.
                (_turnover, grows, declines) = (0, true, true);
            }

            if (Any(Words.Growth) && Any(Words.Decline) && Any("mas", "enquanto", "porem"))
            {
                throw new NotUnderstoodException("Uma pergunta de cada vez: primeiro o que caiu, depois o que subiu.");
            }

            var shares = (Take(Words.Share) | (Any("parte") && !_used[Tokens.FindIndex(token => token.Key == "parte")] && Take("parte"))) && !grows;
            var best = Take(Words.Best);
            // O pior preço é o mais alto; o pior mês é o que menos importou.
            var costs = measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice or Measure.Freight;
            var least = Take(Words.Least) || (best && costs) || (Any("pior", "piores") && !costs && !Any("que"));
            var orders = Take(Words.Most) || least || best;
            var standing = Take(Words.Standing);
            var by = ReadLists(orders || standing);
            if (_sharesMove && (by is not null || orders))
            {
                throw new NotUnderstoodException("Comparo a participação de uma origem, um produto ou uma UF de cada vez.");
            }

            if (by is null && _turnover == 0 && orders && _codes.Count != 1 && (Any("caros", "baratos") || (Any("importados", "comprados") && _codes.Count == 0)) && !Any("meses", "anos", "precos") && !Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key)))
            {
                // "Os 5 mais caros" são produtos; "as mais caras" são origens.
                by = Dimension.Product;
            }

            RefuseSales(by);
            if (by is null && (orders || grows) && Any("quando"))
            {
                by = Dimension.Month;
            }

            if (by is null && Any("share") && _codes.Count > 0 && _countries.Count + _states.Count + _places.Count + _regions.Count == 0)
            {
                by = Dimension.Country;
            }

            if (Any(Words.Frequent) && orders && measure is null)
            {
                (measure, by) = (Measure.Records, by ?? (_codes.Count == 1 ? Dimension.Country : Dimension.Product));
            }

            // "A acetona está cara?" e "qual produto ficou mais caro" pedem a mudança, não a lista do mais caro.
            var became = Any("ficou", "ficaram") ? by is null or Dimension.Product : by is null && Any("esta", "estao", "ta", "continua", "continuam");
            if (became && _countries.Count < 2 && _codes.Count < 2 && (by is not null || !Any("onde", "qual", "quais", "quem")) && !compares && !grows && periods.Count < 2 && (Any(Words.Expensive) || Any(Words.Cheap)))
            {
                (grows, declines, orders, least) = (true, Any(Words.Cheap) && !Any(Words.Expensive), false, false);
            }

            if (by is not null && Any(Words.Growth) && Any(Words.Decline))
            {
                throw new NotUnderstoodException("Pergunte pelas altas ou pelas quedas, uma de cada vez.");
            }

            if (grows && by is null && periods.Count < 2 && Monthly())
            {
                by = Dimension.Month;
            }

            if (grows && _across is null && by is not null && !IsTime(by) && Monthly())
            {
                throw new NotUnderstoodException(NoCrossedChange);
            }

            var steps = grows && _across is null && IsTime(by) && periods.Count < 2;
            if (steps)
            {
                RefuseStepReference(by!.Value);
                _turn = Turns(declines, orders);
            }
            else if (grows && IsTime(by) && periods.Count == 2)
            {
                by = null;
            }

            var rows = ReadRows();
            // "nos acetatos" não é "nós"; só o acento distingue.
            var company = Take(Words.Company) || Tokens.Exists(token => token.Raw is "nós" or "Nós" or "NÓS");
            var counts = by is not null && _counts && !steps;
            RefuseCrossed(grows || compares || _turnover != 0 || periods.Count == 2 || _reference != Reference.None, counts, shares, measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice);
            if (_across is null && by is Dimension.Quarter or Dimension.Semester && Any(Words.Average) && measure is not (Measure.Price or Measure.FobPrice or Measure.FreightPrice))
            {
                throw new NotUnderstoodException("Só calculo a média por mês.");
            }

            var average = Take(Words.Average) && _across is null && by is null or Dimension.Month && measure is not (Measure.Price or Measure.FobPrice or Measure.FreightPrice) && !orders && !compares && !grows && !shares;
            var latest = by is null && !orders && ((Any("ultima", "ultimas") && Any(Words.Records)) || Any("quando") || Contains("ultima", "vez"));
            if (by is Dimension.Month or Dimension.Year && !orders && Any("ultima", "ultimas") && Any(Words.Records) && ContainsAny("foi", "a", "as") && (Contains("que", "mes") || Contains("qual", "mes") || Contains("que", "ano") || Contains("qual", "ano")))
            {
                // "Em que mês foi a última importação" pergunta quando foi, não pede a lista dos meses.
                (by, latest) = (null, true);
            }

            latest |= by is null && Any(Words.Records) && (Contains("mais", "recentes") || Contains("mais", "recente"));
            _isFirst = Any("primeira") && (Any(Words.Records) || Contains("primeira", "vez")) && Take("primeira");
            latest |= _isFirst;
            if (_isFirst && by is Dimension.Month or Dimension.Year)
            {
                by = null;
            }

            if (_turnover != 0 && by is null)
            {
                // "A China parou de vender acetona?" se responde com a última vez; "começou a vender", com a primeira.
                (latest, _isFirst, _turnover) = (true, _turnover > 0, 0);
            }
            // "qual importação chegou em Santos" pede os registros; "qual a importação de estireno" pede o total.
            var asksRecord = Contains("qual", "importacao") || Contains("quais", "importacoes") || (Any(Words.Show) && Any("importacoes", "compras", "registros", "operacoes", "cargas", "lotes"));
            // "Quanto foi a maior compra" e "o valor da maior importação" são de um registro, não de um total.
            var extremeRecord = Tokens.Zip(Tokens.Skip(1)).Any(pair => pair.First.Key is "maior" or "menor" or "maiores" or "menores" && Words.Records.Contains(pair.Second.Key));
            if (Tokens.Zip(Tokens.Skip(1)).Any(pair => pair.First.Key is "maior" or "menor" && pair.Second.Key is "compra" or "carga" or "lote" or "operacao" or "registro"))
            {
                // "De onde veio a maior compra" pede a origem daquela compra, não a maior origem.
                by = IsTime(by) ? by : null;
            }

            var records = by is null && Any(Words.Records) && !compares && !grows && !average
                && (extremeRecord || (!Any("total", "soma", "quanto", "quantas", "quantos") && (asksRecord || (orders && measure is null or Measure.Price))));
            var asks = Take(Words.Subject) | Take(Words.Records);
            RefuseExclusions(best || by is not null || records || !Any("menos"));
            RefuseUnknown();
            if (!asks && !_used.Any(used => used))
            {
                throw new NotUnderstoodException(Help);
            }

            Follows = previous is not null && (Words.Continuations.Contains(Tokens[0].Key) || _opensWithout || IsFragment());
            Follows |= previous is not null && (Any("isso", "disso", "nisso", "ele", "ela", "eles", "elas", "dele", "dela", "deles", "delas") || (Words.Compare.Contains(Tokens[0].Key) && Contains(Tokens[0].Key, "com") && _codes.Count == 0));
            Follows |= previous is not null && (_pointsBack || AsksWhich());
            var asked = by;
            by = Alone(_crosses ? CrossedWith(by!.Value, previous) : by);

            // "A China é a principal origem?" se responde com a lista inteira, não só com a China.
            var ranked = (orders || standing) && !compares && !grows && !shares && periods.Count < 2;
            if (standing && by is null)
            {
                by = _countries.Count == 1 ? Dimension.Country : SaidRegions(Dimension.Country) == 1 ? Dimension.Continent : SaidRegions(Dimension.State) == 1 ? Dimension.Region : _states.Count == 1 ? Dimension.State : _places.Count == 1 ? Dimension.Place : _codes.Count == 1 ? Dimension.Product : Dimension.Country;
            }

            if (ranked && FilterOf(by) is { Count: 1 } own && !Any("onde"))
            {
                own.Clear();
                rows ??= ImportQuestion.MaximumRows;
            }

            var area = by == Dimension.Continent ? Dimension.Country : Dimension.State;
            if (by is Dimension.Continent or Dimension.Region && SaidRegions(area) == 1 && FilterOf(area) is { Count: 0 })
            {
                if (ranked)
                {
                    rows ??= ImportQuestion.MaximumRows;
                    _regions.RemoveAll(region => region.Dimension == area);
                }
                else
                {
                    by = null;
                }
            }

            // Um filtro único na própria dimensão não deixa o que listar: "qual o valor do produto acetona".
            by = by switch
            {
                Dimension.Country when _countries.Count == 1 => null,
                Dimension.Product when _codes.Count == 1 => null,
                Dimension.State when _states.Count == 1 => null,
                Dimension.Place when _places.Count == 1 => null,
                _ => by,
            };
            var areas = SideBySide(Dimension.Country) ?? SideBySide(Dimension.State);
            if (areas is not null && by is Dimension.Country or Dimension.State && Any("ou", "x") && Any("quem", "onde") && !Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key) && token.Key is not ("quem" or "onde")))
            {
                // "Quem vende mais, Europa ou Ásia" põe continentes lado a lado, não os países deles.
                RefuseMixedSides(areas.Value);
                by = areas;
            }

            var many = areas ?? (_countries.Count > 1 ? Dimension.Country : _codes.Count > 1 ? Dimension.Product : _states.Count > 1 ? Dimension.State : _places.Count > 1 ? Dimension.Place : (Dimension?)null);
            var priced = measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice || _also.Any(ImportQuestion.IsPrice);
            if (priced && _codes.Count > 1)
            {
                many = Dimension.Product;
            }

            // "A evolução por país" e "a evolução da China e da Índia, lado a lado" cruzam a lista com os meses.
            if (evolves && _across is null && !grows && !shares && !counts && periods.Count < 2 && _reference == Reference.None && by is not null && !IsTime(by))
            {
                (_across, _leads) = (Dimension.Month, false);
            }

            // O preço médio de duas origens ou de dois produtos juntos não responde nada.
            var versus = (compares || Any("x") || (Any("ou") && by is null && !orders && !shares && !latest) || (priced && by is null && !orders && !evolves && !latest && !shares)) && !grows && _reference == Reference.None && periods.Count < 2 && many is not null;
            if (many is not null && _across is null && ((versus && by != many && (by is not null || evolves)) || (priced && evolves && by is null && !grows && periods.Count < 2)))
            {
                RefuseMixedSides(many.Value);
                (by, _across, _leads, versus) = (many, by ?? Dimension.Month, false, false);
            }

            var kind = _across is not null ? _leads ? QuestionKind.Leaders : QuestionKind.Cross
                : steps ? QuestionKind.Steps
                : _turnover != 0 ? QuestionKind.Turnover
                : shares && by is null ? QuestionKind.Share
                : versus ? QuestionKind.Ranking
                : compares || grows || _reference != Reference.None || periods.Count == 2 ? QuestionKind.Comparison
                : latest ? QuestionKind.Latest
                : counts && by is not null ? QuestionKind.Count
                : average ? QuestionKind.Average
                : evolves && by is null or Dimension.Month ? QuestionKind.Evolution
                : by is not null ? QuestionKind.Ranking
                : records ? QuestionKind.Records
                : orders ? QuestionKind.Ranking
                : QuestionKind.Total;
            // "variação mensal do preço" é a série, não a diferença entre dois anos.
            if (kind == QuestionKind.Comparison && grows && evolves && by is null && periods.Count < 2 && _reference == Reference.None)
            {
                kind = QuestionKind.Evolution;
            }

            if (orders && (_also.Count > 0 || (Follows && measure is null && previous!.Also.Count > 0)))
            {
                RefuseOneWinner(by, priced && measure is not null && ImportQuestion.IsPrice(measure.Value), least || best);
            }

            if (_across is null && compares && !grows && !versus && by is Dimension.Country or Dimension.Product or Dimension.State or Dimension.Place && _reference == Reference.None && periods.Count < 2)
            {
                // "compare os países": lado a lado, não contra outro período.
                kind = QuestionKind.Ranking;
            }

            if (versus && kind == QuestionKind.Share && compares)
            {
                throw new NotUnderstoodException("Comparo a participação de uma origem, um produto ou uma UF de cada vez.");
            }

            if (versus)
            {
                RefuseMixedSides(many!.Value);
                (by, rows) = (many, rows ?? ImportQuestion.MaximumRows);
            }
            else if (kind == QuestionKind.Ranking && by is null)
            {
                // "O menor preço de 2025" é o de um mês; "a acetona mais barata" é a de uma origem.
                var extreme = priced && (Any(Words.Price) || Any("frete")) && Any("maior", "menor", "maiores", "menores", "maximo", "minimo", "alto", "baixo", "pico") && _countries.Count < 2;
                if (_codes.Count < 2 && areas is { } sides)
                {
                    RefuseMixedSides(sides);
                }

                by = _codes.Count > 1 ? Dimension.Product : areas is not null ? areas : extreme || _countries.Count == 1 ? Dimension.Month : Dimension.Country;
            }

            if (kind is QuestionKind.Cross or QuestionKind.Leaders)
            {
                rows ??= kind == QuestionKind.Cross ? TableRows : _single ? 1 : 3;
                if (kind == QuestionKind.Leaders && rows > ImportQuestion.MaximumLeaders)
                {
                    throw new NotUnderstoodException($"Mostro até {ImportQuestion.MaximumLeaders} em cada linha.");
                }
            }

            if (Follows && previous is { Kind: QuestionKind.Steps } && _across is null && !steps && periods.Count < 2 && _reference == Reference.None)
            {
                if (kind == QuestionKind.Comparison && grows && (asked is null || Contains("o", "que")))
                {
                    // "E o que mais subiu?" depois de "que mês mais caiu" ainda fala dos meses.
                    (kind, by, asked) = (QuestionKind.Steps, previous.By, null);
                    _turn = Tokens.Exists(token => Words.Neither.Contains(token.Key)) ? Turn.Any : declines ? Turn.Fall : Turn.Rise;
                }
                else if (!grows && !orders && (kind == QuestionKind.Evolution || (kind == QuestionKind.Ranking && IsTime(by))))
                {
                    // "E por trimestre?" muda o passo da variação.
                    (kind, by) = (QuestionKind.Steps, by ?? Dimension.Month);
                }
            }

            if (Follows && previous is not null)
            {
                return Follow(previous, periods, kind, measure, by, asked, compares, least || declines, orders || grows, orders, rows, company);
            }

            if (kind == QuestionKind.Share && _countries.Count + _states.Count + _places.Count + _codes.Count + _regions.Count == 0)
            {
                throw new NotUnderstoodException("Diga de qual origem, produto ou UF é a participação.");
            }

            var timed = _across is not null && IsTime(_across) ? _across : by;
            var period = periods.Count > 0 ? periods[^1] : kind == QuestionKind.Latest || timed == Dimension.Year ? _owner._coverage
                : timed is Dimension.Quarter or Dimension.Semester ? WholeParts(timed == Dimension.Quarter ? 3 : 6) : Recent(_reference == Reference.PreviousMonth ? 1 : DefaultMonths);
            if (kind == QuestionKind.Evolution && period.Count == 1)
            {
                period = EndingAt(period.End, DefaultMonths);
            }

            RefuseShareOfPart(kind, new Dictionary<Dimension, Cut>(), []);
            RefusePartialSteps(kind, by, period);
            var lists = by is Dimension.Year or Dimension.Quarter or Dimension.Semester && !orders;
            var (selection, cuts) = Filtered(new Selection { Period = period, Base = _isMunicipal ? ImportBase.Municipal : ImportBase.General }, new Dictionary<Dimension, Cut>());
            return Checked(Listed(new ImportQuestion
            {
                Kind = kind,
                Measure = measure ?? Measure.Value,
                Also = _also,
                By = Lists(kind) ? by : null,
                Across = _across,
                Turn = _turn,
                Except = Exceptions([], selection),
                Ascending = kind == QuestionKind.Latest ? _isFirst : kind == QuestionKind.Turnover ? _turnover < 0 : kind is not (QuestionKind.Steps or QuestionKind.Cross) && least || (kind == QuestionKind.Comparison && declines),
                Rows = rows ?? (lists || kind == QuestionKind.Turnover || (steps && !orders) ? ImportQuestion.MaximumRows : _also.Count > 0 && kind == QuestionKind.Ranking ? TableRows : 5),
                Chronological = (kind == QuestionKind.Ranking && lists) || (kind == QuestionKind.Steps && !orders),
                Baseline = kind is QuestionKind.Comparison or QuestionKind.Turnover || (kind == QuestionKind.Share && (_sharesMove || compares || periods.Count == 2 || _reference != Reference.None)) ? periods.Count == 2 ? Aligned(periods[0], period) : BaselineOf(period, _reference, _referenceMonths) : null,
                AsksAboutCompany = company,
                AsksAboutSellers = _sellers,
                Selection = selection,
                Cuts = cuts,
                RegionNotice = RegionNotice(cuts, _across == Dimension.Continent ? _across : by),
            }, orders));
        }

        /// <summary>Continuação: o que não foi dito vem da pergunta anterior e aparece no recorte da resposta.</summary>
        private ImportQuestion Follow(
            ImportQuestion previous, IReadOnlyList<MonthRange> periods, QuestionKind kind, Measure? measure, Dimension? by, Dimension? asked, bool compares, bool least, bool orders, bool orderly, int? rows, bool company)
        {
            var before = previous.Selection;
            var municipal = _isMunicipal || before.Base == ImportBase.Municipal;
            var cuts = new Dictionary<Dimension, Cut>(previous.Cuts);
            if (municipal && before.Base == ImportBase.General)
            {
                if (cuts.ContainsKey(Dimension.Product))
                {
                    throw new NotUnderstoodException("Por município, a fonte só separa o grupo SH4. Diga os produtos que devem entrar.");
                }

                before = before with { Codes = [.. before.Codes.Select(code => code[..4]).Distinct(StringComparer.Ordinal)], Places = [] };
                cuts.Remove(Dimension.Place);
                if (previous.Except.Count > 0)
                {
                    throw new NotUnderstoodException("Por município, a fonte só separa o grupo SH4. Refaça a pergunta sem a exclusão.");
                }
            }

            var kept = previous.Except;
            if (Any("com", "incluindo", "inclua", "inclui") && !compares && !Any("so", "somente", "apenas", "exclusivamente"))
            {
                before = Restored(before, cuts);
                kept = Readmitted(kept, municipal);
            }

            var period = periods.Count > 0 ? periods[^1] : before.Period;
            MonthRange? against = null;
            if (compares && periods.Count == 1 && periods[0] != before.Period)
            {
                // "compare com 2023": o período dito se junta ao da pergunta anterior.
                (against, period) = periods[0].End < before.Period.End ? (periods[0], before.Period) : (before.Period, periods[0]);
            }

            if (compares && periods.Count == 0 && _reference == Reference.None)
            {
                // "compare com a Índia": idem para a origem, o produto, a UF ou o local.
                if (new[] { Dimension.Country, Dimension.State }.Any(dimension => SaidRegions(dimension) > 0 || (FilterOf(dimension)!.Count > 0 && cuts.ContainsKey(dimension))))
                {
                    // "Compare com a Ásia" depois da Europa: continentes lado a lado.
                    var side = SaidRegions(Dimension.Country) > 0 || _countries.Count > 0 ? Dimension.Country : Dimension.State;
                    if (!cuts.TryGetValue(side, out var cut) || cut.Without.Count > 0 || !cut.Of.All(name => Regions.IsContinent(name) || Regions.IsBrazilian(name)))
                    {
                        throw MixedSides();
                    }

                    _regions.InsertRange(0, cut.Of.Where(name => !_regions.Exists(region => region.Region == name)).Select(name => RegionMention(name, 0, 0)).ToArray());
                    (kind, by, rows) = (QuestionKind.Ranking, SideBySide(side), ImportQuestion.MaximumRows);
                    RefuseMixedSides(by ?? side);
                }

                foreach (var (dimension, said, earlier) in new[]
                {
                    (Dimension.Country, _countries, before.Countries), (Dimension.Product, _codes, before.Codes), (Dimension.State, _states, before.States), (Dimension.Place, _places, before.Places),
                })
                {
                    if (said.Count > 0 && earlier.Count > 0 && !cuts.ContainsKey(dimension))
                    {
                        said.InsertRange(0, earlier.Except(said).ToArray());
                        (kind, by, rows) = (QuestionKind.Ranking, dimension, ImportQuestion.MaximumRows);
                        break;
                    }
                }
            }

            var filtered = asked switch { Dimension.Continent => Dimension.Country, Dimension.Region => Dimension.State, _ => asked };
            if (asked is not null && kind is QuestionKind.Total or QuestionKind.Ranking or QuestionKind.Comparison && FilterOf(filtered) is { Count: 0 })
            {
                // "e por porto?" depois de Santos pede todos os portos; "e por país?" depois da Europa pede os da Europa.
                by = asked;
                if (filtered != asked ? cuts.GetValueOrDefault(filtered!.Value) is not { Without.Count: > 0 } : !cuts.ContainsKey(filtered!.Value))
                {
                    cuts.Remove(filtered.Value);
                    before = filtered switch
                    {
                        Dimension.Country => before with { Countries = [] },
                        Dimension.Product => before with { Codes = [] },
                        Dimension.State => before with { States = [] },
                        _ => before with { Places = [] },
                    };
                }

                kind = kind == QuestionKind.Total ? QuestionKind.Ranking : kind;
            }

            // "E a maior?" depois da menor compra ainda fala de compras, não de países.
            var sameList = kind == QuestionKind.Ranking && asked is null && orders && _countries.Count < 2 && _codes.Count < 2 && previous.Kind is QuestionKind.Records or QuestionKind.Ranking;
            if (kind == QuestionKind.Total || sameList)
            {
                (kind, by) = (previous.Kind, previous.By);
            }

            by ??= kind == previous.Kind ? previous.By : null;
            var across = _across ?? (kind == previous.Kind ? previous.Across : null);
            var (selection, named) = Filtered(before with { Period = period, Base = municipal ? ImportBase.Municipal : ImportBase.General }, cuts);
            RefuseShareOfPart(kind, named, kept);
            var chronological = kind == QuestionKind.Ranking && by is Dimension.Year or Dimension.Quarter or Dimension.Semester && !orders && (asked is not null || previous.Chronological);
            bool IsLone(Dimension? dimension) => dimension is { } listed && !named.ContainsKey(listed) && dimension switch
            {
                Dimension.Country => selection.Countries.Count,
                Dimension.Product => selection.Codes.Count,
                Dimension.State => selection.States.Count,
                Dimension.Place => selection.Places.Count,
                Dimension.Continent => named.TryGetValue(Dimension.Country, out var world) ? world.Of.Count : selection.Countries.Count,
                Dimension.Region => named.TryGetValue(Dimension.State, out var nation) ? nation.Of.Count : selection.States.Count,
                _ => 0,
            } == 1;
            if (across is not null && (IsLone(by) || IsLone(across)))
            {
                // "E só da China?" depois de "por país e por ano" deixa uma lista só: a dos anos.
                (kind, by, across) = (QuestionKind.Ranking, IsLone(by) ? across : by, null);
                if (by == Dimension.Month)
                {
                    (kind, by) = (QuestionKind.Evolution, null);
                }

                chronological = IsTime(by);
                rows ??= chronological ? ImportQuestion.MaximumRows : 5;
            }

            if (IsLone(by))
            {
                (kind, by) = (kind == QuestionKind.Comparison ? kind : QuestionKind.Total, null);
            }

            if (kind == QuestionKind.Evolution && period.Count == 1)
            {
                selection = selection with { Period = EndingAt(period.End, DefaultMonths) };
            }

            var compared = kind is QuestionKind.Comparison or QuestionKind.Turnover
                || (kind == QuestionKind.Share && (_sharesMove || compares || periods.Count == 2 || _reference != Reference.None || previous is { Kind: QuestionKind.Share, Baseline: not null }));
            var baseline = !compared ? null
                : against is not null ? Aligned(against, period)
                : periods.Count == 2 ? Aligned(periods[0], period)
                : _reference != Reference.None ? BaselineOf(period, _reference, _referenceMonths)
                : periods.Count == 0 && previous.Baseline is not null ? previous.Baseline
                : previous.Baseline is { } old && old == before.Period.Shifted(-12) ? BaselineOf(period, Reference.PreviousYear)
                : BaselineOf(period, Reference.None);
            var steps = kind == QuestionKind.Steps;
            var renews = steps && _turn != Turn.Any;
            var timely = steps && !orderly && (previous.Kind != kind || previous.Chronological);
            RefusePartialSteps(kind, by, selection.Period);
            var also = measure is null ? previous.Also : _also;
            return Checked(Listed(previous with
            {
                Across = across,
                Turn = renews || !steps || previous.Kind != kind ? _turn : previous.Turn,
                Except = Exceptions(kept, selection),
                Kind = kind,
                Measure = measure ?? previous.Measure,
                Also = also,
                By = Lists(kind) ? by : null,
                Chronological = chronological || timely,
                Ascending = kind == QuestionKind.Latest ? _isFirst || (previous is { Kind: QuestionKind.Latest, Ascending: true } && !Any("ultima", "ultimas"))
                    : kind == QuestionKind.Turnover && _turnover != 0 ? _turnover < 0
                    : !steps && kind != QuestionKind.Cross && least || (!orders && kind == previous.Kind && previous.Ascending),
                Rows = rows ?? (chronological || timely ? ImportQuestion.MaximumRows : previous.Kind is QuestionKind.Cross or QuestionKind.Leaders or QuestionKind.Steps && previous.Kind != kind ? 5
                    : also.Count > 0 && kind == QuestionKind.Ranking && previous.Kind != kind ? TableRows : previous.Rows),
                Baseline = baseline,
                AsksAboutCompany = company || previous.AsksAboutCompany,
                AsksAboutSellers = _sellers || previous.AsksAboutSellers,
                Selection = selection,
                Cuts = named,
                Before = kind == previous.Kind && previous.Cuts.Count == 0 && named.Count == 0 && (measure ?? previous.Measure) == previous.Measure ? previous.Selection : null,
                RegionNotice = RegionNotice(named, across == Dimension.Continent ? across : by),
            }, orders, previous));
        }

        private ImportQuestion Checked(ImportQuestion question)
        {
            foreach (var period in new[] { question.Selection.Period, question.Baseline })
            {
                if (period is not null && !_owner._coverage.Contains(period))
                {
                    throw OutOfCoverage(period);
                }
            }

            try
            {
                return question.Validated();
            }
            catch (ArgumentException exception)
            {
                throw new NotUnderstoodException(exception.Message);
            }
        }

        private List<string>? FilterOf(Dimension? dimension) => dimension switch
        {
            Dimension.Country => _countries,
            Dimension.Product => _codes,
            Dimension.State => _states,
            Dimension.Place => _places,
            _ => null,
        };

        /// <summary>"mês a mês", "top 10", "em 2024?": curtas demais para serem uma pergunta nova.</summary>
        private bool IsFragment() => Tokens.Count <= (_across is not null && Tokens[0].Key == "por" ? 8 : 4) && _codes.Count == 0 && !Any(Words.Subject) && !Any(Words.Records) && !Any("qual", "quais", "quanto", "quantos", "quantas", "quem");

        private bool _sharesMove;
        private bool _isFirst;

        /// <summary>1 para quem começou a aparecer, -1 para quem deixou de aparecer.</summary>
        private int _turnover;

        /// <summary>"Novas origens", "países que começaram a vender", "quem parou de vender".</summary>
        private void ReadTurnover()
        {
            for (var index = 0; index + 1 < Tokens.Count && _turnover == 0; index++)
            {
                var (word, next) = (Tokens[index].Key, Tokens[index + 1].Key);
                var starts = word is "comecou" or "comecaram" or "comecamos" or "passou" or "passaram" or "passamos" && next == "a";
                var stops = word is "deixou" or "deixaram" or "deixamos" or "parou" or "pararam" or "paramos" && next == "de";
                if ((starts || stops) && index + 2 < Tokens.Count && Tokens[index + 2].Key is "vender" or "exportar" or "fornecer" or "importar" or "comprar" or "trazer" or "mandar" or "enviar" or "vir" or "entrar" or "chegar" or "aparecer" or "receber" or "ser")
                {
                    _turnover = starts ? 1 : -1;
                    Use(index, index + 3);
                }
                else if (word is "novo" or "novos" or "nova" or "novas" && Words.Sellers.Contains(next))
                {
                    _turnover = 1;
                    Use(index, index + 1);
                }
                else if (word is "novo" or "novos" or "nova" or "novas" && Words.Dimensions.TryGetValue(next, out var listed) && !IsTime(listed))
                {
                    _turnover = 1;
                    Use(index, index + 1);
                }
                else if (next is "novo" or "novos" or "nova" or "novas" && Words.Dimensions.TryGetValue(word, out listed) && !IsTime(listed))
                {
                    _turnover = 1;
                    Use(index + 1, index + 2);
                }
            }
        }

        /// <summary>"A China vendeu" é importação; "os produtos que mais venderam" são vendas, que a base não tem.</summary>
        private void RefuseSales(Dimension? by)
        {
            if (Any(Words.Sales) || (Any(Words.Sells) && _countries.Count + SaidRegions(Dimension.Country) == 0 && !_sellers && by is not (Dimension.Country or Dimension.Continent) && !Any("pais", "paises", "quem", "continente", "continentes")))
            {
                throw new NotUnderstoodException("A base tem importações, não vendas. Pergunte pelos mais importados.");
            }
        }

        private void RefuseOtherSubjects()
        {
            RefuseSpeech();
            if (Tokens.Exists(token => Words.Writes.Contains(token.Key) && !Words.Without.Contains(token.Key)))
            {
                throw new NotUnderstoodException(ReadOnlyHint);
            }

            if (Any("planilha", "planilhas", "excel", "pdf"))
            {
                throw new NotUnderstoodException(ExportHint);
            }

            if (Any(Words.OtherSubjects))
            {
                throw new NotUnderstoodException(ScopeHint);
            }

            var firm = Tokens.FindIndex(token => Words.Firms.Contains(token.Key));
            _sellers = Any(Words.Sellers) && !Any("pais", "paises");
            if ((firm >= 0 && !(firm > 0 && (Words.Company.Contains(Tokens[firm - 1].Key) || Tokens[firm - 1].Key is "pais" or "paises"))) || AsksForBuyer())
            {
                throw new NotUnderstoodException("O Comex Stat não identifica empresas.");
            }

            if (Any("semana", "semanas", "semanal", "ontem", "diario", "diaria") || Contains("por", "dia") || Contains("cada", "dia"))
            {
                throw new NotUnderstoodException("A base é mensal.");
            }

            if (Contains("desde", "quando") || Contains("quanto", "tempo"))
            {
                throw new NotUnderstoodException("Não conto o tempo. Pergunte pela primeira ou pela última importação.");
            }

            if (Any(Words.Causes) || (Contains("por", "que") && !Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key))))
            {
                throw new NotUnderstoodException(ReasonHint);
            }

            if (firm >= 0)
            {
                _extraNeutral = Tokens[firm].Key;
            }

            var explained = Tokens.FindIndex(token => token.Key == "que") + 1;
            if (Any("significa") || (explained > 0 && explained < Tokens.Count && Tokens[explained].Raw is "é" or "É" && !(explained + 1 < Tokens.Count && (Words.Most.Contains(Tokens[explained + 1].Key) || Words.Least.Contains(Tokens[explained + 1].Key)))))
            {
                throw new NotUnderstoodException(Help);
            }

            var dollar = Tokens.FindIndex(token => token.Key == "dolar");
            if (Any("cambio", "reais") || (dollar > 0 && Tokens[dollar - 1].Key is "o" or "do"))
            {
                throw new NotUnderstoodException("A base está em dólares e não tem câmbio.");
            }

            if (Any(Words.Exports) || ContainsAny("brasil", "exportou", "exporta", "exportam"))
            {
                throw new NotUnderstoodException("A base tem importações, não exportações.");
            }
        }

        private string _extraNeutral = "";
        private bool _sellers;

        /// <summary>"quem mais importa" pede empresas; "de quem o Brasil importa" pede países.</summary>
        private bool AsksForBuyer()
        {
            var who = Tokens.FindIndex(token => token.Key == "quem");
            var picksRegion = Any("ou", "x") && (Tokens.Exists(token => SearchText.Key(token.Raw) is "norte" or "nordeste" or "sudeste" or "sul" or "oeste") || Enumerable.Range(0, Tokens.Count).Count(index => _owner._states.Any(state => Matches(index, state.Words))) > 1);
            return who >= 0 && !picksRegion && !(who > 0 && Tokens[who - 1].Key == "de")
                && Tokens.Skip(who + 1).Take(4).Any(token => token.Key is "importou" or "importa" or "importam" or "importaram" or "comprou" or "compra" or "compram" or "compraram" or "recebe" or "recebeu" or "traz" or "trouxe");
        }

        /// <param name="lessIsOrder">"menos" ordena uma lista ("qual país vendeu menos"); fora dela, subtrai.</param>
        private void RefuseExclusions(bool lessIsOrder)
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (!_used[index] && Words.Writes.Contains(Tokens[index].Key))
                {
                    throw new NotUnderstoodException(ReadOnlyHint);
                }

                if ((!_used[index] && Words.Exclusions.Contains(Tokens[index].Key)) || (Tokens[index].Key == "menos" && !lessIsOrder))
                {
                    // "Sem a Argentina": o que falta é a base conhecer a Argentina, não saber excluir.
                    var target = Tokens.FindIndex(index + 1, token => !Words.Neutral.Contains(token.Key));
                    if (target > 0 && !_used[target] && !Words.Known.Contains(Tokens[target].Key) && !Words.Exclusions.Contains(Tokens[target].Key))
                    {
                        throw Unknown(target, target);
                    }

                    throw new NotUnderstoodException(Tokens.Skip(index).Any(token => token.Key == "frete") ? "Tirando só o frete, ainda sobra o seguro. O FOB é sem os dois: peça o valor ou o preço FOB."
                        : ExclusionHint);
                }
            }
        }

        private void RefuseUnknown()
        {
            bool IsUnknown(int index) =>
                !(_used[index] || Words.Neutral.Contains(Tokens[index].Key) || Tokens[index].Key == _extraNeutral || Words.Sellers.Contains(Tokens[index].Key) || Words.Frequent.Contains(Tokens[index].Key));
            for (var index = 0; index < Tokens.Count; index++)
            {
                // Em "nem do Japão", o que falta reconhecer é o Japão.
                if (!IsUnknown(index) || (Tokens[index].Key == "nem" && Enumerable.Range(index + 1, Tokens.Count - index - 1).Any(IsUnknown)))
                {
                    continue;
                }

                if (Tokens[index].Key is "comeco" or "inicio" or "meio" or "meados" or "fim" or "final" && index + 2 < Tokens.Count && Tokens[index + 1].Key is "de" or "do" && (Tokens[index + 2].Year > 0 || Tokens[index + 2].Key is "ano" || Words.Months.ContainsKey(Tokens[index + 2].Key)))
                {
                    throw new NotUnderstoodException("Diga os meses, como “de janeiro a março de 2025”.");
                }

                // Cita a expressão inteira: "ácido acrílico", não só "acrílico".
                var (start, end) = (index, index);
                while (start > 0 && !Words.Neutral.Contains(Tokens[start - 1].Key) && _owner._products.Count(product => product.Words.Contains(Tokens[start - 1].Stem)) > 1)
                {
                    start--;
                }

                while (end + 1 < Tokens.Count && !_used[end + 1] && !Words.Neutral.Contains(Tokens[end + 1].Key))
                {
                    end++;
                }

                throw Unknown(start, end);
            }
        }

        private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

        /// <summary>"A Índia passou a China?" põe as duas lado a lado, não soma.</summary>
        private bool Overtakes() => _turnover == 0 && (_countries.Count > 1 || _codes.Count > 1 || _states.Count > 1) && (Take(Words.Overtakes) || Any("passou", "passaram"));

        /// <summary>"Quanto o frete representa na acetona" mistura duas medidas; a participação é sempre de uma só.</summary>
        private void RefuseMixedShare()
        {
            var part = Tokens.FindIndex(token => token.Key is "representa" or "representou" or "pesa" or "pesou");
            var cost = Tokens.FindIndex(token => token.Key is "frete" or "seguro");
            if (cost >= 0 && cost < part)
            {
                throw new NotUnderstoodException("Não calculo quanto o frete ou o seguro representa do valor. Peça os dois juntos, como “frete e valor da acetona”.");
            }
        }

        private NotUnderstoodException Unknown(int start, int end)
        {
            var text = string.Concat(Tokens[start..(end + 1)].Select((token, index) => (index == 0 ? "" : token.Before) + token.Raw));
            var key = string.Join(' ', Tokens[start..(end + 1)].Select(token => token.Key));
            if (Absent(start) is { } absent && (_isMunicipal || !_owner._municipalPlaces.Any(place => City(place.Name) == key)))
            {
                return NoImports(absent.Name);
            }

            if (Chemicals.Others.Contains(Tokens[end].Key) || Chemicals.Others.Contains(Tokens[end].Stem) || CommonWords.Goods.Contains(Tokens[end].Key))
            {
                // "Hidróxido de potássio" e "ácido sulfúrico" são citados por inteiro.
                var first = end;
                while (first > 0 && (Tokens[first - 1].Key is "acido" or "alcool" or "oxido" or "hidroxido" || Chemicals.Others.Contains(Tokens[first - 1].Key) || _owner._productWords.Contains(Tokens[first - 1].Stem)
                    || (first > 1 && Tokens[first - 1].Key == "de" && (Tokens[first - 2].Key is "oxido" or "hidroxido" || Chemicals.Others.Contains(Tokens[first - 2].Key) || _owner._productWords.Contains(Tokens[first - 2].Stem)))))
                {
                    first--;
                }

                if (first <= start)
                {
                    text = string.Concat(Tokens[first..(end + 1)].Select((token, index) => (index == 0 ? "" : token.Before) + token.Raw));
                    return new NotUnderstoodException($"“{Capital(text)}” não está entre os produtos acompanhados.", untracked: first == end ? text : "");
                }
            }

            var (message, unknown) = !_isMunicipal && _owner._municipalPlaces.Any(place => City(place.Name) == key)
                ? ($"Para um município, pergunte por “cidade de {text}”.", "")
                : (Tokens[start..(end + 1)].TrueForAll(token => CommonWords.Knows(token.Key)) ? $"Não sei responder com “{text}”." : $"Não reconheci “{text}”.", text);
            return new NotUnderstoodException(message, unknown);
        }

        // Regiões e exclusões

        private static bool IsTime(Dimension? by) => by is Dimension.Month or Dimension.Year or Dimension.Quarter or Dimension.Semester;

        private int SaidRegions(Dimension dimension) => _regions.Count(region => region.Dimension == dimension);

        private static NotUnderstoodException MixedSides() => new("Compare países com países e continentes com continentes.");

        /// <summary>Duas ou mais regiões ditas se comparam como continentes ou regiões, não país a país.</summary>
        private Dimension? SideBySide(Dimension dimension) => SaidRegions(dimension) + FilterOf(dimension)!.Count < 2 || SaidRegions(dimension) == 0 ? null
            : dimension == Dimension.Country ? Dimension.Continent : Dimension.Region;

        /// <summary>"Europa contra China" ou "União Europeia contra Europa" se sobrepõem: não são dois lados.</summary>
        private void RefuseMixedSides(Dimension by)
        {
            var area = by == Dimension.Continent ? Dimension.Country : by == Dimension.Region ? Dimension.State : (Dimension?)null;
            if (area is { } dimension && (FilterOf(dimension)!.Count > 0 || !_regions.TrueForAll(region => region.Dimension != dimension || Regions.IsContinent(region.Region) || Regions.IsBrazilian(region.Region))))
            {
                throw MixedSides();
            }
        }

        private void RefuseShareOfPart(QuestionKind kind, IReadOnlyDictionary<Dimension, Cut> cuts, IReadOnlyList<Exclusion> kept)
        {
            if (kind == QuestionKind.Share && (_without.Count + _except.Count > 0 || kept.Count > 0 || cuts.Values.Any(cut => cut.Without.Count > 0)
                || (SaidRegions(Dimension.Country) > 0 && _countries.Count > 0) || (SaidRegions(Dimension.State) > 0 && _states.Count > 0)))
            {
                throw new NotUnderstoodException("Só calculo a participação no total.");
            }
        }

        /// <summary>Guarda um filtro lido. Só depois de ler todos se sabe o que uma exclusão alcança.</summary>
        private void Mentioned(Dimension dimension, int start, int end)
        {
            _mentions.Add(new Mention(dimension, start, end, [.. _found]));
            _found.Clear();
            Use(start, end);
        }

        private Mention RegionMention(string region, int start, int end) => Regions.IsBrazilian(region)
            ? new Mention(Dimension.State, start, end, Regions.StatesOf(region), region)
            : new Mention(Dimension.Country, start, end, [.. _owner._countries.Select(country => country.Name).Where(country => Regions.Contains(region, country))], region);

        private void ReadRegions()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (_used[index] || Tokens[index].Key[0] != '@')
                {
                    continue;
                }

                // "Do nordeste da China" pode ser um pedaço da China; "para o nordeste, da China" não.
                var name = Tokens[index].Key[1..];
                var part = index + 2 < Tokens.Count && Tokens[index + 1].Key is "de" or "do" or "da" or "dos" && (Tokens[index + 2].Key[0] == '@' || _used[index + 2] || _owner._countries.Any(country => country.Words[0] == Tokens[index + 2].Stem));
                if (Regions.IsBrazilian(name) && ((part && !SearchText.Key(Tokens[index].Raw).EndsWith("brasil", StringComparison.Ordinal) && !Tokens[..index].Exists(token => token.Key is "para" or "pra" or "pro")) || (index + 1 < Tokens.Count && Tokens[index + 1].Key[0] == '@')))
                {
                    throw Unknown(index, index);
                }

                _mentions.Add(RegionMention(name, index, index + 1));
                Use(index, index + 1);
            }
        }

        /// <summary>Separa o que entra do que sai: "acetona sem a China nem a Índia para São Paulo".</summary>
        private void Settle()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (_used[index] || !IsExclusion(index))
                {
                    continue;
                }

                var writes = Words.Writes.Contains(Tokens[index].Key);
                var (position, end, last) = (index + 1, 0, (Dimension?)null);
                List<Mention> run = [];
                List<Mention>? combination = null;
                var clause = false;
                while (position < Tokens.Count)
                {
                    if (_mentions.Find(mention => mention.Start == position) is { } mention)
                    {
                        var between = end == 0 ? [] : Tokens[end..position];
                        var adds = between.Exists(token => token.Key is "e" or "nem" or "ou");
                        if (last is not null && last != mention.Dimension && !adds)
                        {
                            if ((last != Dimension.Product && !clause) || Tokens[end..(position + 1)].Exists(token => token.Before.Contains(',')))
                            {
                                // "Sem a China de acetona" e "sem acetona, da China": o segundo é o assunto, não o que sai.
                                break;
                            }

                            // "Sem acetona da China" tira só essa combinação; "sem acetona e MEK da China", as duas.
                            if (combination is null)
                            {
                                _without.RemoveAll(run.Contains);
                                _except.Add(combination = [.. run]);
                            }

                            combination.Add(mention);
                        }
                        else if (combination is not null && combination.Exists(part => part.Dimension == mention.Dimension) && last == mention.Dimension)
                        {
                            combination.Add(mention);
                        }
                        else
                        {
                            (run, combination) = (last == mention.Dimension ? [.. run, mention] : [mention], null);
                            _without.Add(mention);
                        }

                        _mentions.Remove(mention);
                        (position, end, last) = (mention.End, mention.End, mention.Dimension);
                        continue;
                    }

                    if (end == 0 && Tokens[position].Key == "que")
                    {
                        // "Sem o que veio da China para São Paulo": a frase inteira diz o que sai.
                        clause = true;
                    }

                    if (end > 0 && RelativeEnd(position, clause) is { } relative)
                    {
                        // "A acetona que veio da China" é a acetona da China.
                        position = relative;
                        continue;
                    }

                    var word = Tokens[position].Key;
                    var joins = word == "tambem" || (end == 0 ? writes || Tokens[index].Key is "menos" ? word is "o" or "a" or "os" or "as" || (position > index + 1 && word is "de" or "do" or "da" or "dos" or "das") : Words.WithoutFillers.Contains(word)
                        : word is "e" or "nem" or "ou" or "o" or "a" or "os" or "as" or "de" or "do" or "da" or "dos" or "das");
                    if (_used[position] || !joins)
                    {
                        break;
                    }

                    position++;
                }

                if (end == 0)
                {
                    continue;
                }

                // As palavras da exclusão já cumpriram seu papel: "menos" não pede o menor e "países" não pede uma lista.
                _opensWithout |= index == 0;
                for (var spent = index; spent < end; spent++)
                {
                    Tokens[spent] = Tokens[spent] with { Key = "@" };
                }

                Use(index, end);
                index = end - 1;
            }

            foreach (var mention in _mentions)
            {
                if (mention.Region.Length > 0)
                {
                    _regions.Add(mention);
                    continue;
                }

                foreach (var value in mention.Values)
                {
                    Add(FilterOf(mention.Dimension)!, value);
                }
            }

            _productsSaid = _mentions.Count(mention => mention.Dimension == Dimension.Product);
        }

        private bool IsExclusion(int index)
        {
            var word = Tokens[index].Key;
            var before = index > 0 ? Tokens[index - 1].Key : "";
            var next = index + 1 < Tokens.Count ? Tokens[index + 1].Key : "";
            return word switch
            {
                "fora" => next is "o" or "a" or "os" or "as" or "do" or "da" or "dos" or "das" or "de" || Names(index + 1) is not null,
                "nao" => before is "que" or "e" or "mas" || Names(index + 1) == Dimension.Country,
                "menos" => Subtracts(index, before, next),
                _ => Words.Without.Contains(word),
            };
        }

        /// <summary>"E com a China?" depois de "sem a China" desfaz a exclusão; não pede só a China.</summary>
        private Selection Restored(Selection before, Dictionary<Dimension, Cut> cuts)
        {
            var municipal = before.Base == ImportBase.Municipal;
            foreach (var (dimension, cut) in cuts.ToArray())
            {
                var said = FilterOf(dimension)!;
                var regions = _regions.FindAll(region => region.Dimension == dimension);
                string[] names = [.. said.Select(value => NameOf(dimension, value, municipal)).Concat(regions.Select(region => region.Region)).Distinct(StringComparer.Ordinal)];
                if (names.Length == 0 || names.Except(cut.Without, StringComparer.Ordinal).Any())
                {
                    continue;
                }

                string[] without = [.. cut.Without.Except(names, StringComparer.Ordinal)];
                var earlier = dimension switch { Dimension.Product => before.Codes, Dimension.Country => before.Countries, Dimension.State => before.States, _ => before.Places };
                IReadOnlyList<string> values = without.Length + cut.Of.Count == 0 ? [] : [.. earlier.Union(said, StringComparer.Ordinal).Union(regions.SelectMany(region => region.Values), StringComparer.Ordinal)];
                before = dimension switch
                {
                    Dimension.Product => before with { Codes = values },
                    Dimension.Country => before with { Countries = values },
                    Dimension.State => before with { States = values },
                    _ => before with { Places = values },
                };
                cuts.Remove(dimension);
                if (values.Count > 0)
                {
                    cuts[dimension] = new Cut(cut.Of, without);
                }

                said.Clear();
                _regions.RemoveAll(region => region.Dimension == dimension);
            }

            return before;
        }

        private static string NameOf(Dimension dimension, string value, bool municipal) => dimension switch
        {
            Dimension.Product => municipal ? $"SH4 {value}" : ImportCatalog.ProductName(value, value),
            Dimension.Place => Application.ImportOperations.PlaceName(value),
            _ => value,
        };

        private Dimension? Names(int index) => _mentions.Find(mention => mention.Start == index)?.Dimension;

        /// <summary>"Qual país vendeu menos acetona" e "quem vendeu menos, a China ou a Índia" ordenam; "acetona menos a China" subtrai.</summary>
        private bool Subtracts(int index, string before, string next)
        {
            if (index + 1 >= Tokens.Count || Tokens[index + 1].Before.Trim().Length > 0)
            {
                return false;
            }

            if (Tokens[index].Before.Contains(',') && next is "o" or "a" or "os" or "as" && Names(index + 2) is not null && !Any("ou"))
            {
                // "Quantos países venderam, menos o estireno": a vírgula separa a exclusão do verbo.
                return true;
            }

            var acts = Words.Subject.Contains(before) || Words.Sells.Contains(before) || Words.Company.Contains(before) || before is "que" or "quem" or "exportou" or "exportaram" or "exporta" or "forneceu" or "forneceram" or "veio" or "vieram" or "ou" or "trouxe" or "recebeu" or "receberam" or "custou";
            var article = next is "o" or "a" or "os" or "as";
            var origin = Names(article ? index + 2 : index + 1) == Dimension.Country;

            // "O volume importado menos Taiwan": o particípio não vende, então não há o que ordenar.
            acts &= !(origin && before is "importado" or "importada" or "importados" or "importadas");
            return acts ? article && origin && !Any("ou")
                : article || origin || Any("tudo", "todos", "todas") || !(Any(Words.Listing) || Any("mais") || Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key)));
        }

        /// <summary>Junta os filtros ditos aos que já valiam e traduz regiões e exclusões em listas de valores.</summary>
        private (Selection Selection, IReadOnlyDictionary<Dimension, Cut> Cuts) Filtered(Selection before, IReadOnlyDictionary<Dimension, Cut> named)
        {
            var municipal = before.Base == ImportBase.Municipal;
            var cuts = new Dictionary<Dimension, Cut>(named);
            IReadOnlyList<string> Values(Dimension dimension, IReadOnlyList<string> values) =>
                dimension == Dimension.Product && municipal ? [.. values.Select(code => code[..4]).Distinct(StringComparer.Ordinal)] : values;
            string[] Names(Dimension dimension, IReadOnlyList<string> values) =>
                [.. values.Select(value => NameOf(dimension, value, municipal)).Distinct(StringComparer.Ordinal)];
            IReadOnlyList<string> Resolve(Dimension dimension, IReadOnlyList<string> earlier)
            {
                var said = Values(dimension, FilterOf(dimension)!);
                var regions = _regions.FindAll(region => region.Dimension == dimension);
                var without = _without.FindAll(mention => mention.Dimension == dimension);
                if (said.Count + regions.Count + without.Count == 0)
                {
                    return earlier;
                }

                cuts.TryGetValue(dimension, out var cut);
                var starts = said.Count + regions.Count > 0;
                var values = starts ? said.Union(regions.SelectMany(region => region.Values), StringComparer.Ordinal).ToArray() : earlier.Count > 0 ? earlier : All(dimension, municipal);
                if (starts && values.Count == 0)
                {
                    throw new NotUnderstoodException($"A base não tem países desta região: {string.Join(", ", regions.Select(region => region.Region))}.");
                }

                var simple = starts ? regions.Count == 0 : earlier.Count > 0 && cut is null;
                string[] of = starts ? [.. regions.Select(region => region.Region).Concat(Names(dimension, said)).Distinct(StringComparer.Ordinal)] : [.. cut?.Of ?? []];
                string[] names = [.. (starts ? [] : cut?.Without ?? []).Concat(without.SelectMany(mention => mention.Region.Length > 0 ? [mention.Region] : Names(dimension, Values(dimension, mention.Values)))).Distinct(StringComparer.Ordinal)];
                values = [.. values.Except(without.SelectMany(mention => Values(dimension, mention.Values)), StringComparer.Ordinal)];
                if (values.Count == 0)
                {
                    throw new NotUnderstoodException("Não sobra nada depois dessa exclusão.");
                }

                if (values.Count > Selection.MaximumValues && without.Count > 0)
                {
                    throw new NotUnderstoodException("São locais demais para excluir. Diga só os que devem entrar.");
                }

                cuts.Remove(dimension);
                if (!simple)
                {
                    cuts[dimension] = new Cut(of, names);
                }

                return values;
            }

            var selection = before with
            {
                Codes = Resolve(Dimension.Product, before.Codes),
                Countries = Resolve(Dimension.Country, before.Countries),
                States = Resolve(Dimension.State, before.States),
                Places = Resolve(Dimension.Place, before.Places),
            };
            return (selection, cuts);
        }

        private IReadOnlyList<string> All(Dimension dimension, bool municipal) => dimension switch
        {
            Dimension.Product => municipal ? [.. _owner._catalog.Headings] : [.. _owner._catalog.Codes],
            Dimension.Country => [.. _owner._countries.Select(country => country.Name)],
            Dimension.State => _owner._stateCodes,
            _ => [.. (municipal ? _owner._municipalPlaces : _owner._generalPlaces).Select(place => place.Name)],
        };

        /// <summary>O que uma soma por região pode ter contado de outro jeito, ou deixado de contar.</summary>
        private string RegionNotice(IReadOnlyDictionary<Dimension, Cut> cuts, Dimension? by)
        {
            string[] regions = cuts.TryGetValue(Dimension.Country, out var cut) ? [.. cut.Of.Concat(cut.Without).Where(name => _owner._countries.All(country => country.Name != name))] : [];
            if (regions.Length == 0 && by != Dimension.Continent)
            {
                return "";
            }

            var unplaced = _owner._countries.Select(country => country.Name).Where(country => !Regions.Knows(country)).ToArray();
            var disputed = _owner._countries.Any(country => country.Name == Regions.Disputed) && (by == Dimension.Continent || regions.Any(name => name is "Europa" or "Oriente Médio"));
            return string.Join(' ', new[]
            {
                disputed ? "A Turquia conta como Europa." : "",
                unplaced.Length == 0 ? "" : $"Sem continente definido: {string.Join(", ", unplaced)}.",
            }.Where(text => text.Length > 0));
        }

        /// <summary>"América do Sul" e "Oriente Médio" viram uma palavra só, antes que "sul" e "médio" sejam lidos por conta própria.</summary>
        private void JoinRegions()
        {
            string At(int index) => index >= 0 && index < Tokens.Count ? Tokens[index].Key : "";
            for (var index = 0; index < Tokens.Count; index++)
            {
                var (said, name) = Regions.Phrases.FirstOrDefault(phrase => phrase.Said.Select((word, offset) => At(index + offset) == word).All(match => match));
                if (said is null || (said is ["africa"] && At(index + 1) == "do" && At(index + 2) == "sul") || (name == "África" && At(index - 1) is "centro" or "sul"))
                {
                    continue;
                }

                var (start, end) = (index, index + said.Length);
                var before = At(start - 1) is "de" or "do" or "da" ? start - 2 : start - 1;
                var titled = At(before) is "regiao" or "regioes" or "continente" or "bloco";
                var national = At(end) is "do" && At(end + 1) is "brasil" or "pais";
                if (name is "Sul" or "Norte" && !titled && !national && !(At(start - 1) is "no" or "ao" or "pro") && !(At(start - 1) == "o" && At(start - 2) is "para" or "pra")
                    && !(At(start - 1) == "do" && At(start - 2) is "estado" or "estados" or "ufs" or "porto" or "portos")
                    && !(At(start - 1) == "o" && At(start - 2) == "e" && start == 2 && end == Tokens.Count))
                {
                    // "Coreia do Norte" e "Paranaguá do Sul" não são regiões.
                    continue;
                }

                start = titled ? before : start;
                end = national && Regions.IsBrazilian(name) ? end + 2 : end;
                var raw = string.Concat(Tokens[start..end].Select((token, offset) => (offset == 0 ? "" : token.Before) + token.Raw));
                var joined = new Token(raw, "@" + name, Tokens[start].Before);
                Tokens.RemoveRange(start, end - start);
                Tokens.Insert(start, joined);
                index = start;
            }
        }

        /// <summary>"Primeiro e segundo trimestre", "o segundo trimestre foi melhor que o primeiro": o trimestre vale para os dois.</summary>
        private void SpreadParts()
        {
            var unit = Enumerable.Range(1, Math.Max(0, Tokens.Count - 1)).Where(index => Tokens[index].Key is "trimestre" or "trimestres" or "semestre" or "semestres" && Words.Ordinals.ContainsKey(Tokens[index - 1].Key)).Select(index => Tokens[index]).FirstOrDefault();
            if (unit is null)
            {
                return;
            }

            for (var index = Tokens.Count - 1; index >= 0; index--)
            {
                if (!Words.Ordinals.ContainsKey(Tokens[index].Key))
                {
                    continue;
                }

                if (index + 1 < Tokens.Count && Tokens[index + 1].Key is "trimestres" or "semestres")
                {
                    Tokens[index + 1] = Tokens[index + 1] with { Key = Tokens[index + 1].Key[..^1] };
                }
                else if (index + 1 >= Tokens.Count || Tokens[index + 1].Key is "e" or "com" or "x" or "contra" or "versus" or "vs" or "foi" or "ou" or "de" or "do" or "em")
                {
                    Tokens.Insert(index + 1, new Token("", unit.Key.TrimEnd('s'), ""));
                }
            }
        }

        // Períodos

        private IReadOnlyList<MonthRange> ReadPeriods()
        {
            var spans = new List<Span>();
            var ranges = new List<(int Position, MonthRange Range)>();
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (_used[index])
                {
                    continue;
                }

                if (RelativePeriod(index) is { } relative)
                {
                    if (relative.Range is { } range)
                    {
                        if (OpensSince(index) && range.Start <= _owner._coverage.End)
                        {
                            // "Desde o ano passado" vai até o último mês da base.
                            range = new MonthRange(range.Start, _owner._coverage.End);
                        }

                        ranges.Add((index, range));
                    }

                    // Um período pode ser só indicado por uma palavra que ainda tem outro papel, como "preço".
                    if (relative.Next > index)
                    {
                        Use(index, relative.Next);
                        index = relative.Next - 1;
                    }

                    continue;
                }

                if (ReadPoint(index) is not { } from)
                {
                    continue;
                }

                var next = from.Next;
                Point? to = null;
                if (next < Tokens.Count)
                {
                    var link = Tokens[next];
                    var ranged = link.Key is "a" or "ate" || (link.Key == "e" && Tokens[..index].Exists(token => token.Key == "entre"));

                    // "diferença entre agosto e setembro", "variou de janeiro a setembro": são duas pontas, não um intervalo.
                    // Já "jan a set 2026 contra jan a set 2025" tem dois intervalos, e em "compare a China com a Índia de 2023 a 2025" o que se compara são os países.
                    ranged &= !ComparesPoints() || Enumerable.Range(0, Tokens.Count).Count(position => Words.Months.ContainsKey(Tokens[position].Key) && !IsRio(position)) > 2
                        || _countries.Count + SaidRegions(Dimension.Country) > 1 || _states.Count + SaidRegions(Dimension.State) > 1 || _places.Count > 1 || _productsSaid > 1;
                    var dashed = link.Before.Trim() is "-" or "–" or "—";
                    to = dashed ? ReadPoint(next) : ranged ? ReadPoint(SkipArticles(next + 1)) : null;
                }

                var since = index > 0 && (Tokens[index - 1].Key == "desde" || (index > 1 && Tokens[index - 2].Key == "partir"));
                var until = to is null && index > 0 && Tokens[index - 1].Key == "ate";
                if (until && from is { Number: not null, Year: null })
                {
                    // "até junho" começa em janeiro do mesmo ano.
                    var last = Single(from, null).End;
                    ranges.Add((index, new MonthRange(new Month(last.Year, 1), last)));
                    Use(index, next);
                    index = next - 1;
                    continue;
                }

                spans.Add(until ? new Span(new Point(null, _owner._coverage.Start.Year, 0), from) : new Span(from, to, since && to is null));
                ranges.Add((index, null!));
                next = to?.Next ?? next;
                Use(index, next);
                index = next - 1;
            }

            var resolved = Resolve(spans);
            var used = 0;
            var periods = ranges.OrderBy(item => item.Position).Select(item => item.Range ?? resolved[used++]).Distinct().OrderBy(range => range.End.Index).ThenBy(range => range.Start.Index).ToList();
            if (periods.Count == 0 && Any("atual", "atualmente", "atuais", "hoje", "agora") && Tokens[0].Key != "agora")
            {
                periods.Add(Recent(1));
            }

            // "o preço agora comparado com janeiro": o outro lado é o último mês publicado.
            if (periods.Count == 1 && _reference == Reference.None && Any(Words.Compare) && Any("atual", "atualmente", "agora", "hoje") && periods[0].Count == 1 && periods[0] != Recent(1))
            {
                periods.Add(Recent(1));
            }

            // "O preço em relação a 2024": o outro lado é o ano em andamento.
            if (periods.Count == 1 && _reference == Reference.None && ranges is [var only] && only.Position > 1 && Tokens[only.Position - 1].Key is "a" or "ao" && Tokens[only.Position - 2].Key == "relacao"
                && periods[0] is { Count: 12, Start.Number: 1 } && periods[0].End.Year < _owner._coverage.End.Year)
            {
                periods.Add(Clip(Year(_owner._coverage.End.Year)));
            }

            // "janeiro e fevereiro" é um período só; "janeiro contra março" são dois.
            var compares = ComparesPoints() || Any("x") || (Any("ou") && (Any(Words.Most) || Any(Words.Least)) && !Any("ano", "mes", "trimestre", "semestre"));
            while (!compares && periods.Count > 1 && periods[1].Start.Index <= periods[0].End.Index + 1)
            {
                periods[0] = new MonthRange(periods[0].Start, periods[1].End > periods[0].End ? periods[1].End : periods[0].End);
                periods.RemoveAt(1);
            }

            return periods.Count <= 2 ? periods : throw new NotUnderstoodException("Compare dois períodos por vez.");
        }

        private bool OpensSince(int index)
        {
            while (index > 0 && Words.Articles.Contains(Tokens[index - 1].Key))
            {
                index--;
            }

            return index > 0 && Tokens[index - 1].Key == "desde";
        }

        private bool ComparesPoints() => Any(Words.Compare) || (!SaysEachPeriod() && (Any(Words.Growth) || Any(Words.Decline)))
            || ((Any(Words.Most) || Any(Words.Least) || Any(Words.Best)) && (Contains("que", "em") || Tokens.Zip(Tokens.Skip(1)).Any(pair => pair.Second.Key == "que" && pair.First.Key is "maior" or "menor" or "melhor" or "pior")));

        private List<MonthRange> Resolve(List<Span> spans)
        {
            var result = new List<MonthRange>();
            for (var index = 0; index < spans.Count; index++)
            {
                var span = spans[index];

                // "janeiro e março de 2026": o ano dito por último vale para os anteriores. Já em "setembro com setembro
                // de 2025", o primeiro é o mais recente.
                var year = span.To?.Year ?? span.From.Year ?? spans.Skip(index + 1).Where(later => later.From.Number is null || later.From.Number != span.From.Number).Select(later => later.From.Year ?? later.To?.Year).FirstOrDefault(value => value is not null);
                if (span.To is not { } to)
                {
                    var period = Single(span.From, year);
                    result.Add(Clip(span.Open ? period.Start <= _owner._coverage.End ? new MonthRange(period.Start, _owner._coverage.End) : throw OutOfCoverage(period) : period));
                    continue;
                }

                var end = Single(to, to.Year ?? year);
                var startYear = span.From.Year ?? (span.From.Number is { } first && first > end.End.Number ? end.End.Year - 1 : end.End.Year);
                var start = Single(span.From, startYear);
                result.Add(Clip(start.Start <= end.End ? new MonthRange(start.Start, end.End) : throw new NotUnderstoodException("O período termina antes de começar.")));
            }

            return result;
        }

        private MonthRange Single(Point point, int? year)
        {
            if (point.Number is not { } number)
            {
                return Year(point.Year!.Value);
            }

            // Sem ano, vale a última vez em que esse mês foi publicado.
            var last = _owner._coverage.End;
            var month = new Month(point.Year ?? year ?? (number <= last.Number ? last.Year : last.Year - 1), number);
            return new MonthRange(month, month);
        }

        /// <summary>Um ano em andamento vai até o último mês publicado. Meses pedidos pelo nome não são ajustados.</summary>
        private MonthRange Clip(MonthRange period)
        {
            var coverage = _owner._coverage;
            var clipsEnd = period.End > coverage.End && period.End.Number == 12 && period.Start <= coverage.End && period.Count > 1;
            var clipsStart = period.Start < coverage.Start && period.Start.Number == 1 && period.End >= coverage.Start && period.Count > 1;
            return new MonthRange(clipsStart ? coverage.Start : period.Start, clipsEnd ? coverage.End : period.End);
        }

        private static MonthRange Year(int year) => new(new Month(year, 1), new Month(year, 12));

        private Point? ReadPoint(int index)
        {
            if (index >= Tokens.Count || _used[index])
            {
                return null;
            }

            var token = Tokens[index];
            var next = index + 1 < Tokens.Count ? Tokens[index + 1] : null;
            if (Words.Months.TryGetValue(token.Key, out var named) && !IsTen(index) && !IsRio(index))
            {
                if (next is not null && next.Year > 0)
                {
                    return new Point(named, next.Year, index + 2);
                }

                if (next?.Key is "de" or "do" && index + 2 < Tokens.Count && Tokens[index + 2].Year > 0)
                {
                    return new Point(named, Tokens[index + 2].Year, index + 3);
                }

                if (YearAt(index + 1) is { } said)
                {
                    return new Point(named, said.Year, said.Next);
                }

                return next is not null && (ShortYear(next) ?? SpokenYear(index + 1)) is { } year ? new Point(named, year, index + 2) : new Point(named, null, index + 1);
            }

            if (token.IsNumber && token.Key.Length <= 2 && token.Number is >= 1 and <= 12 && next is not null && next.Joined('/') && (next.Year > 0 || ShortYear(next) is not null))
            {
                return new Point(token.Number, next.Year > 0 ? next.Year : ShortYear(next), index + 2);
            }

            if (token.Year == 0)
            {
                return null;
            }

            return next is not null && next.Joined('-') && next.Key.Length == 2 && next.Number is >= 1 and <= 12
                ? new Point(next.Number, token.Year, index + 2)
                : new Point(null, token.Year, index + 1);
        }

        /// <summary>O janeiro de "Rio de Janeiro".</summary>
        private bool IsRio(int index) => Tokens[index].Key == "janeiro" && index > 1 && Tokens[index - 1].Key == "de" && Tokens[index - 2].Key == "rio";

        /// <summary>O ano dito logo depois de um mês, trimestre ou semestre: "de 2025", "do ano passado", "deste ano".</summary>
        private (int Year, int Next)? YearAt(int position)
        {
            string At(int index) => index < Tokens.Count ? Tokens[index].Key : "";
            if (position >= Tokens.Count)
            {
                return null;
            }

            if (Tokens[position].Year > 0)
            {
                return (Tokens[position].Year, position + 1);
            }

            if (At(position) is "este" or "esse" or "deste" or "desse" or "neste" or "nesse" && At(position + 1) == "ano")
            {
                return (_today.Year, position + 2);
            }

            if (At(position) is not ("de" or "do") || position + 1 >= Tokens.Count)
            {
                return null;
            }

            if (Tokens[position + 1].Year > 0)
            {
                return (Tokens[position + 1].Year, position + 2);
            }

            return At(position + 1) != "ano" ? null : At(position + 2) switch
            {
                "passado" or "anterior" => (_today.Year - 1, position + 3),
                "retrasado" => (_today.Year - 2, position + 3),
                "atual" => (_today.Year, position + 3),
                "de" or "do" when position + 3 < Tokens.Count && Tokens[position + 3].Year > 0 => (Tokens[position + 3].Year, position + 4),
                _ => (_today.Year, position + 2),
            };
        }

        /// <summary>"Jan 25" e "jan 25 a mar 26": depois do mês, dois números são o ano, porque a base não separa dias.</summary>
        private int? SpokenYear(int index) =>
            Tokens[index] is { IsNumber: true, Key.Length: 2, Number: >= 20 and <= 39 } token && (index + 1 == Tokens.Count || Tokens[index + 1].Key is "a" or "ate" or "e" or "x" or "vs" or "com" or "contra")
                ? 2000 + token.Number : null;

        private static int? ShortYear(Token token) =>
            token.Key.Length == 2 && token.IsNumber && (token.Joined('/') || token.Joined('-') || token.Joined('.')) ? token.Number >= 97 ? 1900 + token.Number : 2000 + token.Number : null;

        /// <summary>"dez" também é número: "os dez maiores", "últimos dez meses".</summary>
        private bool IsTen(int index)
        {
            if (Tokens[index].Key != "dez")
            {
                return false;
            }

            var next = index + 1 < Tokens.Count ? Tokens[index + 1].Key : "";
            var before = index > 0 ? Tokens[index - 1].Key : "";
            return before is "top" or "ultimos" or "ultimas" or "os" or "as" || Words.Units.ContainsKey(next) || Words.Most.Contains(next) || Words.Least.Contains(next) || Words.Dimensions.ContainsKey(next);
        }

        private (MonthRange? Range, int Next)? RelativePeriod(int index)
        {
            string At(int position) => position < Tokens.Count ? Tokens[position].Key : "";
            var coverage = _owner._coverage;
            var word = At(index);
            if (word is "ultimo" or "ultimos" or "ultima" or "ultimas")
            {
                var next = index + 1;
                var count = Count(next) is { } number ? number : 1;
                next += Count(next) is null ? 0 : 1;
                if (!Words.Units.TryGetValue(At(next), out var unit))
                {
                    return null;
                }

                // "último trimestre de 2025" é o do fim daquele ano, não o mais recente.
                return unit < 12 && count * unit <= 12 && YearAt(next + 1) is { } of
                    ? (of.Year == coverage.End.Year ? Recent(count * unit) : new MonthRange(new Month(of.Year, 13 - (count * unit)), new Month(of.Year, 12)), of.Next)
                    : (Recent(count * unit), next + 1);
            }

            if (Count(index) is { } amount && At(index + 1) is "ultimo" or "ultimos" or "ultimas" && Words.Units.TryGetValue(At(index + 2), out var size))
            {
                return (Recent(Count(index)!.Value * size), index + 3);
            }

            if (Words.Ordinals.TryGetValue(word, out var ordinal) && At(index + 1) is "trimestre" or "semestre")
            {
                var months = Words.Units[At(index + 1)];
                var said = YearAt(index + 2);
                if (ordinal * months > 12)
                {
                    throw Unknown(index, index + 1);
                }

                // Sem ano, vale o que foi dito para o outro trimestre ou, na falta dele, a última vez que esse foi publicado.
                var start = new Month(said?.Year ?? YearOfOther(index, word) ?? coverage.End.Year, ((ordinal - 1) * months) + 1);
                start = said is null && YearOfOther(index, word) is null && start > coverage.End ? start.Add(-12) : start;
                return (ClipPart(new MonthRange(start, start.Add(months - 1))), said?.Next ?? index + 2);
            }

            // "Os 3 meses anteriores" só dizem um período quando comparados com outro.
            if (Count(index) is { } earlier && Words.Units.TryGetValue(At(index + 1), out var span) && At(index + 2) is "anteriores" or "anterior" && IsReference(index))
            {
                (_reference, _referenceMonths) = (Reference.Preceding, earlier * span);
                return (null, index + 3);
            }

            if (word is "trimestre" or "semestre" && At(index + 1) is "passado" or "anterior")
            {
                if (IsReference(index))
                {
                    (_reference, _referenceMonths) = (Reference.Preceding, Words.Units[word]);
                    return (null, index + 2);
                }

                var length = Words.Units[word];
                var current = new Month(_today.Year, ((_today.Month - 1) / length * length) + 1);
                return (new MonthRange(current.Add(-length), current.Add(-1)), index + 2);
            }

            var recent = word is "este" or "esse" or "neste" or "nesse" or "deste" or "desse" && At(index + 1) is "trimestre" or "semestre";
            if (recent || (word is "trimestre" or "semestre" && (At(index + 1) == "atual" || (index > 0 && At(index - 1) is "do" or "no" && YearAt(index + 1) is null))))
            {
                var length = Words.Units[recent ? At(index + 1) : word];
                var first = new Month(_today.Year, ((_today.Month - 1) / length * length) + 1);
                return (ClipPart(new MonthRange(first, first.Add(length - 1))), recent || At(index + 1) == "atual" ? index + 2 : index + 1);
            }

            if ((word is "mes" or "ano" && At(index + 1) == "que" && At(index + 2) == "vem") || (word is "proximo" or "proximos" or "proxima"))
            {
                var next = new Month(_today.Year, _today.Month).Add(1);
                throw OutOfCoverage(word == "ano" || At(index + 1) == "ano" ? Year(_today.Year + 1) : new MonthRange(next, next));
            }

            if (word == "ano" && At(index + 1) == "retrasado")
            {
                return (Clip(Year(_today.Year - 2)), index + 2);
            }

            if (word is "periodo" && At(index + 1) is "anterior" or "passado")
            {
                _reference = Reference.Preceding;
                return (null, index + 2);
            }

            if (word is "mes" or "ano" && At(index + 1) is "passado" or "anterior")
            {
                var year = word == "ano";
                if (IsReference(index))
                {
                    _reference = year ? Reference.PreviousYear : Reference.PreviousMonth;
                    return (null, index + 2);
                }

                var month = new Month(_today.Year, _today.Month).Add(-1);
                return (year ? Clip(Year(_today.Year - 1)) : new MonthRange(month, month), index + 2);
            }

            if ((word is "este" or "esse" or "neste" or "nesse" or "deste" or "desse" && At(index + 1) is "mes" or "ano") || (word is "mes" or "ano" && At(index + 1) == "atual"))
            {
                var current = new Month(_today.Year, _today.Month);
                return (At(index) == "ano" || At(index + 1) == "ano" ? Clip(Year(_today.Year)) : new MonthRange(current, current), index + 2);
            }

            // "o produto mais importado do ano", "acumulado no ano".
            if (word == "ano" && index > 0 && At(index - 1) is "do" or "no" && !Tokens.Exists(token => token.Year > 0))
            {
                return (Clip(Year(_today.Year)), index + 1);
            }

            if (word is "todo" or "toda" && At(index + 1) is "o" or "a" && At(index + 2) is "periodo" or "historico" or "historia" or "base" or "serie")
            {
                return (coverage, index + 3);
            }

            if (word == "historia")
            {
                return (coverage, index + 1);
            }

            // "o último preço" é o do último mês publicado.
            if (index > 0 && At(index - 1) is "ultimo" or "ultima" && Words.Price.Contains(word))
            {
                return (Recent(1), index);
            }

            if (word == "do" && At(index + 1) is "inicio" or "comeco" && Any("ate") && YearAt(index + 2) is { } opened && opened.Year == coverage.End.Year)
            {
                return (new MonthRange(new Month(opened.Year, 1), coverage.End), opened.Next);
            }

            if (word == "desde" && At(index + 1) is "o" && At(index + 2) is "inicio" or "comeco" && YearAt(index + 3) is { } begun)
            {
                var first = new Month(begun.Year, 1);
                return (first >= coverage.Start && first <= coverage.End ? new MonthRange(first, coverage.End) : throw OutOfCoverage(Year(begun.Year)), begun.Next);
            }

            return word == "desde" && At(index + 1) is "o" && At(index + 2) is "inicio" or "comeco" ? (coverage, index + 3)
                : word == "desde" && At(index + 1) == "sempre" ? (coverage, index + 2) : null;
        }

        /// <summary>"em relação ao ano passado" pede uma referência; "no ano passado" pede o próprio ano.</summary>
        private bool IsReference(int index)
        {
            for (var position = index - 1; position >= 0; position--)
            {
                var key = Tokens[position].Key;
                if (key == "mesmo")
                {
                    // "O mesmo mês do ano passado": o mês é o da pergunta, não uma lista.
                    Use(position, position + 2);
                    return true;
                }

                if (!Words.Articles.Contains(key) && key is not ("periodo" or "mes" or "trimestre" or "semestre"))
                {
                    return key is "relacao" or "comparado" or "comparada" or "comparacao" or "contra" or "versus" or "vs" or "com" or "que" or "x" or "sobre" or "ante";
                }
            }

            return false;
        }

        private MonthRange Recent(int months) => months <= _owner._coverage.Count
            ? EndingAt(_owner._coverage.End, months)
            : throw new NotUnderstoodException($"A base cobre {_owner._coverage.ShortLabel}.");

        private MonthRange EndingAt(Month end, int months)
        {
            var start = Math.Max(_owner._coverage.Start.Index, end.Index - months + 1);
            return new MonthRange(Month.FromIndex(Math.Min(start, end.Index)), end);
        }

        /// <summary>Doze meses ou mais, começando no início de um trimestre ou semestre.</summary>
        private MonthRange WholeParts(int size)
        {
            var end = _owner._coverage.End;
            var start = end.Add(1 - (size == 3 ? DefaultMonths : 2 * DefaultMonths));
            start = start.Add(-((start.Number - 1) % size));
            return new MonthRange(start < _owner._coverage.Start ? _owner._coverage.Start : start, end);
        }

        /// <summary>Um trimestre em andamento vai até o último mês publicado.</summary>
        private MonthRange ClipPart(MonthRange part) => part.Start <= _owner._coverage.End && part.End > _owner._coverage.End ? new MonthRange(part.Start, _owner._coverage.End) : part;

        /// <summary>"Primeiro trimestre contra o segundo de 2025": o ano vale para os dois. Já "primeiro contra o primeiro de 2025" são anos diferentes.</summary>
        private int? YearOfOther(int index, string ordinal) => Enumerable.Range(0, Tokens.Count)
            .Where(other => other != index && Words.Ordinals.ContainsKey(Tokens[other].Key) && Tokens[other].Key != ordinal && other + 1 < Tokens.Count && Tokens[other + 1].Key is "trimestre" or "semestre")
            .OrderBy(other => other < index).Select(other => YearAt(other + 2)?.Year).FirstOrDefault(year => year is not null);

        private static MonthRange BaselineOf(MonthRange period, Reference reference, int expected = 0)
        {
            if (reference == Reference.Preceding && expected > 0 && period.Count != expected)
            {
                // Um trimestre em andamento se compara com os mesmos meses do anterior.
                return period.Count < expected && expected is 3 or 6 && (period.Start.Number - 1) % expected == 0 && period.Start.Index - expected >= Month.First.Index
                    ? period.Shifted(-expected) : throw new NotUnderstoodException("Compare períodos do mesmo tamanho.");
            }

            // Um ano, ou parte dele a partir de janeiro, se compara com os mesmos meses do ano anterior.
            var yearly = reference == Reference.PreviousYear
                || (reference == Reference.None && period.Count > 1 && (period.Count == 12 || (period.Start.Number == 1 && period.Start.Year == period.End.Year)));
            var months = yearly ? -12 : reference == Reference.PreviousMonth ? -1 : -period.Count;
            return period.Start.Index + months >= Month.First.Index ? period.Shifted(months) : throw new NotUnderstoodException("Não há período anterior para comparar.");
        }

        /// <summary>Ano em andamento contra ano inteiro: compara os mesmos meses.</summary>
        private static MonthRange Aligned(MonthRange before, MonthRange current) =>
            before.Count is 3 or 6 && current.Count < before.Count && current.Count > 1 && (before.Start.Number - 1) % before.Count == 0 && (current.Start.Number - 1) % before.Count == 0
                ? new MonthRange(before.Start, before.Start.Add(current.Count - 1))
            : before.Count == 12 && before.Start.Number == 1 && current.Start.Number == 1 && current.Count < 12 && current.Count > 1 && current.Start.Year != before.Start.Year
                ? new MonthRange(before.Start, before.Start.Add(current.Count - 1))
                : before;

        private NotUnderstoodException OutOfCoverage(MonthRange period) => new($"A base não tem {period.ShortLabel}: cobre {_owner._coverage.ShortLabel}.");

        // Filtros

        private void ReadCodes()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                var token = Tokens[index];
                if (_used[index])
                {
                    continue;
                }

                if (token.IsNumber && token.Key.Length == 8)
                {
                    AddCodes(_owner._catalog.Codes.Contains(token.Key) ? [token.Key] : throw new NotUnderstoodException($"O NCM {token.Raw} não é acompanhado."));
                    Mentioned(Dimension.Product, index, index + 1);
                }
                else if (token.IsNumber && token.Key.Length == 4 && _owner._catalog.Headings.Contains(token.Key))
                {
                    AddCodes(_owner._catalog.Codes.Where(code => code.StartsWith(token.Key, StringComparison.Ordinal)));
                    Mentioned(Dimension.Product, index, index + 1);
                }
                else if (Words.Products.TryGetValue(token.Key, out var alias) && _owner._catalog.Codes.Contains(alias))
                {
                    AddCodes([alias]);
                    Mentioned(Dimension.Product, index, index + 1);
                }
                else
                {
                    foreach (var (words, ncm) in _owner._internalProducts)
                    {
                        // Um código só de algarismos precisa ser anunciado; sozinho, é um número qualquer.
                        var announced = index > 0 && Tokens[index - 1].Key is "produto" or "codigo" or "item";
                        if (Matches(index, words) && words.Any(part => part.Any(char.IsAsciiDigit)) && (announced || words.Any(part => part.Any(char.IsAsciiLetter))))
                        {
                            AddCodes([ncm]);
                            Mentioned(Dimension.Product, index, index + words.Length);
                            break;
                        }
                    }
                }
            }
        }

        private void ReadProducts()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (_used[index] || !_owner._productWords.Contains(Tokens[index].Stem))
                {
                    continue;
                }

                // "2-etilexila": o número faz parte do nome.
                var start = index > 0 && Tokens[index].Joined('-') && Tokens[index - 1].Key == "2" ? index - 1 : index;

                var words = new HashSet<string>(StringComparer.Ordinal) { Tokens[index].Stem };
                var end = index + 1;
                for (var next = end; next < Tokens.Count && !_used[next]; next++)
                {
                    if (_owner._productWords.Contains(Tokens[next].Stem))
                    {
                        words.Add(Tokens[next].Stem);
                        end = next + 1;
                    }
                    else if (Tokens[next].Key is "e" or "x" or "ou" || Tokens[next].Before.Contains(',') || (Tokens[next].Key.Length > 1 && !Words.Links.Contains(Tokens[next].Key)))
                    {
                        break;
                    }
                }

                if (words.All(Words.VagueProduct.Contains))
                {
                    continue;
                }

                if (words is { Count: 1 } && words.Contains("petroleo"))
                {
                    // "O preço do petróleo" não é o da resina de petróleo.
                    throw new NotUnderstoodException($"“{Capital(Tokens[index].Raw)}” não está entre os produtos acompanhados.");
                }

                var found = _owner._products.Where(product => words.IsSubsetOf(product.Words)).Select(product => product.Code).ToArray();
                AddCodes(found.Length > 0 ? found : throw Unknown(index, end - 1));
                _asksProducts |= index > 0 && Tokens[index - 1].Key is "qual" or "quais" or "que";
                Mentioned(Dimension.Product, start, end);
                index = end - 1;
            }
        }

        private bool _asksProducts;
        private int _productsSaid;

        private void ReadStates()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (_used[index])
                {
                    continue;
                }

                var token = Tokens[index];
                foreach (var (code, words) in _owner._states)
                {
                    // Sem o acento, "para" é a preposição.
                    if (Matches(index, words) && (words is not ["para"] || token.Raw.Contains('á') || token.Raw.Contains('Á')))
                    {
                        Add(_found, code);
                        Mentioned(Dimension.State, index, index + words.Length);
                        break;
                    }
                }

                var isCode = token.Raw.Length == 2 && SourceLabels.IsStateCode(token.Raw.ToUpperInvariant())
                    && (token.Raw.All(char.IsUpper) ? !_isShouting || !Words.Neutral.Contains(token.Key) : token.Key is "sp" or "rj" or "mg" or "pr" or "sc" or "rs" or "ba" or "es" or "go" or "pe" or "df" or "ms" or "rn" or "pb"
                        || (token.Key is "ce" or "mt" && index > 0 && Tokens[index - 1].Key is "para" or "pra" or "pro" or "no" or "do" or "de" or "em" or "o" or "estado" or "uf"));
                if (!_used[index] && isCode)
                {
                    Add(_found, token.Raw.ToUpperInvariant());
                    Mentioned(Dimension.State, index, index + 1);
                }
            }
        }

        private void ReadCountries()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (_used[index])
                {
                    continue;
                }

                // "o estireno usa" não são os Estados Unidos. Um apelido só vale se a fonte não usar esse nome.
                if (Words.Countries.FirstOrDefault(item => Matches(index, item.Said) && (item.Said is not ["usa"] || Tokens[index].Raw == "USA" || (index > 0 && Tokens[index - 1].Key is "dos" or "nos" or "os")) && !_owner._countries.Any(country => country.Words.SequenceEqual(item.Said))) is { Name: { } name, Said: { } said })
                {
                    Add(_found, _owner._countries.Any(country => country.Name == name) ? name : throw Unknown(index, index + said.Length - 1));
                    Mentioned(Dimension.Country, index, index + said.Length);
                    continue;
                }

                var runs = _owner._countries.Select(country => (country.Name, Full: country.Words.Length, Run: Run(index, country.Words))).Where(item =>
                    item.Run == item.Full || (item.Run > 0 && Tokens[index].Key.Length >= 4 && (item.Run > 1 || !Words.VagueCountry.Contains(Tokens[index].Stem)))).ToArray();
                var longest = runs.Length == 0 ? 0 : runs.Max(item => item.Run);
                var spoken = _owner._spokenCountries.Select(form => (form.Name, End: Spoken(index, form.Words))).Where(item => item.End > 0).ToArray();
                var reach = spoken.Length == 0 ? 0 : spoken.Max(item => item.End) - index;
                if (longest > 0 && Absent(index) is { } absent && absent.End - index > Math.Max(longest, reach))
                {
                    // "Coreia do Norte" não vira Coreia do Sul só porque a base não tem a primeira.
                    throw NoImports(absent.Name);
                }

                if (reach > 0 && (reach > longest || !runs.Any(item => item.Run == longest && item.Run == item.Full)))
                {
                    foreach (var country in spoken.Where(item => item.End == index + reach).Select(item => item.Name))
                    {
                        Add(_found, country);
                    }

                    Mentioned(Dimension.Country, index, index + reach);
                    continue;
                }

                if (longest == 0)
                {
                    continue;
                }

                var best = runs.Where(item => item.Run == longest).ToArray();
                foreach (var country in best.Any(item => item.Run == item.Full) ? best.Where(item => item.Run == item.Full) : best)
                {
                    Add(_found, country.Name);
                }

                Mentioned(Dimension.Country, index, index + longest);
            }
        }

        /// <summary>Fim do nome dito por inteiro, com ou sem "de" no meio; zero se não for ele.</summary>
        private int Spoken(int index, string[] words)
        {
            var position = index;
            for (var word = 0; word < words.Length; word++)
            {
                while (word > 0 && position < Tokens.Count && Tokens[position].Key is "de" or "do" or "da" or "dos" or "das")
                {
                    position++;
                }

                if (position >= Tokens.Count || _used[position] || Tokens[position].Stem != words[word])
                {
                    return 0;
                }

                position++;
            }

            return position;
        }

        private (string Name, int End)? Absent(int index)
        {
            var (name, end) = _owner._absentCountries.Select(form => (form.Name, End: Spoken(index, form.Words))).DefaultIfEmpty().MaxBy(item => item.End);
            return end > 0 ? (name, end) : null;
        }

        private static NotUnderstoodException NoImports(string country) => new($"A base não tem importações desta origem: {country}.");

        private int Run(int index, string[] words)
        {
            var length = 0;
            while (length < words.Length && index + length < Tokens.Count && !_used[index + length] && Tokens[index + length].Stem == words[length])
            {
                length++;
            }

            while (length > 0 && length < words.Length && Words.Links.Contains(words[length - 1]))
            {
                length--;
            }

            return length;
        }

        /// <param name="qualifiedOnly">Primeiro "porto do Rio de Janeiro", para não virar a UF.</param>
        private void ReadPlaces(bool qualifiedOnly)
        {
            var places = _isMunicipal ? _owner._municipalPlaces : _owner._generalPlaces;
            for (var index = 0; index < Tokens.Count; index++)
            {
                var qualifier = Tokens[index].Key is "porto" or "aeroporto" or "alfandega" or "urf" || (_isMunicipal && Words.Municipal.Contains(Tokens[index].Key));
                if (_used[index] || (qualifiedOnly && !qualifier && !(index > 0 && Tokens[index - 1].Key is "por" or "pelo" or "pela" or "em")))
                {
                    continue;
                }

                var words = new HashSet<string>(StringComparer.Ordinal);
                if (qualifier && Tokens[index].Key is "porto" or "aeroporto")
                {
                    words.Add(Tokens[index].Key);
                }

                if (WholePlace(places, qualifier ? index + 1 : index) is { Names.Length: > 0 } whole)
                {
                    Array.ForEach(whole.Names, name => Add(_found, name));
                    var after = whole.End;
                    if (_isMunicipal && after < Tokens.Count && Tokens[after].Key.Length == 2 && whole.Names.Where(name => name.EndsWith(" - " + Tokens[after].Key.ToUpperInvariant(), StringComparison.Ordinal)).ToArray() is { Length: > 0 } inState)
                    {
                        // "Cascavel - PR" não é a do Ceará.
                        _found.Clear();
                        _found.AddRange(inState);
                        after++;
                    }

                    for (var spent = qualifier ? index + 1 : index; spent < after; spent++)
                    {
                        // "Alto Araguaia" não pede o mais alto e "Dois Irmãos" não é um número.
                        Tokens[spent] = Tokens[spent] with { Key = "@" };
                    }

                    Mentioned(Dimension.Place, index, after);
                    index = after - 1;
                    continue;
                }

                if (qualifiedOnly && !qualifier)
                {
                    continue;
                }

                var (end, found) = (0, Array.Empty<string>());
                for (var next = qualifier ? index + 1 : index; next < Tokens.Count && !_used[next]; next++)
                {
                    var token = Tokens[next];
                    if (Words.Links.Contains(token.Key) && token.Key != "e")
                    {
                        continue;
                    }

                    if (token.IsNumber || (Words.Months.ContainsKey(token.Key) && !IsRio(next)) || (Words.Known.Contains(token.Key) && !Words.VaguePlace.Contains(token.Stem) && !qualifier))
                    {
                        break;
                    }

                    words.Add(token.Stem);
                    var candidates = places.Where(place => words.IsSubsetOf(place.Words)).Select(place => place.Name).ToArray();
                    if (candidates.Length == 0)
                    {
                        break;
                    }

                    var said = string.Join(' ', Tokens[(qualifier ? index + 1 : index)..(next + 1)].Select(part => part.Key).SkipWhile(Words.Links.Contains));
                    var exact = candidates.Where(name => City(name) == said).ToArray();
                    if (exact.Length > 0 || !words.All(Words.VaguePlace.Contains) || (words.Count > 1 && candidates.Length == 1))
                    {
                        // "Campinas" não é "Campina Grande"; já "Itajaí", na base geral, reúne o porto e as unidades da cidade.
                        (end, found) = (next + 1, _isMunicipal && exact.Length > 0 ? exact : candidates);
                    }
                }

                if (found.Length == 0 && Tokens[index].Key == "porto" && index + 2 < Tokens.Count && Tokens[index + 1].Key is "de" or "do" or "da" && !_used[index + 2])
                {
                    // Em "porto de Itajaí", a fonte escreve só "ITAJAI".
                    found = [.. places.Where(place => City(place.Name) == Tokens[index + 2].Key && !place.Words.Contains("aeroporto")).Select(place => place.Name)];
                    end = index + 3;
                }

                if (found.Length > 0)
                {
                    foreach (var place in found.Take(Selection.MaximumValues))
                    {
                        Add(_found, place);
                    }

                    while (Words.Links.Contains(Tokens[index].Key))
                    {
                        index++;
                    }

                    Mentioned(Dimension.Place, index, end);
                    index = end - 1;
                }
            }
        }

        /// <summary>O nome inteiro, palavra por palavra. Na base geral só interessa quando parte dele teria outro sentido na pergunta.</summary>
        private (string[] Names, int End) WholePlace((string Name, HashSet<string> Words)[] places, int start)
        {
            while (start < Tokens.Count && Tokens[start].Key is "de" or "do" or "da" or "dos" or "das")
            {
                start++;
            }

            var best = (Names: Array.Empty<string>(), End: 0);
            if (start >= Tokens.Count || _used[start])
            {
                return best;
            }

            var first = Tokens[start].Key;
            foreach (var group in places.Select(place => (place.Name, City: City(place.Name))).Where(place => place.City.StartsWith(first, StringComparison.Ordinal)).GroupBy(place => place.City, StringComparer.Ordinal))
            {
                var words = group.Key.Split(' ');
                var end = start + words.Length;
                if (end > best.End && end <= Tokens.Count && words.Index().All(word => !_used[start + word.Index] && Tokens[start + word.Index].Key == word.Item)
                    && (_isMunicipal || (words.Length > 1 && words.Any(word => word == "e" || Words.Months.ContainsKey(word) || (Words.Known.Contains(word) && !Words.VaguePlace.Contains(Singular(word)) && !Words.Links.Contains(word))))))
                {
                    best = ([.. group.Select(place => place.Name)], end);
                }
            }

            return best;
        }

        /// <summary>Nome do local sem o código e sem a UF.</summary>
        private static string City(string place)
        {
            var name = Application.ImportOperations.PlaceName(place);
            var end = name.LastIndexOf(" - ", StringComparison.Ordinal);
            return string.Join(' ', Split(end > 0 ? name[..end] : name));
        }

        // Medida, dimensão e quantidade

        private Measure? ReadMeasure()
        {
            if (ReadCounting() is { } counted)
            {
                return counted;
            }

            var each = Contains("por", "kg") || Contains("por", "quilo") || Contains("o", "quilo") || Contains("o", "kg") || Contains("no", "quilo") || Contains("no", "kg") || Contains("pelo", "quilo") || Contains("pelo", "kg") || Tokens.Exists(token => token.Joined('/') && token.Key is "kg" or "quilo");
            for (var index = 0; index + 1 < Tokens.Count; index++)
            {
                if (Tokens[index].Key is "1" or "um" or "uma" && Tokens[index + 1].Key is "kg" or "quilo" or "tonelada")
                {
                    Use(index, index + 2);
                    each = true;
                }
            }

            var priced = Take(Words.Price);
            var freight = Take("frete", "fretes");
            var insurance = Take("seguro", "seguros");
            var fob = Take("fob");
            var valued = Take(Words.Value);
            var weighed = Take(Words.Weight);
            var cost = Take(Words.Cost);
            var goods = Any("importacao", "importacoes", "compra", "compras");
            each |= (valued || cost || priced || freight || fob) && Tokens.Zip(Tokens.Skip(1)).Any(pair =>
                pair.First.Key is "o" or "do" or "a" or "da" or "por" or "cada" && pair.Second.Key is "quilo" or "kg" or "tonelada");
            each |= (valued || freight || fob) && Any("medio", "unitario") && !weighed && !Contains("medio", "mensal");
            // "Quanto está o MEK?", "por quanto sai a acetona em dólares?"
            var sold = !goods && !Tokens.Exists(token => Words.Value.Contains(token.Key) && token.Key is not ("dolar" or "dolares" or "usd"))
                && (ContainsAny("quanto", "esta", "ta", "estava", "sai", "saiu") || ContainsAny("quanto", "fica", "ficou") || ContainsAny("por", "quanto")) && _codes.Count > 0;
            return freight ? each || priced ? Measure.FreightPrice : Measure.Freight
                : insurance ? Measure.Insurance
                : fob ? each || priced ? Measure.FobPrice : Measure.Fob
                : priced || each ? Measure.Price
                : cost ? goods || Any("total") ? Measure.Value : Measure.Price
                : weighed ? Measure.Weight
                : valued && !sold ? Measure.Value
                : sold ? Measure.Price : null;
        }

        /// <summary>
        /// "Número de importações" conta registros e "número de países" conta países. "Quantidade de acetona" é peso.
        /// </summary>
        private Measure? ReadCounting()
        {
            // "Mais importações em número", "mais registros".
            if (Contains("em", "numero") || Tokens.Zip(Tokens.Skip(1)).Any(pair => pair.First.Key is "mais" or "menos" && pair.Second.Key is "registro" or "registros"))
            {
                Take("numero");
                return Measure.Records;
            }

            for (var index = 0; index < Tokens.Count; index++)
            {
                var asked = Tokens[index].Key is "quantos" or "quantas";
                if (!asked && Tokens[index].Key is not ("numero" or "quantidade"))
                {
                    continue;
                }

                var next = index + 1;
                while (!asked && next < Tokens.Count && Tokens[next].Key is "de" or "total" or "medio" or "media")
                {
                    next++;
                }

                if (next >= Tokens.Count || (!asked && Tokens[next - 1].Key != "de"))
                {
                    continue;
                }

                // "Quantidade de importação", no singular, ainda é peso.
                var word = Tokens[next].Key;
                if ((Words.Records.Contains(word) || word is "vezes" or "entrada" or "entradas" or "chegada" or "chegadas") && (Tokens[index].Key != "quantidade" || word[^1] == 's'))
                {
                    Use(index, index + 1);
                    return Measure.Records;
                }

                if (asked || Words.ListedDimensions.Contains(word) || word is "meses" or "anos")
                {
                    _counts = !Words.Weight.Contains(word);
                    if (!asked)
                    {
                        Use(index, index + 1);
                    }
                }
            }

            return null;
        }

        /// <summary>"No ano de 2025", "no mês de março" e "do NCM 29141100" dizem o recorte; não pedem uma lista por ano, mês ou produto.</summary>
        private bool NamesValue(int index)
        {
            var next = index + 1 < Tokens.Count && Tokens[index + 1].Key is "de" or "do" or "da" ? index + 2 : index + 1;

            // "Por produto e ano de 2023 a 2025" pede uma coluna por ano.
            var separates = index > 0 && (Tokens[index - 1].Key is "por" or "cada" || (index > 1 && Tokens[index - 1].Key == "e" && Words.Dimensions.ContainsKey(Tokens[index - 2].Key)));
            return next < Tokens.Count && _used[next] && Tokens[index].Key switch
            {
                "ano" or "mes" when separates => false,
                "ano" => Tokens[next].Year > 0,
                "mes" => Words.Months.ContainsKey(Tokens[next].Key),
                "ncm" or "codigo" or "numero" => Tokens[next].IsNumber && Tokens[next].Year == 0,

                // "Para o estado de São Paulo".
                "estado" or "uf" => _states.Count > 0 && !(index > 0 && Tokens[index - 1].Key is "qual" or "que" or "por" or "cada")
                    && _owner._states.Any(state => _states.Contains(state.Code) && (state.Words[0] == Tokens[next].Key || state.Code.Equals(Tokens[next].Key, StringComparison.OrdinalIgnoreCase))),
                _ => false,
            };
        }

        private Dimension? ReadDimension(bool orders)
        {
            if (_sellers || Contains("de", "quem"))
            {
                Take("quem");
                return Dimension.Country;
            }

            if (Contains("quem") && (_turnover != 0 || (_codes.Count > 0 && _countries.Count == 0 && Any("lidera", "lideram", "liderou", "lider", "lideres"))))
            {
                return Dimension.Country;
            }

            if (_turnover != 0 && Any("importar", "comprar", "trazer") && !Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key)) && _codes.Count == 0 && Contains("o", "que"))
            {
                return Dimension.Product;
            }

            if (Contains("quem") && Any("manda", "mandam", "mandou", "mandaram", "envia", "enviam", "enviou", "enviaram", "exportou", "exporta", "exportam", "exportaram", "vendeu", "vende", "vendem", "venderam", "fornece", "fornecem", "forneceu", "forneceram"))
            {
                return Dimension.Country;
            }

            if (orders && (Contains("qual", "periodo") || Contains("que", "periodo") || Contains("qual", "o", "periodo") || Contains("que", "data") || Contains("qual", "data")))
            {
                return Dimension.Month;
            }

            if (Take("onde"))
            {
                // "de onde vem" é a origem; "onde chega" é o porto.
                var arrives = !Contains("de", "onde") && (_countries.Count > 0 || Any("chega", "chegam", "chegou", "chegaram", "entra", "entram", "entrou", "entraram", "desembarca", "desembarcam", "desembarcou", "desembarcaram"));
                return Contains("por", "onde") || (arrives && !Contains("para", "onde")) ? Dimension.Place : Contains("para", "onde") || Contains("pra", "onde") ? Dimension.State : Dimension.Country;
            }

            var named = Tokens.Where((token, index) => !_used[index]).Any(token => Words.Dimensions.ContainsKey(token.Key));
            if (_asksProducts && !named && _codes.Count > 1)
            {
                return Dimension.Product;
            }

            // "o que mais importamos", "o que vem da China".
            if (Contains("o", "que") && !named && _codes.Count == 0)
            {
                return Dimension.Product;
            }

            var lists = orders || Any(Words.Listing);
            Dimension? result = null;
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (_used[index] || !Words.Dimensions.TryGetValue(Tokens[index].Key, out var dimension))
                {
                    continue;
                }

                var listed = lists || Words.ListedDimensions.Contains(Tokens[index].Key) || Contains(Tokens[index].Key, "a", Tokens[index].Key);
                if (dimension is Dimension.Quarter or Dimension.Semester or Dimension.Continent or Dimension.Region)
                {
                    // Uma palavra destas sem papel na pergunta não pode ser ignorada: "importações da região".
                    dimension = !listed ? throw Unknown(index, index) : dimension == Dimension.Region && Any("mundo") ? Dimension.Continent : dimension;
                }

                Use(index, index + 1);
                result ??= listed ? dimension : null;
            }

            return result;
        }

        private int? ReadRows()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (_used[index] || Count(index) is not { } count)
                {
                    continue;
                }

                var before = index > 0 ? Tokens[index - 1].Key : "";
                var next = index + 1 < Tokens.Count ? Tokens[index + 1].Key : "";
                var lists = before is "top" || before is "maiores" or "menores" or "principais" || Words.Most.Contains(next) || Words.Least.Contains(next) || Words.Best.Contains(next)
                    || next is "primeiros" or "primeiras" || Words.Dimensions.ContainsKey(next);
                if (!lists || (count == 1 && !Tokens[index].IsNumber))
                {
                    continue;
                }

                if (count is < 1 or > ImportQuestion.MaximumRows)
                {
                    throw new NotUnderstoodException($"Listo até {ImportQuestion.MaximumRows} itens.");
                }

                Use(index, next is "primeiros" or "primeiras" ? index + 2 : index + 1);
                return count;
            }

            return null;
        }

        // Palavras

        private int? Count(int index) => index >= Tokens.Count ? null
            : Tokens[index].IsNumber && Tokens[index].Key.Length <= 3 ? Tokens[index].Number
            : Words.Numbers.TryGetValue(Tokens[index].Key, out var number) ? number : null;

        private int SkipArticles(int index)
        {
            while (index < Tokens.Count && Tokens[index].Key is "o" or "a" or "mes" or "ano" or "de")
            {
                index++;
            }

            return index;
        }

        private void AddCodes(IEnumerable<string> codes)
        {
            foreach (var code in codes)
            {
                Add(_found, code);
            }
        }

        private static void Add(List<string> values, string value)
        {
            if (!values.Contains(value))
            {
                values.Add(value);
            }
        }

        private void Use(int start, int end) => Array.Fill(_used, true, start, end - start);

        private bool Matches(int index, string[] words)
        {
            if (index + words.Length > Tokens.Count)
            {
                return false;
            }

            for (var offset = 0; offset < words.Length; offset++)
            {
                if (_used[index + offset] || Tokens[index + offset].Key != words[offset])
                {
                    return false;
                }
            }

            return words.Length > 0;
        }

        /// <summary>Presença em qualquer lugar, mesmo de palavras já usadas.</summary>
        private bool Any(params string[] words) => Tokens.Exists(token => words.Contains(token.Key));

        private bool Any(HashSet<string> words) => Tokens.Exists(token => words.Contains(token.Key));

        private bool Contains(params string[] sequence) =>
            Enumerable.Range(0, Math.Max(0, Tokens.Count - sequence.Length + 1)).Any(start => sequence.Select((word, offset) => Tokens[start + offset].Key == word).All(match => match));

        private bool ContainsAny(string first, params string[] then) => then.Any(word => Contains(first, word));

        private bool Take(params string[] words) => Take(words.ToHashSet(StringComparer.Ordinal));

        private bool Take(HashSet<string> words)
        {
            var found = false;
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (words.Contains(Tokens[index].Key) && (!_used[index] || !Words.Units.ContainsKey(Tokens[index].Key)))
                {
                    _used[index] = found = true;
                }
            }

            return found;
        }

        /// <summary>"metil etil cetona" é o nome cadastrado como uma palavra só.</summary>
        private void JoinSplitNames()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                for (var count = Math.Min(3, Tokens.Count - index); count > 1; count--)
                {
                    var parts = Tokens.GetRange(index, count);
                    // "só da China" não é soda.
                    if (!parts.Exists(part => Words.Known.Contains(part.Key)) && _owner._productWords.Contains(Singular(string.Concat(parts.Select(part => part.Key)))))
                    {
                        Tokens.RemoveRange(index, count);
                        Tokens.Insert(index, new Token(
                            string.Concat(parts.Select((part, position) => (position == 0 ? "" : part.Before) + part.Raw)), string.Concat(parts.Select(part => part.Key)), parts[0].Before));
                        break;
                    }
                }
            }
        }

        /// <summary>Em "Países Baixos", "países" não pede uma lista e "baixos" não pede o menor.</summary>
        private void JoinHolland()
        {
            for (var index = 0; index + 1 < Tokens.Count; index++)
            {
                if (Tokens[index].Key == "paises" && Tokens[index + 1].Key == "baixos" && !_owner._countries.Any(country => country.Words is ["paises", "baixos"]))
                {
                    Tokens[index] = Tokens[index] with { Raw = $"{Tokens[index].Raw} {Tokens[index + 1].Raw}", Key = "holanda" };
                    Tokens.RemoveAt(index + 1);
                }
            }
        }

        /// <summary>"No mês mais recente", ou "no mês recente", é "no último mês", sem o "mais" que pediria o maior. Já "qual o mês mais recente" é uma pergunta.</summary>
        private void TurnRecent()
        {
            for (var index = 1; index + 1 < Tokens.Count; index++)
            {
                var at = index + (Tokens[index + 1].Key == "mais" ? 2 : 1);
                if (Words.Units.ContainsKey(Tokens[index].Key) && at < Tokens.Count && Tokens[at].Key is "recente" or "recentes"
                    && (Count(index - 1) is not null || Tokens[index - 1].Key is "no" or "do" or "ao" or "nos" or "dos" or "neste" or "nesse"))
                {
                    var (unit, recent) = (Tokens[index], Tokens[at]);
                    Tokens.RemoveRange(index, at + 1 - index);
                    Tokens.InsertRange(index, unit.Key == "ano" ? [unit, recent with { Key = "atual" }] : [recent with { Key = "ultimos" }, unit]);
                }
            }
        }

        private void DropName()
        {
            var name = Tokens.FindIndex(token => SpokenName.Is(token.Key));
            if (name < 0 || Tokens.TrueForAll(token => SpokenName.Is(token.Key) || SpokenName.IsGreeting(token.Key)))
            {
                return;
            }

            if (Tokens.Take(name).All(token => SpokenName.IsGreeting(token.Key)))
            {
                Tokens.RemoveRange(0, name);
            }

            Tokens.RemoveAll(token => SpokenName.Is(token.Key));
            Tokens[0] = Tokens[0] with { Before = "" };
        }

        private void DropOpeners()
        {
            while (Tokens.Count > 1 && Words.Openers.Contains(Tokens[0].Key) && (Tokens[0].Key != "ta" || Words.Continuations.Contains(Tokens[1].Key) || Tokens[1].Before.Contains(',')))
            {
                Tokens.RemoveAt(0);
            }

            if (Tokens.Count > 1 && Words.Switches.Contains(Tokens[0].Key))
            {
                Tokens[0] = Tokens[0] with { Key = "agora" };
            }

            var only = Tokens.FindIndex(token => !Words.Requests.Contains(token.Key));
            if (only > 0 && Tokens[only].Key is "so" or "somente" or "apenas")
            {
                Tokens.RemoveRange(0, only);
            }
        }

        /// <summary>"Comprar abril com março" é "comparar" sem uma letra.</summary>
        private void TurnCompare()
        {
            var index = Tokens.FindIndex(token => token.Key == "comprar");
            bool IsDate(int position) => position < Tokens.Count && (Words.Months.ContainsKey(Tokens[position].Key) || Tokens[position].Year > 0);
            if (index >= 0 && IsDate(index + 1) && Enumerable.Range(index, Tokens.Count - index).Any(position => Tokens[position].Key is "com" or "e" && IsDate(position + 1)))
            {
                Tokens[index] = Tokens[index] with { Key = "comparar" };
            }
        }

        private void FixTypos()
        {
            var municipal = Any(Words.Municipal) ? _owner._municipalWords : [];
            for (var index = 0; index < Tokens.Count; index++)
            {
                var token = Tokens[index];
                if (_owner.Corrected(token.Key, municipal) is { } word)
                {
                    Tokens[index] = token with { Key = word };
                }
                else if (_owner.Glued(token.Key) is { } parts)
                {
                    // "Dachina" é "da China".
                    Tokens[index] = new Token(token.Raw[..parts.Link.Length], parts.Link, token.Before);
                    Tokens.Insert(index + 1, new Token(token.Raw[parts.Link.Length..], parts.Word, " "));
                }
            }
        }
    }

    [GeneratedRegex(@"\b(\d{4})\.(\d{2})\.(\d{2})\b")]
    private static partial Regex FormattedNcm();

    /// <summary>1T26, 3T2025, 2S25.</summary>
    [GeneratedRegex(@"\b([1-4])([TtSs])/?(\d{2}|\d{4})\b")]
    private static partial Regex ShortQuarter();

    /// <summary>"R$", mas não o final de "BR$" ou "US$".</summary>
    [GeneratedRegex(@"(?<!\p{L})[Rr]\$")]
    private static partial Regex Reais();

    [GeneratedRegex(@"\b[Tt][Oo][Pp](\d{1,2})\b")]
    private static partial Regex GluedTop();

    [GeneratedRegex(@"[\p{L}\p{N}]+|%")]
    private static partial Regex RawWord();

    [GeneratedRegex("[a-z0-9]+")]
    private static partial Regex Word();
}
