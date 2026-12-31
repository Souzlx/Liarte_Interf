using System.Numerics;
using System.Text.RegularExpressions;
using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Application;

/// <summary>
/// Executa um pedido fechado na base local. Só lê, e cada resposta usa uma única revisão.
/// </summary>
public sealed partial class ImportOperations(IImportReader reader, IImportSnapshotReader snapshots)
{
    /// <summary>Abaixo disso o preço por quilo de uma origem não serve de comparação. É a mesma regra da tela de Importações.</summary>
    private const int RelevantKg = 1000;

    public async Task<Answer> ExecuteAsync(ImportQuestion question, RevisionInfo revision, CancellationToken cancellationToken)
    {
        question = question.Validated();
        if (question.Kind == QuestionKind.Records)
        {
            var records = await RecordsAsync(question, revision, cancellationToken).ConfigureAwait(false);
            return await snapshots.ReadSnapshotAsync(question.Selection.Period, records.Revision.Id, snapshot => records with { Overview = Overview(records, snapshot) }, cancellationToken).ConfigureAwait(false);
        }

        var period = question.Selection.Period;
        var whole = question.Baseline is { } baseline
            ? new MonthRange(baseline.Start < period.Start ? baseline.Start : period.Start, baseline.End > period.End ? baseline.End : period.End)
            : question.Kind == QuestionKind.Steps ? Reach(question, revision.Coverage)
            : period;
        return await snapshots.ReadSnapshotAsync(whole, revision.Id, snapshot =>
        {
            var read = question.Except.Count == 0 ? snapshot : new ExceptSnapshot(snapshot, question.Except);
            var answer = Answer(question, read);
            return answer with { Overview = Overview(answer, read) };
        }, cancellationToken).ConfigureAwait(false);
    }

    private static Answer Answer(ImportQuestion question, IImportSnapshot snapshot) => question.Kind switch
    {
        QuestionKind.Steps => Steps(question, snapshot),
        QuestionKind.Cross => Cross(question, snapshot),
        QuestionKind.Leaders => Leaders(question, snapshot),
        QuestionKind.Ranking when question.Also.Count > 0 => Several(question, snapshot),
        QuestionKind.Ranking or QuestionKind.Count => Ranking(question, snapshot),
        QuestionKind.Share => question.Baseline is null ? Share(question, snapshot) : ShareChange(question, snapshot),
        QuestionKind.Turnover => Turnover(question, snapshot),
        QuestionKind.Comparison => question.By is null ? Comparison(question, snapshot) : Changes(question, snapshot),
        QuestionKind.Evolution or QuestionKind.Average => Evolution(question, snapshot),
        QuestionKind.Latest => Latest(question, snapshot),
        _ => Total(question, snapshot),
    };

    private static Answer Total(ImportQuestion question, IImportSnapshot snapshot)
    {
        var analysis = snapshot.Analyze(question.Selection);
        return Build(question, snapshot.Revision, analysis.Codes, analysis.Total.Records == 0
            ? new Figure(Name(question), "Sem importações")
            : Headline(question, analysis.Total)) with
        {
            Figures = analysis.Total.Records == 0 ? [] : Others(question, analysis.Total),
        };
    }

    private static Answer Latest(ImportQuestion question, IImportSnapshot snapshot)
    {
        var analysis = snapshot.Analyze(question.Selection);
        var month = question.Ascending ? analysis.Months.FirstOrDefault(item => item.Total.Records > 0) : analysis.Months.LastOrDefault(item => item.Total.Records > 0);
        var title = question.Ascending ? "Primeira importação" : "Última importação";
        if (month is null)
        {
            return Build(question, snapshot.Revision, analysis.Codes, new Figure(title, "Sem importações"));
        }

        var found = question with { Selection = question.Selection with { Period = new MonthRange(month.Month, month.Month) } };
        return Build(found, snapshot.Revision, analysis.Codes, new Figure(title, month.Month.Label)) with
        {
            Figures = [Headline(question, month.Total), .. Others(question, month.Total)],
            Notice = Join(question.Ascending && month.Month == snapshot.Revision.Coverage.Start ? $"A base começa em {month.Month.InlineLabel}: pode haver importações anteriores." : "", Notices(found)),
        };
    }

