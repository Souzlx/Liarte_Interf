using System.Text.RegularExpressions;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>O jeito falado de dizer períodos, somas e comparações, e as perguntas que só fazem sentido depois de outra.</summary>
public sealed partial class QuestionReader
{
    private const string ShipmentHint = "A base soma cada mês por produto, origem, estado e porto, e não separa cada compra. Posso mostrar o preço médio por quilo ou a média por mês.";

    /// <summary>Escritas que a separação em palavras desfaria: "2024x2025", "t3 2025", "últimos 12m", "08-2025".</summary>
    private static string Spelled(string text)
    {
        text = ShortYears().Replace(text, match => $"20{match.Groups[1].Value}{match.Groups[2].Value}20{match.Groups[3].Value}");
        text = GluedYears().Replace(text, "$1 x $2");
        text = Really().Replace(text, "$1");
        text = Finding().Replace(text, "$1 está $2");
        text = YearRow().Replace(text, match => LoneYear().Replace(match.Value, "20$1"));
        text = YearPair().Replace(text, match => string.CompareOrdinal(match.Groups[1].Value, match.Groups[3].Value) < 0
            ? $"20{match.Groups[1].Value}{(match.Groups[2].Value.Trim() is "/" or "-" ? " a " : match.Groups[2].Value)}20{match.Groups[3].Value}"
            : match.Value);
        text = YearAfter().Replace(text, "$1 20$2");
        text = QuarterFirst().Replace(text, match => $"{match.Groups[2].Value}{(match.Groups[1].Value is "S" or "s" ? "s" : "t")}{match.Groups[3].Value}");
        text = DashedMonth().Replace(text, "$1/$2");
        text = RollingMonths().Replace(text, "últimos $1 meses");
        return ShortMonths().Replace(text, "$1 $2 meses");
    }

    /// <summary>"Tô achando a acetona cara" pergunta se ela está cara.</summary>
    [GeneratedRegex(@"\b(?:t[oô]|estou|ando)\s+achando\s+((?:(?:a|o)\s+)?.+?)\s+(?:t[aã]o\s+|bem\s+|muito\s+|meio\s+)?(car[ao]|barat[ao])\b", RegexOptions.IgnoreCase)]
    private static partial Regex Finding();

    /// <summary>"Tá cara, tá mesmo?" e "está mesmo mais cara" só reforçam.</summary>
    [GeneratedRegex(@"\b(t[aá]|est[aá])\s+mesmo\b(?=\s+(?:mais|menos|car|barat))|(?:,\s*|\s+)(?:t[aá]|est[aá]|n[aã]o\s+(?:t[aá]|est[aá]))\s+mesmo(?=\s*\??\s*$)", RegexOptions.IgnoreCase)]
    private static partial Regex Really();

    /// <summary>"MEK 23 24 25" diz três anos. "11 24" pode ser outra coisa.</summary>
    [GeneratedRegex(@"(?<![\d.,/-])2[0-9](?:(?:\s+|\s*,\s*|\s+e\s+)2[0-9]){2,}(?![\d/%-]|[.,]\d)(?!\s*(?:kg|t\b|ton|mil|meses|dias|anos|%))", RegexOptions.IgnoreCase)]
    private static partial Regex YearRow();

    [GeneratedRegex(@"\b(2[0-9])\b")]
    private static partial Regex LoneYear();

