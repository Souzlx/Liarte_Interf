using System.Globalization;
using System.Text.RegularExpressions;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Um pedido entendido ou o motivo de não ter sido.</summary>
/// <param name="Question">Pedido fechado; nulo quando a pergunta não foi entendida.</param>
/// <param name="Message">Motivo, para mostrar ao usuário.</param>
/// <param name="Unknown">Trecho que ninguém ensinou ainda, quando foi esse o motivo.</param>
public sealed record Interpretation(ImportQuestion? Question, string Message = "", string Unknown = "");

/// <summary>
/// Lê perguntas em português sobre Importações, sem serviço externo. A regra central é não adivinhar: uma
/// palavra desconhecida interrompe a resposta, porque ignorá-la responderia a outra pergunta.
/// </summary>
public sealed partial class QuestionReader
{
    public const int MaximumLength = 300;
    private const int DefaultMonths = 12;
    private const string Help = "Pergunte sobre preço, valor, peso, origem ou destino das importações.";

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
            return reading.Tokens.Count == 0 ? new Interpretation(null, "Faça uma pergunta sobre Importações.") : new Interpretation(reading.Build(previous));
        }
        catch (NotUnderstoodException exception)
        {
            return new Interpretation(null, exception.Message, exception.Unknown);
        }
    }

    /// <summary>"e da China?" depende da pergunta anterior.</summary>
    public static bool IsFollowUp(string text) => Split(text) is ["e" or "mas", ..];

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

        public Reading(QuestionReader owner, string text, DateOnly today)
        {
            _owner = owner;
            _today = today;
            _isShouting = !text.Any(char.IsLower);
            var cleaned = FormattedNcm().Replace(text, "$1$2$3");
            var end = 0;
            foreach (Match match in RawWord().Matches(cleaned))
            {
                Tokens.Add(new Token(match.Value, SearchText.Key(match.Value), cleaned[end..match.Index]));
                end = match.Index + match.Length;
            }

            JoinSplitNames();
            FixTypos();
            _used = new bool[Tokens.Count];
            _isMunicipal = Any(Words.Municipal);
        }

        public List<Token> Tokens { get; } = [];

        public ImportQuestion Build(ImportQuestion? previous)
        {
            RefuseOtherSubjects();
            var follows = previous is not null && Tokens[0].Key is "e" or "mas";
            var periods = ReadPeriods();
            ReadCodes();
            ReadPlaces(qualifiedOnly: true);
            ReadStates();
            ReadCountries();
            ReadProducts();
            ReadPlaces(qualifiedOnly: false);
            var measure = ReadMeasure();

            var compares = Take(Words.Compare);
            var declines = Take(Words.Decline);
            var grows = Take(Words.Growth) || declines;
            var evolves = Take(Words.Evolution) || Contains("mes", "a", "mes") || Contains("por", "mes") || Contains("cada", "mes");
            var shares = Take(Words.Share) && !grows;
            var best = Take(Words.Best);
            var least = Take(Words.Least) || (best && measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice or Measure.Freight);
            var orders = Take(Words.Most) || least || best;
            var by = ReadDimension(orders);
            var rows = ReadRows();
            // "nos acetatos" não é "nós"; só o acento distingue.
            var company = Take(Words.Company) || Tokens.Exists(token => token.Raw is "nós" or "Nós" or "NÓS");
            var counts = by is not null && Any("quantos", "quantas");
            var average = Take(Words.Average) && by is null or Dimension.Month && measure is not (Measure.Price or Measure.FobPrice or Measure.FreightPrice) && !orders && !compares && !grows && !shares;
            var latest = by is null && !orders && ((Any("ultima", "ultimas") && Any(Words.Records)) || Any("quando") || Contains("ultima", "vez"));
            // "qual importação chegou em Santos" pede os registros; "qual a importação de estireno" pede o total.
            var asksRecord = Contains("qual", "importacao") || Contains("quais", "importacoes") || (Any(Words.Show) && Any("importacoes", "compras", "registros", "operacoes", "cargas", "lotes"));
            var records = by is null && Any(Words.Records) && !compares && !grows && !average && !Any("total", "soma", "quanto", "quantas", "quantos") && (asksRecord || (orders && measure is null or Measure.Price));
            if (measure is null && by is null && Any("quantos", "quantas") && Any(Words.Records))
            {
                measure = Measure.Records;
            }

            var asks = Take(Words.Subject) | Take(Words.Records);
            RefuseExclusions(best || by is not null || records || !Any("menos"));
            RefuseUnknown();
            if (!asks && !_used.Any(used => used))
            {
                throw new NotUnderstoodException(Help);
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
            var versus = (compares || Any("x")) && !grows && _reference == Reference.None && periods.Count < 2 && many is not null;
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
            if (versus)
            {
                (by, rows) = (many, rows ?? ImportQuestion.MaximumRows);
            }
            else if (kind == QuestionKind.Ranking && by is null)
            {
                by = _codes.Count > 1 ? Dimension.Product : _countries.Count == 1 ? Dimension.Month : Dimension.Country;
            }

            if (follows && previous is not null)
            {
                return Follow(previous, periods, kind, measure, by, least, orders, rows, company);
            }

            if (kind == QuestionKind.Share && _countries.Count + _states.Count + _places.Count + _codes.Count == 0)
            {
                throw new NotUnderstoodException("Diga de qual origem, produto ou UF é a participação.");
            }

            var period = periods.Count > 0 ? periods[^1] : kind == QuestionKind.Latest || by == Dimension.Year ? _owner._coverage : Recent(DefaultMonths);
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
            ImportQuestion previous, IReadOnlyList<MonthRange> periods, QuestionKind kind, Measure? measure, Dimension? by, bool least, bool orders, int? rows, bool company)
        {
            var before = previous.Selection;
            var municipal = _isMunicipal || before.Base == ImportBase.Municipal;
            var codes = municipal ? [.. _codes.Select(code => code[..4]).Distinct(StringComparer.Ordinal)] : _codes;
            var inherited = municipal && before.Base == ImportBase.General ? [.. before.Codes.Select(code => code[..4]).Distinct(StringComparer.Ordinal)] : before.Codes;
            var period = periods.Count > 0 ? periods[^1] : before.Period;
            if (kind == QuestionKind.Total)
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
                : periods.Count == 2 ? Aligned(periods[0], period)
                : _reference != Reference.None ? BaselineOf(period, _reference)
                : periods.Count == 0 && previous.Baseline is not null ? previous.Baseline
                : previous.Baseline is { } old && old == before.Period.Shifted(-12) ? BaselineOf(period, Reference.PreviousYear)
                : BaselineOf(period, Reference.None);
            return Checked(previous with
            {
                Kind = kind,
                Measure = measure ?? previous.Measure,
                By = by,
                Chronological = previous.Chronological && by == Dimension.Year && !orders,
                Ascending = least || (measure is null && previous.Ascending),
                Rows = rows ?? previous.Rows,
                Baseline = baseline,
                AsksAboutCompany = company || previous.AsksAboutCompany,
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
            if ((firm >= 0 && !(firm > 0 && (Words.Company.Contains(Tokens[firm - 1].Key) || Tokens[firm - 1].Key is "pais" or "paises"))) || ContainsAny("quem", "importou", "importa", "importaram", "comprou", "compraram"))
            {
                throw new NotUnderstoodException("O Comex Stat não identifica empresas.");
            }

            if (Any(Words.Causes) || (Contains("por", "que") && !Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key))))
            {
                throw new NotUnderstoodException("A base mostra os números, não os motivos.");
            }

            if (firm >= 0)
            {
                _extraNeutral = Tokens[firm].Key;
            }

            if (Any(Words.Exports) || ContainsAny("brasil", "exportou", "exporta", "exportam", "vendeu", "vende"))
            {
                throw new NotUnderstoodException("A base tem importações, não exportações.");
            }
        }

        private string _extraNeutral = "";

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
                if (_used[index] || Words.Neutral.Contains(Tokens[index].Key) || Tokens[index].Key == _extraNeutral)
                {
                    continue;
                }

                // Cita a expressão inteira: "ácido acrílico", não só "acrílico".
                var (start, end) = (index, index);
                while (start > 0 && !Words.Neutral.Contains(Tokens[start - 1].Key) && _owner._productWords.Contains(Tokens[start - 1].Stem))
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
                    ranged &= !ComparesPoints();
                    var dashed = link.Before.Trim() is "-" or "–" or "—";
                    to = dashed ? ReadPoint(next) : ranged ? ReadPoint(SkipArticles(next + 1)) : null;
                }

                var since = index > 0 && (Tokens[index - 1].Key == "desde" || (index > 1 && Tokens[index - 2].Key == "partir"));
                var until = to is null && index > 0 && Tokens[index - 1].Key == "ate";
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

            // "janeiro e fevereiro" é um período só; "janeiro contra março" são dois.
            var compares = ComparesPoints() || Any("x");
            while (!compares && periods.Count > 1 && periods[1].Start.Index <= periods[0].End.Index + 1)
            {
                periods[0] = new MonthRange(periods[0].Start, periods[1].End > periods[0].End ? periods[1].End : periods[0].End);
                periods.RemoveAt(1);
            }

            return periods.Count <= 2 ? periods : throw new NotUnderstoodException("Compare dois períodos por vez.");
        }

        private bool ComparesPoints() => Any(Words.Compare) || Any(Words.Growth) || Any(Words.Decline);

        private List<MonthRange> Resolve(List<Span> spans)
        {
            var result = new List<MonthRange>();
            for (var index = 0; index < spans.Count; index++)
            {
                var span = spans[index];

                // "janeiro e março de 2026": o ano dito por último vale para os anteriores.
                var year = span.To?.Year ?? span.From.Year ?? spans.Skip(index + 1).Select(later => later.From.Year ?? later.To?.Year).FirstOrDefault(value => value is not null);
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
            if (Words.Months.TryGetValue(token.Key, out var named) && !IsTen(index) && !(token.Key == "janeiro" && index > 1 && Tokens[index - 2].Key == "rio"))
            {
                if (next is not null && next.Year > 0)
                {
                    return new Point(named, next.Year, index + 2);
                }

                if (next?.Key is "de" or "do" && index + 2 < Tokens.Count && Tokens[index + 2].Year > 0)
                {
                    return new Point(named, Tokens[index + 2].Year, index + 3);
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
                return Words.Units.TryGetValue(At(next), out var unit) ? (Recent(count * unit), next + 1) : null;
            }

            if (Count(index) is { } amount && At(index + 1) is "ultimo" or "ultimos" or "ultimas" && Words.Units.TryGetValue(At(index + 2), out var size))
            {
                return (Recent(Count(index)!.Value * size), index + 3);
            }

            if (Words.Ordinals.TryGetValue(word, out var ordinal) && At(index + 1) is "trimestre" or "semestre")
            {
                var months = Words.Units[At(index + 1)];
                var position = At(index + 2) is "de" or "do" ? index + 3 : index + 2;
                var said = position < Tokens.Count ? Tokens[position].Year : 0;
                Words.Ordinals.TryGetValue(word, out ordinal);
                if (ordinal * months > 12)
                {
                    throw Unknown(index, index + 1);
                }

                var start = new Month(said > 0 ? said : coverage.End.Year, ((ordinal - 1) * months) + 1);
                return (new MonthRange(start, start.Add(months - 1)), said > 0 ? position + 1 : index + 2);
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
                    Use(position, position + 1);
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
                Use(index, end);
                index = end - 1;
            }
        }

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

                // Um apelido só vale se a fonte não usar esse nome.
                if (Words.Countries.FirstOrDefault(item => Matches(index, item.Said) && !_owner._countries.Any(country => country.Words.SequenceEqual(item.Said))) is { Name: { } name, Said: { } said })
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

                    if (token.IsNumber || (Words.Known.Contains(token.Key) && !Words.VaguePlace.Contains(token.Stem) && !qualifier))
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
            var each = Contains("por", "kg") || Contains("por", "quilo") || Contains("o", "quilo") || Contains("o", "kg") || Tokens.Exists(token => token.Joined('/') && token.Key is "kg" or "quilo");
            for (var index = 0; index + 1 < Tokens.Count; index++)
            {
                if (Tokens[index].Key is "1" or "um" && Tokens[index + 1].Key is "kg" or "quilo")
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
            each |= (valued || freight || fob) && Any("medio", "unitario") && !weighed && !Contains("medio", "mensal");
            return freight ? each || priced ? Measure.FreightPrice : Measure.Freight
                : insurance ? Measure.Insurance
                : fob ? each || priced ? Measure.FobPrice : Measure.Fob
                : priced || each ? Measure.Price
                : weighed ? Measure.Weight
                : valued ? Measure.Value
                : null;
        }

        private Dimension? ReadDimension(bool orders)
        {
            if (Contains("quem") && Any("exportou", "exporta", "exportam", "exportaram", "vendeu", "vende", "vendem", "venderam", "fornece", "fornecem", "forneceu", "forneceram"))
            {
                return Dimension.Country;
            }

            if (Any("onde"))
            {
                return Contains("por", "onde") ? Dimension.Place : Contains("para", "onde") || Contains("pra", "onde") ? Dimension.State : Dimension.Country;
            }

            if (orders && Contains("o", "que") && !Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key)))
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
                result ??= lists ? dimension : null;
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
                    if (_owner._productWords.Contains(Singular(string.Concat(parts.Select(part => part.Key)))))
                    {
                        Tokens.RemoveRange(index, count);
                        Tokens.Insert(index, new Token(
                            string.Concat(parts.Select((part, position) => (position == 0 ? "" : part.Before) + part.Raw)), string.Concat(parts.Select(part => part.Key)), parts[0].Before));
                        break;
                    }
                }
            }
        }

        /// <summary>Uma letra trocada, a mais ou a menos, desde que só exista uma palavra possível.</summary>
        private void FixTypos()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                var token = Tokens[index];
                if (token.Key.Length < 5 || token.Key.Any(char.IsAsciiDigit) || _owner._vocabulary.Contains(token.Key) || _owner._vocabulary.Contains(token.Stem))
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

    [GeneratedRegex(@"[\p{L}\p{N}]+|%")]
    private static partial Regex RawWord();

    [GeneratedRegex("[a-z0-9]+")]
    private static partial Regex Word();
}