    private static Answer Ranking(ImportQuestion question, IImportSnapshot snapshot)
    {
        var by = question.By!.Value;
        var (groups, total, codes) = Group(question.Selection, by, snapshot);
        var additive = IsAdditive(question.Measure);
        var items = groups.Where(item => (item.Total.Records > 0 || by is Dimension.Month) && Of(question.Measure, item.Total) is not null).ToList();
        var notice = "";
        if (!additive && !ImportQuestion.IsTime(by))
        {
            var relevant = items.Where(item => item.Total.Kg >= RelevantKg).ToList();
            if (relevant.Count > 0 && relevant.Count < items.Count)
            {
                var left = items.Count - relevant.Count;
                notice = $"{left} com menos de 1.000 kg {(left == 1 ? "ficou" : "ficaram")} de fora.";
                items = relevant;
            }
        }

        // Empates seguem o nome, para a mesma pergunta dar sempre a mesma ordem.
        var ordered = question.Chronological ? items.AsEnumerable().Reverse()
            : question.Ascending
            ? items.OrderBy(item => Of(question.Measure, item.Total)!.Value).ThenBy(item => item.Label, StringComparer.Ordinal)
            : items.OrderByDescending(item => Of(question.Measure, item.Total)!.Value).ThenBy(item => item.Label, StringComparer.Ordinal);
        var rows = ordered.Take(question.Rows).Select(item =>
        {
            var share = additive ? Percentage(Of(question.Measure, item.Total), Of(question.Measure, total)) : null;
            return new AnswerRow(item.Label, Text(question.Measure, item.Total), additive ? Percent(share) : Weight(item.Total.Kg), share);
        }).ToArray();
        var name = Plural(by, question.Selection.Base);
        var headline = rows.Length == 0 ? new Figure(Name(question), "Sem importações")
            : question.Kind == QuestionKind.Count ? new Figure(name, ExactNumbers.Format(items.Count))
            : new Figure(Name(question), rows[0].Label, "", $"{rows[0].Value} · {rows[0].Detail}");
        return Build(question, snapshot.Revision, codes, headline) with
        {
            Rows = rows,
            Notice = Join(notice, Notices(question)),
            Figures = rows.Length == 0 ? []
                : question.Kind == QuestionKind.Count ? [Headline(question, total)]
                : [Headline(question, total) with { Title = additive ? "Total" : "Média" }, new Figure(name, ExactNumbers.Format(items.Count))],
        };
    }

    private static Answer Share(ImportQuestion question, IImportSnapshot snapshot)
    {
        var selection = question.Selection;
        var measure = IsAdditive(question.Measure) ? question.Measure : Measure.Value;
        var (part, total, share) = Portion(selection, measure, snapshot);
        return Build(question, snapshot.Revision, part.Codes, new Figure($"Participação, {Name(question with { Measure = measure })}", Percent(share))) with
        {
            Figures = [Figure(measure, selection.Base, part.Total), Figure(measure, selection.Base, total) with { Title = $"Total, {Whole(selection)}" }],
        };
    }

    /// <summary>O todo é o mesmo recorte sem a restrição de que se fala.</summary>
    private static (MarketAnalysis Part, Aggregate Total, ExactRatio? Share) Portion(Selection selection, Measure measure, IImportSnapshot snapshot)
    {
        var part = snapshot.Analyze(selection);
        var total = snapshot.Analyze(selection.Whole).Total;
        return (part, total, Percentage(Of(measure, part.Total), Of(measure, total)));
    }