    /// <summary>"MEK 24 25" e "MEK 24/25" dizem dois anos em ordem. Dias, quantidades e capítulos da NCM, como "28 e 29", ficam de fora.</summary>
    [GeneratedRegex(@"(?<![\d.,/-]|\b(?:dias?|top|cap[ií]tulos?|ncms?|sh\d?|c[oó]digos?|posi[cç][aãoõ]\p{L}*|(?:jan|fev|mar|abr|mai|jun|jul|ago|set|out|nov|dez)\p{L}*(?:\s+de)?|primeir[ao]s|maiores|menores|[uú]ltim[ao]s|US\$|R\$)\s*)\b(2[0-7])(\s+|\s*,\s+|\s*/\s*|\s*-\s*|\s+(?:e|a|at[eé])\s+)(2[0-7])\b(?![\d/%-]|[.,]\d|\s*(?:%|kg|t\b|ton|quilo|mil|d[oó]lar|reais|real\b|dias?\b|meses|anos?\b|horas?\b|itens|(?:de\s+)?(?:jan|fev|mar[cç]|abr|mai|jun|jul|ago|set|out|nov|dez)))", RegexOptions.IgnoreCase)]
    private static partial Regex YearPair();

    /// <summary>"Acetona em 24", no fim da frase ou antes de outra parte dela.</summary>
    [GeneratedRegex(@"\b(em|no ano de|desde|durante|(?:jan|fev|mar|abr|mai|jun|jul|ago|set|out|nov|dez)\p{L}*(?:\s+de)?)\s+(2[0-9])(?=\s*(?:$|[^\p{L}\p{N}\s%/.,-]|[.,-](?!\d)|\s(?:e|a|ate|até|por|da|do|de|pela|pelo|com|x|vs)\s(?!\d+\s*(?:meses|dias))))", RegexOptions.IgnoreCase)]
    private static partial Regex YearAfter();

    private sealed partial class Reading
    {
        /// <summary>A frase aponta para a anterior: "de lá", "por ali".</summary>
        private bool _pointsBack;

        private bool Is(int index, params string[] words) => index >= 0 && index < Tokens.Count && words.Contains(Tokens[index].Key);

        private void UnfoldSpeech()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                UnfoldAgo(index);
                UnfoldParts(index);
                if (Is(index, "nesses", "nestes", "esses", "estes", "desses", "destes") && index + 1 < Tokens.Count && (Is(index + 1, "ultimos") || (Count(index + 1) is not null && index + 2 < Tokens.Count && Words.Units.ContainsKey(Tokens[index + 2].Key))))
                {
                    // "Nesses três anos".
                    Replace(index, 1, Is(index + 1, "ultimos") ? ["nos"] : ["nos", "últimos"]);
                }
                else if (Is(index, "x", "vs", "versus") && IsMeasure(index - 1) && IsMeasure(index + 1))
                {
                    // "Volume x valor" pede os dois números.
                    Replace(index, 1, ["e"]);
                }
                else if (Is(index, "mais") && index > 0 && index + 1 < Tokens.Count && IsName(index - 1) && IsName(index + 1))
                {
                    // "Acetona mais MEK" soma.
                    Replace(index, 1, ["e"]);
                    if (!Any("soma"))
                    {
                        Replace(0, 0, ["soma"]);
                        index++;
                        if (Is(Tokens.Count - 2, "da", "deu") && Is(Tokens.Count - 1, "quanto"))
                        {
                            Tokens.RemoveRange(Tokens.Count - 2, 2);
                        }
                    }
                }
                else if (Is(index, "foi", "é", "e") && index + 2 < Tokens.Count && Is(index + 2, "que") && (Tokens[index + 1].Year > 0 || Words.Months.ContainsKey(Tokens[index + 1].Key)) && Tokens.Skip(index + 3).Any(token => token.Key is "mais" or "menos"))
                {
                    // "Foi 2025 que importamos mais, né?" confere qual foi o ano.
                    Replace(index, 3, ["em", "que", Tokens[index + 1].Year > 0 ? "ano" : "mês"]);
                }
                else if ((Is(index, "de", "por", "pra", "para") && Is(index + 1, "la", "ali") && !Is(index + 2, "de")) || Is(index, "dali", "dai"))
                {
                    if (Tokens.Count > 2)
                    {
                        _pointsBack = true;
                        Replace(index, Is(index, "dali", "dai") ? 1 : 2, []);
                        index--;
                    }
                }
            }

