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
public sealed record Interpretation(ImportQuestion? Question, string Message = "", string Unknown = "", bool Follows = false);

/// <summary>
/// Lê perguntas em português sobre Importações, sem serviço externo. A regra central é não adivinhar: uma
/// palavra desconhecida interrompe a resposta, porque ignorá-la responderia a outra pergunta.
/// </summary>
public sealed partial class QuestionReader
{
    public const int MaximumLength = 300;
    private const int DefaultMonths = 12;
    private const string Help = "Pergunte sobre preço, valor, peso, origem ou destino das importações. Também abro telas e mudo o tema.";

    private readonly MonthRange _coverage;
    private readonly ImportCatalog _catalog;
    private readonly (string Code, HashSet<string> Words)[] _products;
    private readonly HashSet<string> _productWords;
    private readonly (string[] Words, string Ncm)[] _internalProducts;
    private readonly (string Name, string[] Words)[] _countries;
    private readonly (string Code, string[] Words)[] _states;
    private readonly (string Name, HashSet<string> Words)[] _generalPlaces;
    private readonly (string Name, HashSet<string> Words)[] _municipalPlaces;
    private readonly HashSet<string> _vocabulary;
    private readonly HashSet<string> _municipalWords;

    public QuestionReader(MonthRange coverage, ImportCatalog catalog, FilterOptions general, FilterOptions municipal)
    {
        _coverage = coverage;
        _catalog = catalog;
        _products = [.. catalog.Codes.Select(code => (code, Split(ImportCatalog.ProductName(code, code)).Where(IsNameWord).Select(Singular).ToHashSet(StringComparer.Ordinal)))];
        _productWords = [.. _products.SelectMany(product => product.Words)];
        _internalProducts = [.. catalog.Products.Select(item => (Split(item.Product), item.Ncm)).OrderByDescending(item => item.Item1.Length)];
        _countries = [.. general.Countries.Union(municipal.Countries, StringComparer.Ordinal).Select(name => (name, Split(name).Select(Singular).ToArray()))];
        _states = [.. SourceLabels.StateNames.Select(pair => (pair.Value, Split(pair.Key))).OrderByDescending(item => item.Item2.Length)];
        _generalPlaces = Places(general.Places);
        _municipalPlaces = Places(municipal.Places);
        _vocabulary =
        [
            .. Words.Known, .. _productWords, .. _countries.SelectMany(country => country.Words), .. _states.SelectMany(state => state.Words),
            .. _generalPlaces.SelectMany(place => place.Words),
        ];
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
            var reading = new Reading(this, text, today);
            return reading.Tokens.Count == 0 ? new Interpretation(null, "Faça uma pergunta sobre Importações.") : new Interpretation(reading.Build(previous), Follows: reading.Follows);
        }
        catch (NotUnderstoodException exception)
        {
            return new Interpretation(null, exception.Message, exception.Unknown);
        }
    }

    private static (string Name, HashSet<string> Words)[] Places(IReadOnlyList<string> places) =>
        [.. places.Select(place => (place, Split(Application.ImportOperations.PlaceName(place)).Where(word => word.Length > 2 && !word.All(char.IsAsciiDigit)).Select(Singular).ToHashSet(StringComparer.Ordinal)))];

    private static bool IsNameWord(string word) => word.Length > 1 && !Words.Links.Contains(word);

    private static string[] Split(string text) => [.. Word().Matches(SearchText.Key(text)).Select(match => match.Value)];

    /// <summary>Basta para comparar "acetonas" com "acetona"; os dois lados passam pela mesma regra.</summary>
    internal static string Singular(string word) => word.Length > 4 && word[^1] == 's' ? word[..^1] : word;

    private sealed class NotUnderstoodException(string message, string unknown = "") : Exception(message)
    {
        public string Unknown => unknown;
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

    private enum Reference
    {
        None,
        Preceding,
        PreviousMonth,
        PreviousYear,
    }

    /// <summary>Uma leitura. Cada regra marca as palavras que usou; o que sobra decide se a pergunta foi entendida.</summary>
    private sealed class Reading
    {
        private readonly QuestionReader _owner;
        private readonly DateOnly _today;
        private readonly bool _isShouting;
        private readonly bool[] _used;
        private readonly List<string> _codes = [];
        private readonly List<string> _countries = [];
        private readonly List<string> _states = [];
        private readonly List<string> _places = [];
        private readonly bool _isMunicipal;
        private Reference _reference;
        private bool _counts;

        public Reading(QuestionReader owner, string text, DateOnly today)
        {
            _owner = owner;
            _today = today;
            _isShouting = !text.Any(char.IsLower);
            var cleaned = FormattedNcm().Replace(text, "$1$2$3");
            cleaned = ShortQuarter().Replace(cleaned, match =>
                $"{match.Groups[1].Value}o {(match.Groups[2].Value is "T" or "t" ? "trimestre" : "semestre")} de {(match.Groups[3].Length == 2 ? "20" : "")}{match.Groups[3].Value}");
            var end = 0;
            foreach (Match match in RawWord().Matches(cleaned))
            {
                var key = SearchText.Key(match.Value);
                Tokens.Add(new Token(match.Value, Words.Abbreviations.GetValueOrDefault(key, key), cleaned[end..match.Index]));
                end = match.Index + match.Length;
            }

            JoinSplitNames();
            FixTypos();
            JoinHolland();
            TurnRecent();
            TurnCompare();
            DropOpeners();
            _used = new bool[Tokens.Count];
            _isMunicipal = Any(Words.Municipal);
        }

        public List<Token> Tokens { get; } = [];
        public bool Follows { get; private set; }

        public ImportQuestion Build(ImportQuestion? previous)
        {
            RefuseOtherSubjects();
            ReadCodes();
            ReadPlaces(qualifiedOnly: true);
            ReadStates();
            ReadCountries();
            ReadProducts();
            ReadPlaces(qualifiedOnly: false);
            var periods = ReadPeriods();
            var measure = ReadMeasure();

            var compares = Take(Words.Compare);
            var declines = Take(Words.Decline);
            var grows = Take(Words.Growth) || declines;
            RefuseShareChange(grows);
            var evolves = Take(Words.Evolution) || Contains("mes", "a", "mes") || Contains("por", "mes") || Contains("cada", "mes");
            var shares = (Take(Words.Share) | (Any("parte") && !_used[Tokens.FindIndex(token => token.Key == "parte")] && Take("parte"))) && !grows;
            var best = Take(Words.Best);
            var least = Take(Words.Least) || (best && measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice or Measure.Freight);
            var orders = Take(Words.Most) || least || best;
            var standing = Take(Words.Standing);
            var by = ReadDimension(orders || standing);
            RefuseSales(by);
            if (by is null && orders && Any("quando"))
            {
                by = Dimension.Month;
            }

            if (by is null && Any("share") && _codes.Count > 0 && _countries.Count + _states.Count + _places.Count == 0)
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

            if (grows && by is Dimension.Month or Dimension.Year)
            {
                by = periods.Count == 2 ? null : throw new NotUnderstoodException("Ainda não listo variações por mês ou ano.");
            }

            var rows = ReadRows();
            // "nos acetatos" não é "nós"; só o acento distingue.
            var company = Take(Words.Company) || Tokens.Exists(token => token.Raw is "nós" or "Nós" or "NÓS");
            var counts = by is not null && _counts;
            var average = Take(Words.Average) && by is null or Dimension.Month && measure is not (Measure.Price or Measure.FobPrice or Measure.FreightPrice) && !orders && !compares && !grows && !shares;
            var latest = by is null && !orders && ((Any("ultima", "ultimas") && Any(Words.Records)) || Any("quando") || Contains("ultima", "vez"));
            if (by is Dimension.Month or Dimension.Year && !orders && Any("ultima", "ultimas") && Any(Words.Records) && ContainsAny("foi", "a", "as") && (Contains("que", "mes") || Contains("qual", "mes") || Contains("que", "ano") || Contains("qual", "ano")))
            {
                // "Em que mês foi a última importação" pergunta quando foi, não pede a lista dos meses.
                (by, latest) = (null, true);
            }

            latest |= by is null && Any(Words.Records) && (Contains("mais", "recentes") || Contains("mais", "recente"));
            // "qual importação chegou em Santos" pede os registros; "qual a importação de estireno" pede o total.
            var asksRecord = Contains("qual", "importacao") || Contains("quais", "importacoes") || (Any(Words.Show) && Any("importacoes", "compras", "registros", "operacoes", "cargas", "lotes"));
            // "Quanto foi a maior compra" e "o valor da maior importação" são de um registro, não de um total.
            var extremeRecord = Tokens.Zip(Tokens.Skip(1)).Any(pair => pair.First.Key is "maior" or "menor" or "maiores" or "menores" && Words.Records.Contains(pair.Second.Key));
            if (Tokens.Zip(Tokens.Skip(1)).Any(pair => pair.First.Key is "maior" or "menor" && pair.Second.Key is "compra" or "carga" or "lote" or "operacao" or "registro"))
            {
                // "De onde veio a maior compra" pede a origem daquela compra, não a maior origem.
                by = by is Dimension.Month or Dimension.Year ? by : null;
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


            Follows = previous is not null && (Words.Continuations.Contains(Tokens[0].Key) || IsFragment());
            Follows |= previous is not null && (Any("isso", "disso", "nisso", "ele", "ela", "eles", "elas", "dele", "dela", "deles", "delas") || (Words.Compare.Contains(Tokens[0].Key) && Contains(Tokens[0].Key, "com") && _codes.Count == 0));
            var asked = by;

            // "A China é a principal origem?" se responde com a lista inteira, não só com a China.
            var ranked = (orders || standing) && !compares && !grows && !shares && periods.Count < 2;
            if (standing && by is null)
            {
                by = _countries.Count == 1 ? Dimension.Country : _states.Count == 1 ? Dimension.State : _places.Count == 1 ? Dimension.Place : _codes.Count == 1 ? Dimension.Product : Dimension.Country;
            }

            if (ranked && FilterOf(by) is { Count: 1 } own && !Any("onde"))
            {
                own.Clear();
                rows ??= ImportQuestion.MaximumRows;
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
            var many = _countries.Count > 1 ? Dimension.Country : _codes.Count > 1 ? Dimension.Product : _states.Count > 1 ? Dimension.State : _places.Count > 1 ? Dimension.Place : (Dimension?)null;
            var priced = measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice;
            if (priced && _codes.Count > 1)
            {
                many = Dimension.Product;
            }

            // O preço médio de duas origens ou de dois produtos juntos não responde nada.
            var versus = (compares || Any("x") || (Any("ou") && by is null && !orders && !shares && !latest) || (priced && by is null && !orders && !evolves && !latest && !shares)) && !grows && _reference == Reference.None && periods.Count < 2 && many is not null;
            var kind = shares && by is null ? QuestionKind.Share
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
            if (grows && evolves && by is null && periods.Count < 2 && _reference == Reference.None)
            {
                kind = QuestionKind.Evolution;
            }

            if (compares && !grows && !versus && by is Dimension.Country or Dimension.Product or Dimension.State or Dimension.Place && _reference == Reference.None && periods.Count < 2)
            {
                // "compare os países": lado a lado, não contra outro período.
                kind = QuestionKind.Ranking;
            }

            if (versus)
            {
                (by, rows) = (many, rows ?? ImportQuestion.MaximumRows);
            }
            else if (kind == QuestionKind.Ranking && by is null)
            {
                // "O menor preço de 2025" é o de um mês; "a acetona mais barata" é a de uma origem.
                var extreme = priced && (Any(Words.Price) || Any("frete")) && Any("maior", "menor", "maiores", "menores", "maximo", "minimo", "alto", "baixo", "pico") && _countries.Count < 2;
                by = _codes.Count > 1 ? Dimension.Product : extreme || _countries.Count == 1 ? Dimension.Month : Dimension.Country;
            }

            if (Follows && previous is not null)
            {
                return Follow(previous, periods, kind, measure, by, asked, compares, least || declines, orders || grows, rows, company);
            }

            if (kind == QuestionKind.Share && _countries.Count + _states.Count + _places.Count + _codes.Count == 0)
            {
                throw new NotUnderstoodException("Diga de qual origem, produto ou UF é a participação.");
            }

            var period = periods.Count > 0 ? periods[^1] : kind == QuestionKind.Latest || by == Dimension.Year ? _owner._coverage : Recent(_reference == Reference.PreviousMonth ? 1 : DefaultMonths);
            if (kind == QuestionKind.Evolution && period.Count == 1)
            {
                period = EndingAt(period.End, DefaultMonths);
            }

            return Checked(new ImportQuestion
            {
                Kind = kind,
                Measure = measure ?? Measure.Value,
                By = kind is QuestionKind.Ranking or QuestionKind.Count or QuestionKind.Comparison ? by : null,
                Ascending = least || (kind == QuestionKind.Comparison && declines),
                Rows = rows ?? (by == Dimension.Year && !orders ? ImportQuestion.MaximumRows : 5),
                Chronological = kind == QuestionKind.Ranking && by == Dimension.Year && !orders,
                Baseline = kind == QuestionKind.Comparison ? periods.Count == 2 ? Aligned(periods[0], period) : BaselineOf(period, _reference) : null,
                AsksAboutCompany = company,
                AsksAboutSellers = _sellers,
                Selection = new Selection
                {
                    Period = period,
                    Base = _isMunicipal ? ImportBase.Municipal : ImportBase.General,
                    Codes = _isMunicipal ? [.. _codes.Select(code => code[..4]).Distinct(StringComparer.Ordinal)] : _codes,
                    Countries = _countries,
                    States = _states,
                    Places = _places,
                },
            });
        }

        /// <summary>Continuação: o que não foi dito vem da pergunta anterior e aparece no recorte da resposta.</summary>
        private ImportQuestion Follow(
            ImportQuestion previous, IReadOnlyList<MonthRange> periods, QuestionKind kind, Measure? measure, Dimension? by, Dimension? asked, bool compares, bool least, bool orders, int? rows, bool company)
        {
            var before = previous.Selection;
            var municipal = _isMunicipal || before.Base == ImportBase.Municipal;
            var codes = municipal ? [.. _codes.Select(code => code[..4]).Distinct(StringComparer.Ordinal)] : _codes;
            var inherited = municipal && before.Base == ImportBase.General ? [.. before.Codes.Select(code => code[..4]).Distinct(StringComparer.Ordinal)] : before.Codes;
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
                foreach (var (dimension, said, earlier) in new[]
                {
                    (Dimension.Country, _countries, before.Countries), (Dimension.Product, _codes, before.Codes), (Dimension.State, _states, before.States), (Dimension.Place, _places, before.Places),
                })
                {
                    if (said.Count > 0 && earlier.Count > 0)
                    {
                        said.InsertRange(0, earlier.Except(said).ToArray());
                        (kind, by, rows) = (QuestionKind.Ranking, dimension, ImportQuestion.MaximumRows);
                        break;
                    }
                }
            }

            if (asked is not null && kind is QuestionKind.Total or QuestionKind.Ranking or QuestionKind.Comparison && FilterOf(asked) is { Count: 0 })
            {
                // "e por porto?" depois de Santos pede todos os portos.
                (by, before) = (asked, asked switch
                {
                    Dimension.Country => before with { Countries = [] },
                    Dimension.Product => before with { Codes = [] },
                    Dimension.State => before with { States = [] },
                    Dimension.Place => before with { Places = [] },
                    _ => before,
                });
                inherited = asked == Dimension.Product ? [] : inherited;
                kind = kind == QuestionKind.Total ? QuestionKind.Ranking : kind;
            }

            // "E a maior?" depois da menor compra ainda fala de compras, não de países.
            var sameList = kind == QuestionKind.Ranking && asked is null && orders && _countries.Count < 2 && _codes.Count < 2 && previous.Kind is QuestionKind.Records or QuestionKind.Ranking;
            if (kind == QuestionKind.Total || sameList)
            {
                (kind, by) = (previous.Kind, previous.By);
            }

            by ??= kind == previous.Kind ? previous.By : null;
            var selection = before with
            {
                Period = period,
                Base = municipal ? ImportBase.Municipal : ImportBase.General,
                Codes = codes.Count > 0 ? codes : inherited,
                Countries = _countries.Count > 0 ? _countries : before.Countries,
                States = _states.Count > 0 ? _states : before.States,
                Places = _places.Count > 0 ? _places : municipal == (before.Base == ImportBase.Municipal) ? before.Places : [],
            };
            var lone = by switch
            {
                Dimension.Country => selection.Countries.Count,
                Dimension.Product => selection.Codes.Count,
                Dimension.State => selection.States.Count,
                Dimension.Place => selection.Places.Count,
                _ => 0,
            } == 1;
            if (lone)
            {
                (kind, by) = (kind == QuestionKind.Comparison ? kind : QuestionKind.Total, null);
            }

            if (kind == QuestionKind.Evolution && period.Count == 1)
            {
                selection = selection with { Period = EndingAt(period.End, DefaultMonths) };
            }

            var baseline = kind != QuestionKind.Comparison ? null
                : against is not null ? Aligned(against, period)
                : periods.Count == 2 ? Aligned(periods[0], period)
                : _reference != Reference.None ? BaselineOf(period, _reference)
                : periods.Count == 0 && previous.Baseline is not null ? previous.Baseline
                : previous.Baseline is { } old && old == before.Period.Shifted(-12) ? BaselineOf(period, Reference.PreviousYear)
                : BaselineOf(period, Reference.None);
            return Checked(previous with
            {
                Kind = kind,
                Measure = measure ?? previous.Measure,
                By = kind is QuestionKind.Ranking or QuestionKind.Count or QuestionKind.Comparison ? by : null,
                Chronological = previous.Chronological && by == Dimension.Year && !orders,
                Ascending = least || (!orders && kind == previous.Kind && previous.Ascending),
                Rows = rows ?? previous.Rows,
                Baseline = baseline,
                AsksAboutCompany = company || previous.AsksAboutCompany,
                AsksAboutSellers = _sellers || previous.AsksAboutSellers,
                Selection = selection,
            });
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
        private bool IsFragment() => Tokens.Count <= 4 && _codes.Count == 0 && !Any(Words.Subject) && !Any(Words.Records) && !Any("qual", "quais", "quanto", "quantos", "quantas", "quem");

        private void RefuseShareChange(bool grows)
        {
            if (grows && Any("participacao", "participacoes", "fatia", "share"))
            {
                throw new NotUnderstoodException("Ainda não comparo participações entre períodos.");
            }
        }

        /// <summary>"A China vendeu" é importação; "os produtos que mais venderam" são vendas, que a base não tem.</summary>
        private void RefuseSales(Dimension? by)
        {
            if (Any(Words.Sales) || (Any(Words.Sells) && _countries.Count == 0 && !_sellers && by is not Dimension.Country && !Any("pais", "paises", "quem")))
            {
                throw new NotUnderstoodException("A base tem importações, não vendas. Pergunte pelos mais importados.");
            }
        }

        private void RefuseOtherSubjects()
        {
            if (Any(Words.Writes))
            {
                throw new NotUnderstoodException("Eu só consulto. Nada é alterado por aqui.");
            }

            if (Any(Words.OtherSubjects))
            {
                throw new NotUnderstoodException("Por enquanto, só respondo sobre Importações.");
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

            if (Contains("desde", "quando") || (Any("primeira") && Any(Words.Records)) || Contains("quanto", "tempo"))
            {
                throw new NotUnderstoodException("Ainda não sei procurar a primeira importação nem contar o tempo.");
            }

            if (Any(Words.Causes) || (Contains("por", "que") && !Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key))))
            {
                throw new NotUnderstoodException("A base mostra os números, não os motivos.");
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
            return who >= 0 && !(who > 0 && Tokens[who - 1].Key == "de")
                && Tokens.Skip(who + 1).Take(4).Any(token => token.Key is "importou" or "importa" or "importam" or "importaram" or "comprou" or "compra" or "compram" or "compraram" or "recebe" or "recebeu" or "traz" or "trouxe");
        }

        /// <param name="lessIsOrder">"menos" ordena uma lista ("qual país vendeu menos"); fora dela, subtrai.</param>
        private void RefuseExclusions(bool lessIsOrder)
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                if ((!_used[index] && Words.Exclusions.Contains(Tokens[index].Key)) || (Tokens[index].Key == "menos" && !lessIsOrder))
                {
                    throw new NotUnderstoodException("Ainda não sei excluir uma parte. Diga só o que deve entrar.");
                }
            }
        }

        private void RefuseUnknown()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (_used[index] || Words.Neutral.Contains(Tokens[index].Key) || Tokens[index].Key == _extraNeutral || Words.Sellers.Contains(Tokens[index].Key) || Words.Frequent.Contains(Tokens[index].Key))
                {
                    continue;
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

        private NotUnderstoodException Unknown(int start, int end)
        {
            var text = string.Concat(Tokens[start..(end + 1)].Select((token, index) => (index == 0 ? "" : token.Before) + token.Raw));
            var key = string.Join(' ', Tokens[start..(end + 1)].Select(token => token.Key));
            var (message, unknown) = !_isMunicipal && _owner._municipalPlaces.Any(place => City(place.Name) == key)
                ? ($"Para um município, pergunte por “cidade de {text}”.", "")
                : ($"Não reconheci “{text}”.", text);
            return new NotUnderstoodException(message, unknown);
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
                        || _countries.Count > 1 || _states.Count > 1 || _places.Count > 1 || _productsSaid > 1;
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

            // "janeiro e fevereiro" é um período só; "janeiro contra março" são dois.
            var compares = ComparesPoints() || Any("x") || (Any("ou") && (Any(Words.Most) || Any(Words.Least)) && !Any("ano", "mes", "trimestre", "semestre"));
            while (!compares && periods.Count > 1 && periods[1].Start.Index <= periods[0].End.Index + 1)
            {
                periods[0] = new MonthRange(periods[0].Start, periods[1].End > periods[0].End ? periods[1].End : periods[0].End);
                periods.RemoveAt(1);
            }

            return periods.Count <= 2 ? periods : throw new NotUnderstoodException("Compare dois períodos por vez.");
        }

        private bool ComparesPoints() => Any(Words.Compare) || Any(Words.Growth) || Any(Words.Decline)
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

                return next is not null && ShortYear(next) is { } year ? new Point(named, year, index + 2) : new Point(named, null, index + 1);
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

                var start = new Month(said?.Year ?? coverage.End.Year, ((ordinal - 1) * months) + 1);
                return (Clip(new MonthRange(start, start.Add(months - 1))), said?.Next ?? index + 2);
            }

            if (word is "trimestre" or "semestre" && At(index + 1) is "passado" or "anterior")
            {
                if (IsReference(index))
                {
                    _reference = Reference.Preceding;
                    return (null, index + 2);
                }

                var length = Words.Units[word];
                var current = new Month(_today.Year, ((_today.Month - 1) / length * length) + 1);
                return (new MonthRange(current.Add(-length), current.Add(-1)), index + 2);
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

                if (!Words.Articles.Contains(key) && key is not ("periodo" or "mes"))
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

        private static MonthRange BaselineOf(MonthRange period, Reference reference)
        {
            // Um ano, ou parte dele a partir de janeiro, se compara com os mesmos meses do ano anterior.
            var yearly = reference == Reference.PreviousYear
                || (reference == Reference.None && period.Count > 1 && (period.Count == 12 || (period.Start.Number == 1 && period.Start.Year == period.End.Year)));
            var months = yearly ? -12 : reference == Reference.PreviousMonth ? -1 : -period.Count;
            return period.Start.Index + months >= Month.First.Index ? period.Shifted(months) : throw new NotUnderstoodException("Não há período anterior para comparar.");
        }

        /// <summary>Ano em andamento contra ano inteiro: compara os mesmos meses.</summary>
        private static MonthRange Aligned(MonthRange before, MonthRange current) =>
            before.Count == 12 && before.Start.Number == 1 && current.Start.Number == 1 && current.Count < 12 && current.Count > 1 && current.Start.Year != before.Start.Year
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
                    Use(index, index + 1);
                }
                else if (token.IsNumber && token.Key.Length == 4 && _owner._catalog.Headings.Contains(token.Key))
                {
                    AddCodes(_owner._catalog.Codes.Where(code => code.StartsWith(token.Key, StringComparison.Ordinal)));
                    Use(index, index + 1);
                }
                else if (Words.Products.TryGetValue(token.Key, out var alias) && _owner._catalog.Codes.Contains(alias))
                {
                    AddCodes([alias]);
                    Use(index, index + 1);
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
                            Use(index, index + words.Length);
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
                if (index > 0 && Tokens[index].Joined('-') && Tokens[index - 1].Key == "2")
                {
                    Use(index - 1, index);
                }

                var words = new HashSet<string>(StringComparer.Ordinal) { Tokens[index].Stem };
                var end = index + 1;
                for (var next = end; next < Tokens.Count && !_used[next]; next++)
                {
                    if (_owner._productWords.Contains(Tokens[next].Stem))
                    {
                        words.Add(Tokens[next].Stem);
                        end = next + 1;
                    }
                    else if (Tokens[next].Key == "e" || Tokens[next].Before.Contains(',') || (Tokens[next].Key.Length > 1 && !Words.Links.Contains(Tokens[next].Key)))
                    {
                        break;
                    }
                }

                if (words.All(Words.VagueProduct.Contains))
                {
                    continue;
                }

                var found = _owner._products.Where(product => words.IsSubsetOf(product.Words)).Select(product => product.Code).ToArray();
                AddCodes(found.Length > 0 ? found : throw Unknown(index, end - 1));
                _productsSaid++;
                _asksProducts |= index > 0 && Tokens[index - 1].Key is "qual" or "quais" or "que";
                Use(index, end);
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
                        Add(_states, code);
                        Use(index, index + words.Length);
                        break;
                    }
                }

                var isCode = token.Raw.Length == 2 && SourceLabels.IsStateCode(token.Raw.ToUpperInvariant())
                    && (token.Raw.All(char.IsUpper) ? !_isShouting || !Words.Neutral.Contains(token.Key) : token.Key is "sp" or "rj" or "mg" or "pr" or "sc" or "rs" or "ba" or "es" or "go" or "pe");
                if (!_used[index] && isCode)
                {
                    Add(_states, token.Raw.ToUpperInvariant());
                    Use(index, index + 1);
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
                    Add(_countries, _owner._countries.Any(country => country.Name == name) ? name : throw Unknown(index, index + said.Length - 1));
                    Use(index, index + said.Length);
                    continue;
                }

                var runs = _owner._countries.Select(country => (country.Name, Full: country.Words.Length, Run: Run(index, country.Words))).Where(item =>
                    item.Run == item.Full || (item.Run > 0 && Tokens[index].Key.Length >= 4 && (item.Run > 1 || !Words.VagueCountry.Contains(Tokens[index].Stem)))).ToArray();
                if (runs.Length == 0)
                {
                    continue;
                }

                var longest = runs.Max(item => item.Run);
                var best = runs.Where(item => item.Run == longest).ToArray();
                foreach (var country in best.Any(item => item.Run == item.Full) ? best.Where(item => item.Run == item.Full) : best)
                {
                    Add(_countries, country.Name);
                }

                Use(index, index + longest);
            }
        }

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
                if (_used[index] || (qualifiedOnly && !qualifier))
                {
                    continue;
                }

                var words = new HashSet<string>(StringComparer.Ordinal);
                if (qualifier && Tokens[index].Key is "porto" or "aeroporto")
                {
                    words.Add(Tokens[index].Key);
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
                        Add(_places, place);
                    }

                    Use(index, end);
                    index = end - 1;
                }
            }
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
            return next < Tokens.Count && _used[next] && Tokens[index].Key switch
            {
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
            RefuseTwoLists();
            for (var index = Tokens.Count - 1; index >= 0; index--)
            {
                if (!_used[index] && NamesValue(index))
                {
                    Use(index, index + 1);
                }
            }

            if (_sellers || Contains("de", "quem"))
            {
                Take("quem");
                return Dimension.Country;
            }

            if (Contains("quem") && Any("exportou", "exporta", "exportam", "exportaram", "vendeu", "vende", "vendem", "venderam", "fornece", "fornecem", "forneceu", "forneceram"))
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

                Use(index, index + 1);
                result ??= lists || Words.ListedDimensions.Contains(Tokens[index].Key) ? dimension : null;
            }

            return result;
        }

        /// <summary>"por porto e por país" pede uma tabela cruzada; responder só metade esconderia o resto.</summary>
        private void RefuseTwoLists()
        {
            List<Dimension> lists = [];
            for (var index = 1; index < Tokens.Count; index++)
            {
                var follows = Tokens[index - 1].Key is "por" or "cada" || (index > 1 && Tokens[index - 1].Key == "e" && Words.Dimensions.ContainsKey(Tokens[index - 2].Key));
                if (follows && Words.Dimensions.TryGetValue(Tokens[index].Key, out var dimension) && !lists.Contains(dimension))
                {
                    lists.Add(dimension);
                }
            }

            if (lists.Count > 1)
            {
                throw new NotUnderstoodException("Listo por uma coisa de cada vez.");
            }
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
                Add(_codes, code);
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

        /// <summary>"No mês mais recente" é "no último mês", sem o "mais" que pediria o maior. Já "qual o mês mais recente" é uma pergunta.</summary>
        private void TurnRecent()
        {
            for (var index = 1; index + 2 < Tokens.Count; index++)
            {
                if (Words.Units.ContainsKey(Tokens[index].Key) && Tokens[index + 1].Key == "mais" && Tokens[index + 2].Key is "recente" or "recentes"
                    && (Count(index - 1) is not null || Tokens[index - 1].Key is "no" or "do" or "ao" or "nos" or "dos" or "neste" or "nesse"))
                {
                    var (unit, recent) = (Tokens[index], Tokens[index + 2]);
                    Tokens.RemoveRange(index, 3);
                    Tokens.InsertRange(index, unit.Key == "ano" ? [unit, recent with { Key = "atual" }] : [recent with { Key = "ultimos" }, unit]);
                }
            }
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

        /// <summary>Uma letra trocada, a mais ou a menos, desde que só exista uma palavra possível.</summary>
        private void FixTypos()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                var token = Tokens[index];
                if (token.Key.Length < 5 || token.Key.Any(char.IsAsciiDigit) || Words.Common.Contains(token.Key) || _owner._vocabulary.Contains(token.Key) || _owner._vocabulary.Contains(token.Stem))
                {
                    continue;
                }

                if (_owner._municipalWords.Contains(token.Stem))
                {
                    continue;
                }

                var municipal = Any(Words.Municipal) ? _owner._municipalWords : [];
                var near = _owner._vocabulary.Union(municipal).Where(word => word.Length >= 5 && IsOneEditAway(token.Key, word)).Select(Singular).Distinct(StringComparer.Ordinal).Take(2).ToArray();
                if (near.Length == 1)
                {
                    var match = _owner._vocabulary.Union(municipal).First(word => Singular(word) == near[0] && word.Length >= 5 && IsOneEditAway(token.Key, word));
                    Tokens[index] = token with { Key = match, Raw = token.Raw };
                }
            }
        }

        private static bool IsOneEditAway(string left, string right)
        {
            if (Math.Abs(left.Length - right.Length) > 1)
            {
                return false;
            }

            var start = 0;
            while (start < left.Length && start < right.Length && left[start] == right[start])
            {
                start++;
            }

            var (a, b) = (left[start..], right[start..]);
            return a.Length == b.Length
                ? a.Length > 0 && (a[1..] == b[1..] || (a.Length > 1 && a[0] == b[1] && a[1] == b[0] && a[2..] == b[2..]))
                : a.Length > b.Length ? a[1..] == b : b[1..] == a;
        }
    }

    [GeneratedRegex(@"\b(\d{4})\.(\d{2})\.(\d{2})\b")]
    private static partial Regex FormattedNcm();

    /// <summary>1T26, 3T2025, 2S25.</summary>
    [GeneratedRegex(@"\b([1-4])([TtSs])/?(\d{2}|\d{4})\b")]
    private static partial Regex ShortQuarter();

    [GeneratedRegex(@"[\p{L}\p{N}]+|%")]
    private static partial Regex RawWord();

    [GeneratedRegex("[a-z0-9]+")]
    private static partial Regex Word();
}