    /// <summary>A diferença entre duas participações é em pontos percentuais, não em porcentagem.</summary>
    private static Answer ShareChange(ImportQuestion question, IImportSnapshot snapshot)
    {
        var measure = IsAdditive(question.Measure) ? question.Measure : Measure.Value;
        var now = Portion(question.Selection, measure, snapshot);
        var then = Portion(question.Selection with { Period = question.Baseline! }, measure, snapshot);
        var title = $"Participação, {Name(question with { Measure = measure })}";
        var points = Difference(now.Share, then.Share);
        return Build(question, snapshot.Revision, [.. now.Part.Codes.Union(then.Part.Codes).Order(StringComparer.Ordinal)], points is null
            ? new Figure(title, "Sem comparação", "", $"Sem importações em {(now.Share is null ? question.Selection.Period : question.Baseline!).ShortLabel}")
            : new Figure(title, Percent(now.Share), "", $"{ExactNumbers.Signed(points, 1)} p.p.")) with
        {
            Figures =
            [
                new Figure(question.Selection.Period.ShortLabel, Percent(now.Share), "", Text(measure, now.Part.Total)),
                new Figure(question.Baseline!.ShortLabel, Percent(then.Share), "", Text(measure, then.Part.Total)),
            ],
        };
    }

    /// <summary>Quem aparece num período e não no outro, do maior para o menor.</summary>
    private static Answer Turnover(ImportQuestion question, IImportSnapshot snapshot)
    {
        var by = question.By!.Value;
        var measure = IsAdditive(question.Measure) ? question.Measure : Measure.Value;
        var (current, _, codes) = Group(question.Selection, by, snapshot);
        var (before, _, previousCodes) = Group(question.Selection with { Period = question.Baseline! }, by, snapshot);
        var (kept, gone) = question.Ascending ? (current, before) : (before, current);
        var known = kept.Where(item => item.Total.Records > 0).Select(item => item.Label).ToHashSet(StringComparer.Ordinal);
        var items = gone.Where(item => item.Total.Records > 0 && !known.Contains(item.Label)).OrderByDescending(item => Of(measure, item.Total)!.Value).ThenBy(item => item.Label, StringComparer.Ordinal).ToArray();
        return Build(question, snapshot.Revision, [.. codes.Union(previousCodes).Order(StringComparer.Ordinal)],
            new Figure($"{Plural(by, question.Selection.Base)} que {(question.Ascending ? "saíram" : "entraram")}", ExactNumbers.Format(items.Length))) with
        {
            Rows = [.. items.Take(question.Rows).Select(item => new AnswerRow(item.Label, Text(measure, item.Total), measure == Measure.Weight ? Text(Measure.Value, item.Total) : Text(Measure.Weight, item.Total)))],
        };
    }

    private static Answer Comparison(ImportQuestion question, IImportSnapshot snapshot)
    {
        var current = snapshot.Analyze(question.Selection);
        var before = snapshot.Analyze(question.Selection with { Period = question.Baseline! });
        var (now, then) = (Of(question.Measure, current.Total), Of(question.Measure, before.Total));
        var change = ExactRatio.Change(now, then);
        var difference = Difference(now, then);
        if (difference is null)
        {
            // Sem registros não há preço: o traço sozinho não diria o que falta.
            var missing = now is null ? question.Selection.Period : question.Baseline!;
            return Build(question, snapshot.Revision, [.. current.Codes.Union(before.Codes).Order(StringComparer.Ordinal)],
                new Figure($"Variação, {Name(question)}", "Sem comparação", "", $"Sem {Name(question)} em {missing.ShortLabel}")) with
            {
                Figures = [Figure(question.Measure, question.Selection.Base, now is null ? before.Total : current.Total) with { Title = (now is null ? question.Baseline! : question.Selection.Period).ShortLabel }],
            };
        }

        return Build(question, snapshot.Revision, [.. current.Codes.Union(before.Codes).Order(StringComparer.Ordinal)],
            change is null
                ? new Figure($"Diferença, {Name(question)}", Text(question.Measure, difference, signed: true))
                : new Figure($"Variação, {Name(question)}", ExactNumbers.Signed(change, 1) + " %", "", Text(question.Measure, difference, signed: true))) with
        {
            Figures =
            [
                Figure(question.Measure, question.Selection.Base, current.Total) with { Title = question.Selection.Period.ShortLabel },
                Figure(question.Measure, question.Selection.Base, before.Total) with { Title = question.Baseline!.ShortLabel },
            ],
        };
    }

