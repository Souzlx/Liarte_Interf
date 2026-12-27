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
        { Kind: QuestionKind.Evolution } when answer.Series.Count > 0 => answer.Series.Select(point => point.Text),
        { Kind: QuestionKind.Records } when answer.Rows.Count > 0 => answer.Rows.Select(row => row.Value),
        { By: not null, Kind: not QuestionKind.Count } when answer.Rows.Count > 0 => answer.Rows.Select(row => $"{row.Label}: {row.Value}"),
        _ => [answer.Headline.Value],
    };

    private IEnumerable<string> Calculate(ImportQuestion question)
    {
        var measure = question.Measure;
        var facts = Facts(question.Selection).ToArray();
        switch (question.Kind)
        {
            case QuestionKind.Total:
                return [facts.Length == 0 ? "Sem importações" : Text(measure, Value(measure, facts))];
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
                var whole = Facts(question.Selection with { Countries = [] }).ToArray();
                return [Value(Measure.Value, whole)!.Value.Numerator is { IsZero: false } all
                    ? ExactNumbers.Format(ExactRatio.Create(Value(Measure.Value, facts)!.Value.Numerator * 100, all), 1) + " %" : "—"];
            case QuestionKind.Comparison:
                return Compare(question, facts);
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

    private string[] Compare(ImportQuestion question, TradeFact[] facts)
    {
        var before = Facts(question.Selection with { Period = question.Baseline! }).ToArray();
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

    private IEnumerable<TradeFact> Facts(Selection selection) => data.Facts.Where(fact =>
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
