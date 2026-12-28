using System.Globalization;
using System.Numerics;
using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>
/// Perguntas sorteadas. <c>LIARTE_SEMENTES=7,8 LIARTE_PERGUNTAS=5000</c> roda outros sorteios sem mudar o código.
/// </summary>
public sealed class RandomQuestionTests(ImportBaseFixture data)
{
    private static readonly int[] Seeds = [.. (Environment.GetEnvironmentVariable("LIARTE_SEMENTES") ?? "2026").Split(',').Select(seed => int.Parse(seed, CultureInfo.InvariantCulture))];
    private static readonly int Amount = int.Parse(Environment.GetEnvironmentVariable("LIARTE_PERGUNTAS") ?? "2000", CultureInfo.InvariantCulture);

    [Fact]
    public void Cada_frase_vira_o_pedido_que_a_originou()
    {
        List<string> wrong = [];
        foreach (var seed in Seeds)
        {
            ImportQuestion? previous = null;
            foreach (var item in new RandomQuestions(seed).Take(Amount))
            {
                var read = data.Questions.Read(item.Text, item.Follows ? previous : null, ImportBaseFixture.Today);
                previous = item.Expected;
                var expected = item.Expected is null ? "recusa" : QuestionTests.Describe(item.Expected);
                var got = read.Question is null ? "recusa" : QuestionTests.Describe(read.Question);
                if (got != expected && !(item.Misspelled && read.Question is null))
                {
                    wrong.Add($"[{seed}] {item.Text}\n    esperado: {expected}\n    lido:     {got} {read.Message}");
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} leituras erradas\n{string.Join('\n', wrong.Take(40))}");
    }

    /// <summary>Uma palavra que só acompanha não muda a leitura: no meio da frase pode até haver recusa, nunca outro pedido.</summary>
    [Fact]
    public void Palavra_comum_nao_muda_o_pedido()
    {
        string[] words =
        [
            "especificamente", "em específico", "exatamente", "detalhadamente", "por gentileza", "se possível", "certinho", "afinal", "realmente", "com precisão", "de forma detalhada", "resumidamente", "por exemplo", "pois",
            "necessariamente", "em particular", "justamente", "especialmente", "com calma", "de maneira simples", "sinceramente", "obviamente", "ok", "portanto", "novamente", "especifcamente",
        ];
        List<string> wrong = [];
        var (asked, refused) = (0, 0);
        foreach (var seed in Seeds)
        {
            var random = new Random(seed);
            foreach (var item in new RandomQuestions(seed).Take(Amount).Where(item => item is { Expected: not null, Misspelled: false, Follows: false }))
            {
                var parts = item.Text.TrimEnd('?', '.', '!', ' ').Split(' ');
                var at = random.Next(3) == 0 ? random.Next(1, parts.Length) : parts.Length;
                var word = words[random.Next(words.Length)];

                // Ninguém diz "ok" no meio do nome de um produto: ele abre ou fecha a frase.
                at = word == "ok" ? parts.Length : at;
                var said = string.Join(' ', [.. parts[..at], word, .. parts[at..]]);
                var read = data.Questions.Read(said, null, ImportBaseFixture.Today);
                asked++;
                refused += read.Question is null ? 1 : 0;
                if (read.Question is null ? at == parts.Length : QuestionTests.Describe(read.Question) != QuestionTests.Describe(item.Expected!))
                {
                    wrong.Add($"[{seed}] {said}\n    esperado: {QuestionTests.Describe(item.Expected!)}\n    lido:     {(read.Question is null ? read.Message : QuestionTests.Describe(read.Question))}");
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} leituras erradas\n{string.Join('\n', wrong.Take(40))}");
        Assert.True(refused * 50 < asked, $"{refused} recusas em {asked}");
    }

    /// <summary>Recalcula cada resposta direto dos registros de origem, sem a base nem as consultas do aplicativo.</summary>
    [Fact]
    public async Task Cada_numero_confere_com_a_soma_dos_registros()
    {
        List<string> wrong = [];
        foreach (var seed in Seeds)
        {
            ImportQuestion? previous = null;
            foreach (var item in new RandomQuestions(seed).Take(Amount))
            {
                var before = item.Follows ? previous : null;
                previous = item.Expected;
                if (item.Expected is null)
                {
                    continue;
                }

                var reply = await data.Assistant.AskAsync(item.Text, before, TestContext.Current.CancellationToken);
                if (reply.Answer is not { } answer)
                {
                    if (!item.Misspelled)
                    {
                        wrong.Add($"[{seed}] {item.Text}: {reply.Message}");
                    }

                    continue;
                }

                var expected = string.Join(" | ", Calculate(item.Expected));
                var got = string.Join(" | ", Shown(item.Expected, answer));
                if (expected != got)
                {
                    wrong.Add($"[{seed}] {item.Text}\n    esperado: {expected}\n    mostrado: {got}");
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} respostas erradas\n{string.Join('\n', wrong.Take(40))}");
    }

    private static IEnumerable<string> Shown(ImportQuestion question, Answer answer) => question switch
    {
        _ when answer.Table is { } table => [.. question.Kind is QuestionKind.Leaders or QuestionKind.Ranking ? [] : new[] { string.Join(" / ", table.Columns) }, .. table.Rows.Select(row => $"{row.Label}: {string.Join(" / ", row.Cells.Select(cell => cell.Text + (cell.Detail.Length > 0 ? $" ({cell.Detail})" : ""))).TrimEnd(' ', '/')}")],
        { Kind: QuestionKind.Total, Also.Count: > 0 } when answer.Figures.Count > 0 => [answer.Headline.Value, .. answer.Figures.Take(question.Also.Count).Select(figure => figure.Value)],
        { Kind: QuestionKind.Steps } when answer.Rows.Count > 0 => answer.Rows.Select(row => $"{row.Label}: {row.Value} {row.Detail}"),
        { Kind: QuestionKind.Evolution } when answer.Series.Count > 0 => answer.Series.Select(point => point.Text),
        { Kind: QuestionKind.Records } when answer.Rows.Count > 0 => answer.Rows.Select(row => row.Value),
        { By: not null, Kind: not QuestionKind.Count } when answer.Rows.Count > 0 => answer.Rows.Select(row => $"{row.Label}: {row.Value}"),
        _ => [answer.Headline.Value],
    };

    private IEnumerable<string> Calculate(ImportQuestion question)
    {
        var measure = question.Measure;
        var facts = Facts(question, question.Selection).ToArray();
        switch (question.Kind)
        {
            case QuestionKind.Total:
                return facts.Length == 0 ? ["Sem importações"] : question.Also.Prepend(measure).Select(item => Text(item, Value(item, facts)));
            case QuestionKind.Latest:
                return [facts.Length == 0 ? "Sem importações" : Month.FromIndex(facts.Max(fact => fact.Month.Index)).Label];
            case QuestionKind.Average:
                return [facts.Length == 0 ? "Sem importações" : Text(measure, ExactRatio.Create(Value(measure, facts)!.Value.Numerator, question.Selection.Period.Count))];
            case QuestionKind.Evolution:
                return facts.Length == 0 ? ["Sem importações"] : question.Selection.Period.Months.Select(month => Text(measure, Value(measure, [.. facts.Where(fact => fact.Month == month)])));
            case QuestionKind.Records:
                var records = facts.Select(fact => Value(measure, [fact])!.Value.Numerator);
                return facts.Length == 0 ? ["Sem importações"] : (question.Ascending ? records.Order() : records.OrderDescending()).Take(question.Rows).Select(value => Text(measure, value));
            case QuestionKind.Share:
                var whole = Facts(question, question.Selection with { Countries = [] }).ToArray();
                return [Value(Measure.Value, whole)!.Value.Numerator is { IsZero: false } all
                    ? ExactNumbers.Format(ExactRatio.Create(Value(Measure.Value, facts)!.Value.Numerator * 100, all), 1) + " %" : "—"];
            case QuestionKind.Steps:
                return Steps(question);
            case QuestionKind.Cross:
                return Cross(question, facts);
            case QuestionKind.Leaders:
                return Leaders(question, facts);
            case QuestionKind.Comparison:
                return Compare(question, facts);
            case QuestionKind.Ranking when question.Also.Count > 0:
                return Together(question, facts);
            default:
                return List(question, facts);
        }
    }

    private static IEnumerable<string> List(ImportQuestion question, TradeFact[] facts)
    {
        var by = question.By!.Value;
        var priced = question.Measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice;
        var periods = by == Dimension.Month ? question.Selection.Period.Months.ToDictionary(month => month.Label, _ => Array.Empty<TradeFact>()) : [];
        foreach (var group in facts.GroupBy(fact => Label(question, fact)))
        {
            periods[group.Key] = [.. group];
        }

        var items = periods.Select(pair => (Label: pair.Key, Facts: pair.Value, Value: Value(question.Measure, pair.Value))).Where(item => item.Value is not null).ToArray();
        if (priced && by is not (Dimension.Month or Dimension.Year or Dimension.Quarter or Dimension.Semester) && items.Any(item => item.Facts.Sum(fact => fact.Kg) >= 1000))
        {
            items = [.. items.Where(item => item.Facts.Sum(fact => fact.Kg) >= 1000)];
        }

        if (items.Length == 0)
        {
            return ["Sem importações"];
        }

        if (question.Kind == QuestionKind.Count)
        {
            return [items.Length.ToString(CultureInfo.InvariantCulture)];
        }

        var ordered = question.Chronological ? items.OrderByDescending(item => item.Facts.Max(fact => fact.Month.Index))
            : question.Ascending ? items.OrderBy(item => item.Value!.Value).ThenBy(item => item.Label, StringComparer.Ordinal)
            : items.OrderByDescending(item => item.Value!.Value).ThenBy(item => item.Label, StringComparer.Ordinal);
        return ordered.Take(question.Rows).Select(item => $"{item.Label}: {Text(question.Measure, item.Value)}");
    }

    private static bool IsTime(Dimension by) => by is Dimension.Month or Dimension.Quarter or Dimension.Semester or Dimension.Year;

    private static string LabelBy(ImportQuestion question, Dimension by, TradeFact fact) => Label(question with { By = by }, fact);

    private static string[] TimeLabels(ImportQuestion question, TradeFact any, Dimension by) =>
        [.. question.Selection.Period.Months.Select(month => LabelBy(question, by, any with { Month = month })).Distinct()];

    private static string Bare(Measure measure, TradeFact[] facts) => facts.Length == 0 && measure is not (Measure.Price or Measure.FobPrice or Measure.FreightPrice) ? "0"
        : Text(measure, Value(measure, facts)).Replace("US$ ", "", StringComparison.Ordinal).Replace(" kg", "", StringComparison.Ordinal);

    /// <summary>Soma célula por célula a partir dos registros, sem aproveitar os totais já feitos.</summary>
    private static IEnumerable<string> Cross(ImportQuestion question, TradeFact[] facts)
    {
        if (facts.Length == 0)
        {
            return ["Sem importações"];
        }

        var (by, across) = (question.By!.Value, question.Across!.Value);
        if (IsTime(across) && TimeLabels(question, facts[0], across).Length > 6)
        {
            (by, across) = (across, by);
        }

        var priced = question.Measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice;
        List<(string Title, string[] Labels)> Slots(Dimension dimension, int most, bool rows)
        {
            var labels = IsTime(dimension) ? rows ? [.. TimeLabels(question, facts[0], dimension).Reverse()] : TimeLabels(question, facts[0], dimension)
                : facts.GroupBy(fact => LabelBy(question, dimension, fact)).OrderByDescending(group => Value(priced ? Measure.Value : question.Measure, [.. group])!.Value).ThenBy(group => group.Key, StringComparer.Ordinal).Select(group => group.Key).ToArray();
            var fits = labels.Length <= most + 1;
            List<(string, string[])> slots = [.. (fits ? labels : labels[..most]).Select(label => (label, new[] { label }))];
            if (!fits)
            {
                slots.Add((IsTime(dimension) ? "Anteriores" : dimension is Dimension.Country or Dimension.State or Dimension.Place ? "Outras" : "Outros", labels[most..]));
            }

            return slots;
        }

        var columns = Slots(across, 5, rows: false);
        var closing = priced ? "Média" : "Total";
        string Row(string title, TradeFact[] own) => $"{title}: {string.Join(" / ", columns.Select(column => own.Where(fact => column.Labels.Contains(LabelBy(question, across, fact))).ToArray()).Append(own).Select(cell => Bare(question.Measure, cell)))}";
        return [string.Join(" / ", columns.Select(column => column.Title).Append(closing)),
            .. Slots(by, IsTime(by) ? 20 : question.Rows, rows: true).Select(row => Row(row.Title, [.. facts.Where(fact => row.Labels.Contains(LabelBy(question, by, fact)))])), Row(closing, facts)];
    }

    /// <summary>Um número por coluna, somado direto dos registros de cada linha.</summary>
    private static IEnumerable<string> Together(ImportQuestion question, TradeFact[] facts)
    {
        if (facts.Length == 0)
        {
            return ["Sem importações"];
        }

        var by = question.By!.Value;
        Measure[] measures = [question.Measure, .. question.Also];
        bool IsPrice(Measure measure) => measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice;
        var order = measures.Where(measure => !IsPrice(measure)).Append(Measure.Value).First();
        var labels = IsTime(by) ? [.. TimeLabels(question, facts[0], by).Reverse()]
            : facts.GroupBy(fact => LabelBy(question, by, fact)).OrderByDescending(group => Value(order, [.. group])!.Value).ThenBy(group => group.Key, StringComparer.Ordinal).Select(group => group.Key).ToArray();
        var most = IsTime(by) ? 20 : question.Rows;
        var shown = labels.Length <= most + 1 ? labels.Length : most;
        string Row(string title, TradeFact[] own) => $"{title}: {string.Join(" / ", measures.Select(measure => Bare(measure, own)))}";
        List<string> rows = [.. labels[..shown].Select(label => Row(label, [.. facts.Where(fact => LabelBy(question, by, fact) == label)]))];
        if (shown < labels.Length)
        {
            rows.Add(Row(IsTime(by) ? "Anteriores" : by is Dimension.Country or Dimension.State or Dimension.Place ? "Outras" : "Outros", [.. facts.Where(fact => labels[shown..].Contains(LabelBy(question, by, fact)))]));
        }

        return [.. rows, Row(measures.All(IsPrice) ? "Média" : "Total", facts)];
    }

    private static IEnumerable<string> Leaders(ImportQuestion question, TradeFact[] facts)
    {
        var (by, across, measure) = (question.By!.Value, question.Across!.Value, question.Measure);
        if (facts.Length == 0)
        {
            return ["Sem importações"];
        }

        var priced = measure is Measure.Price;
        var groups = facts.GroupBy(fact => LabelBy(question, across, fact)).ToArray();
        groups = IsTime(across) ? [.. groups.OrderByDescending(group => group.First().Month.Index)] : [.. groups.OrderByDescending(group => Value(Measure.Value, [.. group])!.Value).ThenBy(group => group.Key, StringComparer.Ordinal)];
        List<string> rows = [];
        foreach (var group in groups)
        {
            var items = group.GroupBy(fact => LabelBy(question, by, fact)).Select(item => (Label: item.Key, Facts: item.ToArray())).Where(item => Value(measure, item.Facts) is not null).ToArray();
            if (priced && items.Any(item => item.Facts.Sum(fact => fact.Kg) >= 1000))
            {
                items = [.. items.Where(item => item.Facts.Sum(fact => fact.Kg) >= 1000)];
            }

            items = [.. (question.Ascending ? items.OrderBy(item => Value(measure, item.Facts)!.Value) : items.OrderByDescending(item => Value(measure, item.Facts)!.Value)).ThenBy(item => item.Label, StringComparer.Ordinal).Take(question.Rows)];
            if (items.Length == 0)
            {
                continue;
            }

            string Part(TradeFact[] own) => priced ? Text(measure, Value(measure, own)) : Value(measure, [.. group])!.Value.Numerator is { IsZero: false } whole ? ExactNumbers.Format(ExactRatio.Create(Value(measure, own)!.Value.Numerator * 100, whole), 1) + " %" : "—";
            rows.Add($"{group.Key}: " + (question.Rows > 1 ? string.Join(" / ", Enumerable.Range(0, question.Rows).Select(place => place < items.Length ? $"{items[place].Label} ({Part(items[place].Facts)})" : "")).TrimEnd(' ', '/')
                : $"{items[0].Label} / {Bare(measure, items[0].Facts)} / {(priced ? $"{ExactNumbers.Format(items[0].Facts.Sum(fact => fact.Kg))} kg" : Part(items[0].Facts))}"));
        }

        // O cabeçalho tem nomes de colunas, não números.
        return rows.Take(20);
    }

    private IEnumerable<string> Steps(ImportQuestion question)
    {
        var (size, name) = question.By switch { Dimension.Month => (1, ""), Dimension.Quarter => (3, "trimestre"), Dimension.Semester => (6, "semestre"), _ => (12, "") };
        var (first, last) = (question.Selection.Period.Start, question.Selection.Period.End);
        if (!Facts(question, question.Selection).Any())
        {
            return ["Sem importações"];
        }

        List<(string Label, ExactRatio? Change, ExactRatio? Percent)> steps = [];
        for (var start = first; start.Index + size - 1 <= last.Index; start = start.Add(1))
        {
            if ((start.Number - 1) % size != 0)
            {
                continue;
            }

            ExactRatio? Of(Month from) => Value(question.Measure, [.. Facts(question, question.Selection with { Period = new MonthRange(from, from.Add(size - 1)) })]);
            var now = Of(start);
            var then = start.Year == 2023 && start.Number <= size ? null : Of(start.Add(-size));
            ExactRatio? change = now is { } a && then is { } b ? Minus(a, b) : null;
            var label = size == 1 ? start.Label : size == 12 ? $"{start.Year}" : $"{((start.Number - 1) / size) + 1}º {name} de {start.Year}";
            steps.Add((label, change, change is { } c && !then!.Value.Numerator.IsZero ? ExactRatio.Create(c.Numerator * then.Value.Denominator * 100, c.Denominator * then.Value.Numerator) : null));
        }

        steps = question.Turn switch
        {
            Turn.Rise => [.. steps.Where(step => step.Change is { Numerator.Sign: > 0 })],
            Turn.Fall => [.. steps.Where(step => step.Change is { Numerator.Sign: < 0 })],
            _ => steps,
        };
        steps = question.Chronological ? [.. steps.AsEnumerable().Reverse()] : question.Turn == Turn.Fall ? [.. steps.OrderBy(step => step.Change!.Value)] : [.. steps.OrderByDescending(step => step.Change!.Value)];
        return steps.Count > 0 ? steps.Take(question.Rows).Select(step => $"{step.Label}: {(step.Change is { } change ? Signed(question.Measure, change) : "—")} {(step.Percent is null ? "—" : ExactNumbers.Signed(step.Percent, 1) + " %")}")
            : [question.Turn == Turn.Fall ? "Nenhuma queda" : "Nenhuma alta"];
    }

    private string[] Compare(ImportQuestion question, TradeFact[] facts)
    {
        var before = Facts(question, question.Selection with { Period = question.Baseline! }).ToArray();
        if (question.By is null)
        {
            var (now, then) = (Value(question.Measure, facts), Value(question.Measure, before));
            return [now is not { } current || then is not { } old ? "Sem comparação"
                : old.Numerator.IsZero ? Signed(question.Measure, Minus(current, old))
                : ExactNumbers.Signed(ExactRatio.Create(((current.Numerator * old.Denominator) - (old.Numerator * current.Denominator)) * 100, current.Denominator * old.Numerator), 1) + " %"];
        }

        var changes = facts.Concat(before).Select(fact => Label(question, fact)).Distinct().Select(label =>
                (Label: label, Change: Minus(Value(question.Measure, [.. facts.Where(fact => Label(question, fact) == label)])!.Value, Value(question.Measure, [.. before.Where(fact => Label(question, fact) == label)])!.Value)))
            .Where(item => question.Ascending ? item.Change.Numerator.Sign < 0 : item.Change.Numerator.Sign > 0).ToArray();
        return changes.Length == 0 ? [question.Ascending ? "Nenhuma queda" : "Nenhuma alta"]
            : [.. (question.Ascending ? changes.OrderBy(item => item.Change) : changes.OrderByDescending(item => item.Change)).ThenBy(item => item.Label, StringComparer.Ordinal)
                .Take(question.Rows).Select(item => $"{item.Label}: {Signed(question.Measure, item.Change)}")];
    }

    private IEnumerable<TradeFact> Facts(ImportQuestion question, Selection selection) => data.Facts.Where(fact => !question.Except.Any(gone =>
            gone.Codes.Contains(fact.Code) && (gone.Countries.Count == 0 || gone.Countries.Contains(SourceLabels.Country(fact.Country))) && (gone.States.Count == 0 || gone.States.Contains(SourceLabels.State(fact.State)))) &&
        fact.Base == selection.Base && fact.Month >= selection.Period.Start && fact.Month <= selection.Period.End
        && (selection.Codes.Count == 0 || selection.Codes.Contains(fact.Code)) && (selection.Countries.Count == 0 || selection.Countries.Contains(SourceLabels.Country(fact.Country)))
        && (selection.States.Count == 0 || selection.States.Contains(SourceLabels.State(fact.State))) && (selection.Places.Count == 0 || selection.Places.Contains(fact.Place)));

    private static string Label(ImportQuestion question, TradeFact fact) => question.By switch
    {
        Dimension.Country => SourceLabels.Country(fact.Country),
        Dimension.Product => $"{ImportCatalog.ProductName(fact.Code, fact.Description)} · {fact.Code}",
        Dimension.State => SourceLabels.State(fact.State),
        Dimension.Place => fact.Base == ImportBase.Municipal ? fact.Place : fact.Place[(fact.Place.IndexOf('-', StringComparison.Ordinal) + 2)..],
        Dimension.Month => fact.Month.Label,
        Dimension.Quarter => PartLabel(question, fact, 3, "trimestre"),
        Dimension.Semester => PartLabel(question, fact, 6, "semestre"),
        Dimension.Continent => SourceLabels.Country(fact.Country) switch
        {
            "Alemanha" or "Bélgica" or "Holanda" => "Europa",
            "Arábia Saudita" => "Oriente Médio",
            "África do Sul" => "África",
            "Estados Unidos" => "América do Norte",
            _ => "Ásia sem Oriente Médio",
        },
        Dimension.Region => SourceLabels.State(fact.State) switch { "SP" or "RJ" => "Sudeste", "BA" or "PE" => "Nordeste", _ => "Sul" },
        _ => YearLabel([.. question.Selection.Period.Months.Where(month => month.Year == fact.Month.Year)]),
    };

    private static string PartLabel(ImportQuestion question, TradeFact fact, int size, string name)
    {
        var part = (fact.Month.Number - 1) / size;
        Month[] months = [.. question.Selection.Period.Months.Where(month => month.Year == fact.Month.Year && (month.Number - 1) / size == part)];
        return months.Length == size ? $"{part + 1}º {name} de {fact.Month.Year}" : YearLabel(months);
    }

    private static string YearLabel(Month[] months) => months.Length == 12 ? $"{months[0].Year}" : months.Length == 1 ? months[0].ShortLabel : $"{months[0].ShortLabel} – {months[^1].ShortLabel}";

    private static ExactRatio? Value(Measure measure, IReadOnlyCollection<TradeFact> facts)
    {
        BigInteger Sum(Func<TradeFact, long> field) => facts.Aggregate(BigInteger.Zero, (sum, fact) => sum + field(fact));
        var (fob, freight, insurance, kg) = (Sum(fact => fact.FobCents), Sum(fact => fact.FreightCents ?? 0), Sum(fact => fact.InsuranceCents ?? 0), Sum(fact => fact.Kg));
        return measure switch
        {
            Measure.Fob => fob,
            Measure.Freight => freight,
            Measure.Insurance => insurance,
            Measure.Weight => kg,
            Measure.Records => (BigInteger)facts.Count,
            Measure.Price => ExactRatio.Create(fob + freight + insurance, 100 * kg),
            Measure.FobPrice => ExactRatio.Create(fob, 100 * kg),
            Measure.FreightPrice => ExactRatio.Create(freight, 100 * kg),
            _ => fob + freight + insurance,
        };
    }

    private static ExactRatio Minus(ExactRatio left, ExactRatio right) =>
        ExactRatio.Create((left.Numerator * right.Denominator) - (right.Numerator * left.Denominator), left.Denominator * right.Denominator)!.Value;

    private static string Signed(Measure measure, ExactRatio value) =>
        (value.Numerator.Sign < 0 ? "-" : value.Numerator.Sign > 0 ? "+" : "") + Text(measure, ExactRatio.Create(BigInteger.Abs(value.Numerator), value.Denominator));

    private static string Text(Measure measure, ExactRatio? value) => value is not { } number ? "—" : measure switch
    {
        Measure.Weight => ExactNumbers.Format(number.RoundScaled(0)) + " kg",
        Measure.Records => ExactNumbers.Format(number, 0),
        Measure.Price or Measure.FobPrice or Measure.FreightPrice => "US$ " + ExactNumbers.Format(number, 3),
        _ => ExactNumbers.CompactMoney(number.RoundScaled(0)),
    };
}