    /// <summary>Quem mais mudou entre os dois períodos, pela diferença absoluta: percentual sobre quase nada não informa.</summary>
    private static Answer Changes(ImportQuestion question, IImportSnapshot snapshot)
    {
        var by = question.By!.Value;
        var (current, total, codes) = Group(question.Selection, by, snapshot);
        var (before, previousTotal, previousCodes) = Group(question.Selection with { Period = question.Baseline! }, by, snapshot);
        var old = before.ToDictionary(item => item.Label, item => item.Total, StringComparer.Ordinal);
        var empty = Aggregate.Empty(question.Selection.Base);
        var labels = current.Select(item => item.Label).Union(old.Keys, StringComparer.Ordinal);
        var now = current.ToDictionary(item => item.Label, item => item.Total, StringComparer.Ordinal);
        var items = labels.Select(label =>
        {
            var (after, prior) = (Of(question.Measure, now.GetValueOrDefault(label, empty)), Of(question.Measure, old.GetValueOrDefault(label, empty)));
            return (Label: label, Difference: Difference(after, prior), Change: ExactRatio.Change(after, prior));
        }).Where(item => item.Difference is { } value && (question.Ascending ? value.Numerator.Sign < 0 : value.Numerator.Sign > 0)).ToArray();
        var ordered = question.Ascending
            ? items.OrderBy(item => item.Difference!.Value).ThenBy(item => item.Label, StringComparer.Ordinal)
            : items.OrderByDescending(item => item.Difference!.Value).ThenBy(item => item.Label, StringComparer.Ordinal);
        var rows = ordered.Take(question.Rows).Select(item => new AnswerRow(
            item.Label, Text(question.Measure, item.Difference, signed: true), item.Change is null ? "—" : ExactNumbers.Signed(item.Change, 1) + " %")).ToArray();
        return Build(question, snapshot.Revision, [.. codes.Union(previousCodes).Order(StringComparer.Ordinal)], rows.Length == 0
            ? new Figure(Name(question), question.Ascending ? "Nenhuma queda" : "Nenhuma alta")
            : new Figure($"Maior {(question.Ascending ? "queda" : "alta")}, {Name(question)}", rows[0].Label, "", $"{rows[0].Value} · {rows[0].Detail}")) with
        {
            Rows = rows,
            Figures =
            [
                Figure(question.Measure, question.Selection.Base, total) with { Title = question.Selection.Period.ShortLabel },
                Figure(question.Measure, question.Selection.Base, previousTotal) with { Title = question.Baseline!.ShortLabel },
            ],
        };
    }