            UnfoldDropped();
        }

        private bool IsMeasure(int index) => Is(index, "valor", "valores", "peso", "volume", "quantidade", "preco", "frete", "seguro", "fob", "cif");

        private bool IsName(int index) => Words.Products.ContainsKey(Tokens[index].Key) || _owner._productWords.Contains(Tokens[index].Stem);

        /// <summary>"Há 6 meses", "seis meses atrás", "mês retrasado". Em "vem subindo há 6 meses", o tempo é um intervalo.</summary>
        private void UnfoldAgo(int index)
        {
            if (Is(index, "mes") && Is(index + 1, "retrasado"))
            {
                var before = new Month(_today.Year, _today.Month).Add(-2);
                Replace(index, 2, [MonthName(before), "de", $"{before.Year}"]);
                return;
            }

            if (!Is(index, "mes", "meses", "ano", "anos") || index == 0 || Count(index - 1) is not { } count || count == 0)
            {
                return;
            }

            var isAfter = Is(index + 1, "atras");
            var isBefore = Is(index - 2, "ha");
            if (!isAfter && !isBefore)
            {
                return;
            }

            var first = isBefore ? index - 2 : index - 1;
            var length = index - first + (isAfter ? 2 : 1);
            var yearly = Is(index, "ano", "anos");
            if (!isAfter && (Any("que", "nao", "vem", "vêm", "esta", "ta") || Tokens.Exists(token => token.Key.EndsWith("ndo", StringComparison.Ordinal) && token.Key != "quando")))
            {
                Replace(first, length, ["nos", "últimos", $"{count}", yearly ? "anos" : "meses"]);
                return;
            }

            // "Um ano atrás" é o ano inteiro; "seis meses atrás", aquele mês. A resposta mostra qual foi usado.
            var month = new Month(_today.Year, _today.Month);
            if (count > (yearly ? 90 : 900))
            {
                return;
            }

            month = month.Add(-count * (yearly ? 12 : 1));
            string[] when = yearly ? [$"{month.Year}"] : [MonthName(month), "de", $"{month.Year}"];
            Replace(first, length, Is(first - 1, "de", "em", "do", "no") ? when : ["em", .. when]);
        }

        private static string MonthName(Month month) => Words.Months.Where(pair => pair.Value == month.Number).MaxBy(pair => pair.Key.Length).Key;

        /// <summary>"Primeiro quadrimestre de 2025" vira "janeiro a abril de 2025"; "último bimestre", "últimos 2 meses".</summary>
        private void UnfoldParts(int index)
        {
            var length = index > 0 ? Tokens[index].Key switch { "bimestre" => 2, "quadrimestre" => 4, _ => 0 } : 0;
            if (length == 0)
            {
                return;
            }

            if (Is(index - 1, "ultimo"))
            {
                Replace(index - 1, 2, ["últimos", $"{length}", "meses"]);
            }
            else if (Words.Ordinals.TryGetValue(Tokens[index - 1].Key, out var part) && part <= 12 / length)
            {
                var year = _owner._coverage.End.Year;
                Replace(index - 1, 2, ["de", MonthName(new Month(year, ((part - 1) * length) + 1)), "a", MonthName(new Month(year, part * length))]);
                if (Is(index - 2, "no", "do", "o"))
                {
                    Replace(index - 2, 1, []);
                }
            }
        }

        /// <summary>"O que trouxemos em 2024 e não trouxemos em 2025" pergunta o que deixou de vir.</summary>
        private void UnfoldDropped()
        {
            var not = Tokens.FindIndex(token => token.Key == "nao");
            if (not < 3 || !Is(not - 1, "e", "mas") || Tokens[not - 2].Year is not (> 0 and var first) || Tokens[^1].Year is not (> 0 and var second) || Tokens.Count - not > 5 || first == second
                || !Tokens.Skip(not + 1).SkipLast(1).All(token => token.Key is "em" or "a" or "gente" or "nos" or "mais" || Moves.Contains(token.Key)) || !Tokens.Take(not).Any(token => Moves.Contains(token.Key)))
            {
                return;
            }

            var subject = Tokens.Take(not - 2).ToList();
            if (!subject.TrueForAll(token => token.Key is "o" or "que" or "quais" or "qual" or "a" or "gente" or "nos" or "em" or "produto" or "produtos" or "pais" or "paises" || Moves.Contains(token.Key)))
            {
                return;
            }

            var countries = subject.Exists(token => token.Key is "pais" or "paises");
            var verb = second > first ? new[] { "deixaram", "de" } : ["começaram", "a"];
            Replace(0, Tokens.Count, ["quais", countries ? "países" : "produtos", .. verb, countries ? "vender" : "vir", "em", $"{Math.Max(first, second)}", "em", "relação", "a", $"{Math.Min(first, second)}"]);
        }

        private static readonly HashSet<string> Moves =
            ["veio", "vieram", "trouxe", "trouxemos", "importamos", "importou", "compramos", "comprou", "entrou", "entraram", "chegou", "chegaram", "vendeu", "venderam", "teve", "tivemos", "recebemos"];

        /// <summary>O que a base não separa e o que a lista não filtra: melhor dizer do que mostrar outro número.</summary>
        private void RefuseSpeech()
        {
            for (var index = 0; index + 1 < Tokens.Count; index++)
            {
                if (Is(index, "por") && Is(index + 1, "importacao", "compra", "embarque", "carga", "lote", "operacao", "pedido", "remessa") && Any(Words.Average))
                {
                    throw new NotUnderstoodException(ShipmentHint);
                }

                // "Mais de 10 toneladas", "maior que 3", "entre 1 e 2 dólares". "Mais de 3 meses" é um período.
                var number = Is(index, "mais", "menos", "acima", "abaixo", "superior", "inferior") && Is(index + 1, "de", "a", "que") ? index + 2
                    : Is(index, "maior", "menor", "maiores", "menores") && Is(index + 1, "que") ? index + 2 : -1;
                var isBetween = Is(index, "entre") && Tokens[index + 1].IsNumber && Tokens[index + 1].Year == 0 && Is(index + 2, "e") && index + 4 < Tokens.Count && Tokens[index + 3].IsNumber && Limits.Contains(Tokens[index + 4].Key);
                if (isBetween || (number > 0 && number < Tokens.Count && Tokens[number].IsNumber && Tokens[number].Year == 0 && !(number + 1 < Tokens.Count && Words.Units.ContainsKey(Tokens[number + 1].Key))))
                {
                    throw new NotUnderstoodException("Não filtro por um valor mínimo ou máximo.");
                }
            }
        }

        private static readonly HashSet<string> Limits = ["dolar", "dolares", "usd", "quilo", "quilos", "kg", "tonelada", "toneladas", "mil", "milhao", "milhoes", "reais"];

        private static readonly HashSet<string> Pairs = ["dois", "duas", "ambos", "ambas"];
        private static readonly HashSet<string> Extremes = ["maior", "menor", "caro", "cara", "barato", "barata", "alto", "alta", "baixo", "baixa"];
        private static readonly HashSet<string> Moving = ["cresceu", "subiu", "aumentou", "caiu", "diminuiu", "variou", "mudou"];
        private static readonly HashSet<string> Loose =
            ["qual", "quais", "e", "foi", "foram", "era", "o", "a", "os", "as", "um", "uma", "deles", "delas", "entre", "eles", "elas", "mais", "menos", "quanto", "de", "da", "do", "dos", "das", "total", "esta", "saiu", "juntos", "juntas", "soma", "some", "somando", "junta", "junte", "ou", "preco", "valor",
                .. Pairs, .. Extremes, .. Moving, "diferenca"];

        /// <summary>
        /// "Qual a diferença?", "aumentou quanto?", "qual foi o maior?", "soma os dois": sem nomes nem período, falam das
        /// respostas anteriores. Sem ter o que comparar, a Lia pede os nomes em vez de escolher outro número.
        /// </summary>
        private ImportQuestion? Resume(ImportQuestion previous)
        {
            if (Tokens.Count is < 2 or > 7 || Tokens[0].Key is "o" or "a" || !Tokens.TrueForAll(token => Loose.Contains(token.Key)))
            {
                return null;
            }

            var pair = Pair(previous);
            if (Any(Pairs))
            {
                Follows = true;
                return pair is { Period: null } sum
                    ? Checked(previous with { Kind = QuestionKind.Total, By = null, Across = null, Baseline = null, Before = null, Selection = sum.Selection, Rows = 5 })
                    : throw new NotUnderstoodException("Diga o que somar, como “acetona e MEK em 2025”.");
            }

            var declines = Any("caiu", "diminuiu");
            var moves = Any(Moving) || Any("diferenca");
            if (moves && previous.Kind is QuestionKind.Total or QuestionKind.Ranking or QuestionKind.Evolution or QuestionKind.Average)
            {
                var chooses = Any("qual", "quais") && !Any("diferenca");
                var period = previous.Selection.Period;
                var by = pair is { Period: null } sides ? sides.By : previous is { Kind: QuestionKind.Ranking, By: { } listed } && !ImportQuestion.IsTime(listed) ? listed : (Dimension?)null;
                if (chooses && by is null)
                {
                    throw new NotUnderstoodException("Diga o que comparar, como “acetona ou MEK, qual cresceu mais?”.");
                }

                Follows = true;
                var both = pair is { Period: null } ? pair.Selection : previous.Selection;
                if (Any("diferenca") && pair is { Period: null })
                {
                    return Checked(previous with { Kind = QuestionKind.Ranking, By = by, Across = null, Baseline = null, Before = null, Selection = both, Rows = ImportQuestion.MaximumRows });
                }

                var (baseline, current) = pair?.Period is { } other ? other.Start < period.Start ? (other, period) : (period, other) : (BaselineOf(period, Reference.None), period);
                return Checked(previous with
                {
                    Kind = QuestionKind.Comparison,
                    By = by,
                    Across = null,
                    Chronological = false,
                    Before = null,
                    Baseline = Aligned(baseline, current),
                    Ascending = declines,
                    Selection = both with { Period = current },
                });
            }

            if (!Any(Extremes))
            {
                return null;
            }

            var priced = Any("caro", "cara", "barato", "barata", "preco");
            var least = Any("menor", "barato", "barata", "baixo", "baixa") || Contains("menos", "caro") || Contains("menos", "cara");
            if (previous.Kind == QuestionKind.Evolution || (previous.Kind == QuestionKind.Total && pair is not null))
            {
                Follows = true;
                if (pair?.Period is { } earlier && previous.Kind == QuestionKind.Total)
                {
                    var (first, last) = earlier.Start < previous.Selection.Period.Start ? (earlier, previous.Selection.Period) : (previous.Selection.Period, earlier);
                    return Checked(previous with { Kind = QuestionKind.Comparison, By = null, Before = null, Measure = priced ? Measure.Price : previous.Measure, Baseline = first, Selection = previous.Selection with { Period = last } });
                }

                return Checked(previous with
                {
                    Kind = QuestionKind.Ranking,
                    By = previous.Kind == QuestionKind.Evolution ? Dimension.Month : pair!.By,
                    Before = null,
                    Measure = priced && !ImportQuestion.IsPrice(previous.Measure) ? Measure.Price : previous.Measure,
                    Selection = previous.Kind == QuestionKind.Evolution ? previous.Selection : pair!.Selection,
                    Ascending = least,
                    Chronological = false,
                    Rows = 5,
                });
            }

            if (previous.Kind == QuestionKind.Total && !priced)
            {
                throw new NotUnderstoodException("Diga o que comparar, como “acetona ou MEK, qual é maior?”.");
            }

            _pointsBack |= previous.Kind is QuestionKind.Total or QuestionKind.Ranking;
            return null;
        }

        /// <summary>O que mudou entre as duas últimas perguntas: dois períodos, ou dois produtos, países, estados ou locais.</summary>
        private static Sides? Pair(ImportQuestion previous)
        {
            if (previous.Before is not { } before || before.Base != previous.Selection.Base || previous.Cuts.Count > 0 || previous.Except.Count > 0)
            {
                return null;
            }

            var now = previous.Selection;
            (Dimension By, IReadOnlyList<string> Then, IReadOnlyList<string> Now)[] all =
                [(Dimension.Product, before.Codes, now.Codes), (Dimension.Country, before.Countries, now.Countries), (Dimension.State, before.States, now.States), (Dimension.Place, before.Places, now.Places)];
            var changed = all.Where(item => !item.Then.ToHashSet().SetEquals(item.Now)).ToArray();
            if (changed.Length == 0)
            {
                return before.Period == now.Period ? null : new Sides(null, now, before.Period);
            }

            if (changed is not [{ Then.Count: > 0, Now.Count: > 0 } one] || before.Period != now.Period)
            {
                return null;
            }

            string[] both = [.. one.Then.Union(one.Now)];
            return new Sides(one.By, one.By switch
            {
                Dimension.Product => now with { Codes = both },
                Dimension.Country => now with { Countries = both },
                Dimension.State => now with { States = both },
                _ => now with { Places = both },
            }, null);
        }

        /// <summary>"Em qual país?" e "por qual porto?", sem mais nada, continuam a pergunta anterior.</summary>
        private bool AsksWhich() => Tokens.Count is 3 or 4 && Tokens[0].Key is "em" or "por" or "de" or "para" && Tokens[1].Key is "qual" or "quais" or "que" && Words.Dimensions.ContainsKey(Tokens[^1].Key);

        /// <param name="By">O que mudou, quando não foi o período.</param>
        /// <param name="Selection">O recorte com os dois lados.</param>
        /// <param name="Period">O período da pergunta anterior, quando foi só ele que mudou.</param>
        private sealed record Sides(Dimension? By, Selection Selection, MonthRange? Period);
    }

    [GeneratedRegex(@"\b(20\d{2})[xX](20\d{2})\b")]
    private static partial Regex GluedYears();

    /// <summary>"24 vs 25" e "compara 24 e 25"; "24 e 25 toneladas" não são anos.</summary>
    [GeneratedRegex(@"(?<![\d.,/])\b(2\d)(\s*(?:x|vs\.?|versus|contra)\s*|(?<=\bcompar\p{L}*\s+2\d)\s+(?:e|com)\s+)(2\d)\b(?![.,/%]?\d|\s*(?:%|t\b|ton|kg|quilo|mil|d[oó]lar))", RegexOptions.IgnoreCase)]
    private static partial Regex ShortYears();

    /// <summary>"T3 2025", "q3/25" e "s1 2025".</summary>
    [GeneratedRegex(@"\b([TtQqSs])([1-4])[\s/]?(?:de\s)?(20\d{2}|2\d)\b")]
    private static partial Regex QuarterFirst();

    [GeneratedRegex(@"(?<![\d.-])\b(0?[1-9]|1[0-2])[.-](20\d{2})\b")]
    private static partial Regex DashedMonth();

    /// <summary>"L3M" e "L12M": os últimos meses.</summary>
    [GeneratedRegex(@"\b[Ll](\d{1,2})[Mm]\b")]
    private static partial Regex RollingMonths();

    [GeneratedRegex(@"\b([uú]lt\p{L}*)\.?\s+(\d{1,2})\s?m\b", RegexOptions.IgnoreCase)]
    private static partial Regex ShortMonths();
}