    private static Answer Evolution(ImportQuestion question, IImportSnapshot snapshot)
    {
        var analysis = snapshot.Analyze(question.Selection);
        if (analysis.Total.Records == 0)
        {
            return Build(question, snapshot.Revision, analysis.Codes, new Figure(Name(question), "Sem importações"));
        }

        var series = analysis.Months.Select(month => new AnswerPoint(month.Month, Of(question.Measure, month.Total), Text(question.Measure, month.Total))).ToArray();
        var known = series.Where(point => point.Value is not null).ToArray();
        var last = series[^1];
        var change = ExactRatio.Change(last.Value, series.Length > 1 ? series[^2].Value : null);
        List<Figure> figures = [];
        if (IsAdditive(question.Measure))
        {
            figures.Add(Headline(question, analysis.Total) with { Title = "Total" });
            figures.Add(new Figure("Média mensal", Text(question.Measure, Over(Of(question.Measure, analysis.Total), series.Length))));
        }
        else
        {
            figures.Add(Headline(question, analysis.Total) with { Title = "Média do período" });
        }

        if (known.Length > 1)
        {
            var (highest, lowest) = (known.MaxBy(point => point.Value!.Value)!, known.MinBy(point => point.Value!.Value)!);
            figures.Add(new Figure($"Maior, {highest.Month.ShortLabel}", highest.Text));
            figures.Add(new Figure($"Menor, {lowest.Month.ShortLabel}", lowest.Text));
        }

        if (question.Kind == QuestionKind.Average)
        {
            var average = figures.First(figure => figure.Title.StartsWith("Média", StringComparison.Ordinal));
            figures.Remove(average);
            return Build(question, snapshot.Revision, analysis.Codes, average with { Title = $"{average.Title}, {Name(question)}" }) with { Series = series, Figures = figures };
        }

        return Build(question, snapshot.Revision, analysis.Codes, new Figure(
            $"{Name(question)} em {last.Month.InlineLabel}", last.Text, "", change is null ? "" : $"{ExactNumbers.Signed(change, 1)} % no mês")) with
        {
            Series = series,
            Figures = figures,
        };
    }

    private async Task<Answer> RecordsAsync(ImportQuestion question, RevisionInfo revision, CancellationToken cancellationToken)
    {
        var sort = question.Measure switch
        {
            Measure.Fob => SortColumn.Fob,
            Measure.Freight => SortColumn.Freight,
            Measure.Insurance => SortColumn.Insurance,
            Measure.Weight => SortColumn.Weight,
            Measure.Price or Measure.FobPrice or Measure.FreightPrice => SortColumn.UnitPrice,
            _ => question.Selection.Base == ImportBase.Municipal ? SortColumn.Fob : SortColumn.Cif,
        };
        question = question with { Measure = sort == SortColumn.UnitPrice ? Measure.Price : question.Measure == Measure.Records ? Measure.Value : question.Measure };
        var selection = question.Selection with { Sort = sort, Descending = !question.Ascending, Page = 1, PageSize = 25 };
        var result = await reader.QueryAsync(selection, revision.Id, cancellationToken).ConfigureAwait(false);
        var rows = result.Records.Rows.Select(record => (Record: record, Total: Single(record))).Where(item => Of(question.Measure, item.Total) is not null)
            .Take(question.Rows).Select(item => new AnswerRow(
                string.Join(" · ", new[] { item.Record.Fact.Month.ShortLabel, item.Record.Product, item.Record.Country, item.Record.StateCode, PlaceName(item.Record.Fact.Place) }),
                Text(question.Measure, item.Total), question.Measure == Measure.Weight ? Text(Measure.Value, item.Total) : Weight(item.Record.Fact.Kg))).ToArray();
        question = question with { Selection = question.Selection with { Sort = sort, Descending = !question.Ascending } };
        return Build(question, result.Revision, result.Analysis.Codes, rows.Length == 0
            ? new Figure(Name(question), "Sem importações")
            : new Figure($"{(question.Ascending ? "Menor" : "Maior")} registro, {Name(question)}", rows[0].Value, "", rows[0].Label)) with
        {
            Rows = rows,
            Figures = rows.Length == 0 ? [] : [new Figure("Registros", ExactNumbers.Format(result.Records.Total)), .. new[] { Measure.Value, Measure.Weight, Measure.Price }.Select(
                measure => Figure(measure, selection.Base, result.Analysis.Total)).Select(figure => figure with { Title = figure.Title.StartsWith("CIF", StringComparison.Ordinal) || figure.Title.StartsWith("FOB", StringComparison.Ordinal) ? figure.Title + " médio" : figure.Title + " total" })],
        };
    }

    /// <summary>Origem e mês saem da análise da tela; as demais dimensões somam os registros da mesma transação.</summary>
    private static (IReadOnlyList<(string Label, Aggregate Total)> Groups, Aggregate Total, IReadOnlyList<string> Codes) Group(
        Selection selection, Dimension by, IImportSnapshot snapshot)
    {
        var analysis = snapshot.Analyze(selection);
        var empty = Aggregate.Empty(selection.Base);
        switch (by)
        {
            case Dimension.Country:
                return ([.. analysis.Origins.Select(origin => (origin.Country, origin.Total))], analysis.Total, analysis.Codes);
            case Dimension.Month or Dimension.Year or Dimension.Quarter or Dimension.Semester:
                return ([.. Parts(selection.Period, by).Select(part => (part.Label, Sum(analysis, part.Range)))], analysis.Total, analysis.Codes);
            case Dimension.Continent:
                return ([.. analysis.Origins.GroupBy(origin => Regions.ContinentOf(origin.Country), StringComparer.Ordinal).Select(continent => (
                    continent.Key, continent.Aggregate(empty, (sum, origin) => sum + origin.Total)))], analysis.Total, analysis.Codes);
        }

        var groups = new Dictionary<string, Aggregate>(StringComparer.Ordinal);
        foreach (var record in selection.Period.Months.SelectMany(month => snapshot.Read(selection, month)))
        {
            var label = Label(record, by, selection.Base);
            groups[label] = groups.GetValueOrDefault(label, empty) + Single(record);
        }

        return ([.. groups.Select(pair => (pair.Key, pair.Value))], analysis.Total, analysis.Codes);
    }

    private static string Label(ImportRecord record, Dimension by, ImportBase importBase) => by switch
    {
        Dimension.Country => record.Country,
        Dimension.Continent => Regions.ContinentOf(record.Country),
        Dimension.Product when importBase == ImportBase.Municipal => $"SH4 {record.Fact.Code}",
        Dimension.Product => $"{record.Product} · {record.Fact.Code}",
        Dimension.State => record.StateCode,
        Dimension.Region => Regions.RegionOf(record.StateCode),
        _ => PlaceName(record.Fact.Place),
    };

    /// <summary>Os meses, trimestres, semestres ou anos de um período. Uma parte incompleta mostra os meses que tem.</summary>
    private static IReadOnlyList<(string Label, MonthRange Range, bool IsWhole)> Parts(MonthRange period, Dimension by)
    {
        var size = Size(by);
        return [.. period.Months.GroupBy(month => (month.Year, Part: (month.Number - 1) / size)).Select(part =>
        {
            var range = new MonthRange(part.First(), part.Last());
            return (size == 1 ? range.Start.Label
                : range.Count < size ? range.ShortLabel
                : size == 12 ? $"{part.Key.Year}" : $"{part.Key.Part + 1}º {(size == 3 ? "trimestre" : "semestre")} de {part.Key.Year}", range, range.Count == size);
        })];
    }

    private static int Size(Dimension by) => by switch { Dimension.Month => 1, Dimension.Quarter => 3, Dimension.Semester => 6, _ => 12 };

    private static Aggregate Sum(MarketAnalysis analysis, MonthRange range) =>
        analysis.Months.Where(month => month.Month >= range.Start && month.Month <= range.End).Aggregate(Aggregate.Empty(analysis.Base), (sum, month) => sum + month.Total);

    private static Aggregate Single(ImportRecord record) => new(
        record.Fact.FobCents, record.Fact.FreightCents, record.Fact.InsuranceCents, record.Fact.Kg, 1, record.Fact.Kg == 0 ? record.ValueCents : 0);

    private static Answer Build(ImportQuestion question, RevisionInfo revision, IReadOnlyList<string> codes, Figure headline) => new()
    {
        Question = question,
        Revision = revision,
        Headline = headline,
        Scope = Scope(question, codes),
        Notice = Notices(question),
    };

    private static string Scope(ImportQuestion question, IReadOnlyList<string> codes) =>
        string.Join(" · ", new[] { Subject(question, codes), Span(question), question.Selection.Base == ImportBase.Municipal ? "base municipal" : "" }.Where(part => part.Length > 0));

    private static string Span(ImportQuestion question) =>
        question.Baseline is null ? question.Selection.Period.ShortLabel : $"{question.Selection.Period.ShortLabel} e {question.Baseline.ShortLabel}";

    /// <summary>O recorte sem o período.</summary>
    private static string Subject(ImportQuestion question, IReadOnlyList<string> codes)
    {
        var selection = question.Selection;
        var municipal = selection.Base == ImportBase.Municipal;
        var names = municipal ? [.. selection.Codes.Select(code => "SH4 " + code)]
            : selection.Codes.Select(code => ImportCatalog.ProductName(code, code)).Distinct(StringComparer.Ordinal).ToArray();
        List<string> parts = [names.Length == 0 ? codes.Count > 1 ? "Produtos acompanhados" : "" : Part(question, Dimension.Product, names, "produtos")];
        parts.Add(Part(question, Dimension.Country, selection.Countries, "origens"));
        parts.Add(Part(question, Dimension.State, selection.States, "UFs"));
        parts.Add(Part(question, Dimension.Place, [.. selection.Places.Select(PlaceName)], municipal ? "municípios" : "URFs"));
        parts.AddRange(question.Except.Select(exclusion => $"sem {exclusion.Label}"));
        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    private static string Part(ImportQuestion question, Dimension dimension, IReadOnlyList<string> values, string noun) =>
        !question.Cuts.TryGetValue(dimension, out var cut) ? List(values, noun)
        : string.Join(' ', new[] { List(cut.Of, noun), cut.Without.Count == 0 ? "" : $"sem {List(cut.Without, noun)}" }.Where(part => part.Length > 0));

    private static string List(IReadOnlyList<string> values, string noun) => values.Count switch
    {
        0 => "",
        <= 3 => string.Join(", ", values),
        _ => $"{string.Join(", ", values.Take(2))} e mais {values.Count - 2} {noun}",
    };

    private static string Notices(ImportQuestion question) => Join(
        question.Selection is { Base: ImportBase.Municipal, Codes.Count: > 0 } ? "Por município, a fonte publica só o grupo SH4, que reúne outros produtos." : "",
        question.AsksAboutCompany ? "São as importações do Brasil, não só as da empresa." : "",
        question.Kind == QuestionKind.Records || question.Measure == Measure.Records ? "A fonte soma cada mês por produto, país, UF e local; não separa embarques." : "",
        question.RegionNotice,
        question.AsksAboutSellers ? "O Comex Stat mostra o país, não a empresa que vendeu." : "");

    private static string Join(params string[] notices) => string.Join(" ", notices.Where(notice => notice.Length > 0));

    private static string Whole(Selection selection) =>
        selection.Countries.Count > 0 ? "todas as origens"
        : selection.States.Count > 0 ? "todas as UFs"
        : selection.Places.Count > 0 ? selection.Base == ImportBase.Municipal ? "todos os municípios" : "todas as URFs"
        : "produtos acompanhados";

    private static bool IsAdditive(Measure measure) => !ImportQuestion.IsPrice(measure);

    private static Figure Headline(ImportQuestion question, Aggregate total) => Figure(question.Measure, question.Selection.Base, total);

    private static Figure Figure(Measure measure, ImportBase importBase, Aggregate total) => new(
        Name(measure, importBase), Text(measure, total), measure switch
        {
            Measure.Value => ExactNumbers.Money(total.ValueCents),
            Measure.Fob => ExactNumbers.Money(total.FobCents),
            Measure.Freight when total.FreightCents is { } freight => ExactNumbers.Money(freight),
            Measure.Insurance when total.InsuranceCents is { } insurance => ExactNumbers.Money(insurance),
            _ => "",
        }, measure == Measure.Price && !total.UnweighedCents.IsZero ? $"{ExactNumbers.CompactMoney(total.UnweighedCents)} sem peso" : "");

    private static Figure[] Others(ImportQuestion question, Aggregate total) =>
        [.. question.Also.Union([Measure.Value, Measure.Weight, Measure.Price]).Where(measure => measure != question.Measure).Select(measure => Figure(measure, question.Selection.Base, total))];

    private static ExactRatio? Of(Measure measure, Aggregate total) => measure switch
    {
        Measure.Fob => total.FobCents,
        Measure.Freight => total.FreightCents,
        Measure.Insurance => total.InsuranceCents,
        Measure.Weight => total.Kg,
        Measure.Price => total.UnitPrice,
        Measure.FobPrice => total.FobPerKg,
        Measure.FreightPrice => total.FreightPerKg,
        Measure.Records => (BigInteger)total.Records,
        _ => total.ValueCents,
    };

    private static ExactRatio? Percentage(ExactRatio? part, ExactRatio? total) =>
        part is { } value && total is { } whole ? ExactRatio.Create(value.Numerator * whole.Denominator * 100, value.Denominator * whole.Numerator) : null;

    private static ExactRatio? Difference(ExactRatio? now, ExactRatio? then) =>
        now is { } current && then is { } before
            ? ExactRatio.Create((current.Numerator * before.Denominator) - (before.Numerator * current.Denominator), current.Denominator * before.Denominator)
            : null;

    private static ExactRatio? Over(ExactRatio? value, int count) => value is { } ratio ? ExactRatio.Create(ratio.Numerator, ratio.Denominator * count) : null;

    private static string Text(Measure measure, Aggregate total) => Text(measure, Of(measure, total));

    private static string Text(Measure measure, ExactRatio? value, bool signed = false)
    {
        if (value is not { } number)
        {
            return "—";
        }

        var negative = number.Numerator.Sign < 0;
        var size = negative ? ExactRatio.Create(-number.Numerator, number.Denominator)!.Value : number;
        return (negative ? "-" : signed && number.Numerator.Sign > 0 ? "+" : "") + measure switch
        {
            Measure.Weight => Weight(size.RoundScaled(0)),
            Measure.Records => ExactNumbers.Format(size, 0),
            Measure.Price or Measure.FobPrice or Measure.FreightPrice => "US$ " + ExactNumbers.Format(size, 3),
            _ => ExactNumbers.CompactMoney(size.RoundScaled(0)),
        };
    }

    private static string Weight(BigInteger kg) => ExactNumbers.Format(kg) + " kg";

    private static string Percent(ExactRatio? value) => value is null ? "—" : ExactNumbers.Format(value, 1) + " %";

    private static string Name(ImportQuestion question) => Name(question.Measure, question.Selection.Base);

    private static string Name(Measure measure, ImportBase importBase) => measure switch
    {
        Measure.Fob => "Valor FOB",
        Measure.Freight => "Frete",
        Measure.Insurance => "Seguro",
        Measure.Weight => "Peso",
        Measure.Price => importBase == ImportBase.Municipal ? "FOB/kg" : "CIF/kg",
        Measure.FobPrice => "FOB/kg",
        Measure.FreightPrice => "Frete/kg",
        Measure.Records => "Registros",
        _ => importBase == ImportBase.Municipal ? "Valor FOB" : "Valor CIF",
    };

    private static string Plural(Dimension by, ImportBase importBase) => by switch
    {
        Dimension.Country => "Origens",
        Dimension.Product => importBase == ImportBase.Municipal ? "Posições SH4" : "Produtos",
        Dimension.State => "UFs",
        Dimension.Place => importBase == ImportBase.Municipal ? "Municípios" : "URFs",
        Dimension.Month => "Meses",
        Dimension.Quarter => "Trimestres",
        Dimension.Semester => "Semestres",
        Dimension.Continent => "Continentes",
        Dimension.Region => "Regiões",
        _ => "Anos",
    };

    internal static string PlaceName(string place) => CustomsCode().Replace(place, "");

    [GeneratedRegex(@"^\d+\s*-\s*")]
    private static partial Regex CustomsCode();
}
