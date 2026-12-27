using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Application;

/// <content>Variação de cada período e cruzamento de duas listas.</content>
public sealed partial class ImportOperations
{
    /// <summary>Mais do que isto não cabe lado a lado; o restante soma em "Outros", para a linha fechar com o total.</summary>
    private const int MaximumColumns = 6;

    /// <summary>O período e, se a base tiver, a parte anterior a ele: o primeiro mês também precisa de comparação.</summary>
    private static MonthRange Reach(ImportQuestion question, MonthRange coverage)
    {
        var period = question.Selection.Period;
        var size = Size(question.By!.Value);
        return Parts(period, question.By.Value).FirstOrDefault(part => part.IsWhole).Range is { } first && first.Start.Index - size >= coverage.Start.Index
            ? new MonthRange(Month.FromIndex(Math.Min(period.Start.Index, first.Start.Index - size)), period.End) : period;
    }

    private static Answer Steps(ImportQuestion question, IImportSnapshot snapshot)
    {
        var by = question.By!.Value;
        var size = Size(by);
        var parts = Parts(question.Selection.Period, by);
        var reach = Reach(question, snapshot.Revision.Coverage);
        var analysis = snapshot.Analyze(question.Selection with { Period = reach });
        var steps = parts.Where(part => part.IsWhole).Select(part =>
        {
            var now = Of(question.Measure, Sum(analysis, part.Range));
            var covered = part.Range.Start.Index - size >= reach.Start.Index;
            var then = covered ? Of(question.Measure, Sum(analysis, part.Range.Shifted(-size))) : null;
            return new Step(part.Label, Difference(now, then), ExactRatio.Change(now, then), covered);
        }).ToArray();
        if (Sum(analysis, question.Selection.Period).Records == 0 || steps.Length == 0)
        {
            return Build(question, snapshot.Revision, analysis.Codes, new Figure(Name(question), "Sem importações"));
        }

        var known = steps.Where(step => step.Difference is not null).ToArray();
        var rises = known.Where(step => step.Difference!.Value.Numerator.Sign > 0).OrderByDescending(step => step.Difference!.Value).ToArray();
        var falls = known.Where(step => step.Difference!.Value.Numerator.Sign < 0).OrderBy(step => step.Difference!.Value).ToArray();
        var chosen = question.Chronological
            ? steps.Reverse().Where(step => question.Turn == Turn.Any || (question.Turn == Turn.Rise ? rises : falls).Contains(step)).ToArray()
            : question.Turn switch { Turn.Rise => rises, Turn.Fall => falls, _ => [.. rises.Concat(falls).OrderByDescending(step => Magnitude(step.Difference!.Value))] };
        var (name, plural) = (Name(question), Plural(by, question.Selection.Base).ToLowerInvariant());
        var none = question.Turn == Turn.Fall ? "Nenhuma queda" : question.Turn == Turn.Rise ? "Nenhuma alta" : "Sem comparação";
        var headline = chosen.Length == 0 ? new Figure($"Variação, {name}", none)
            : !question.Chronological ? new Figure($"Maior {(question.Turn == Turn.Fall ? "queda" : question.Turn == Turn.Rise ? "alta" : "variação")}, {name}", chosen[0].Label, "", $"{Value(chosen[0])} · {Percent(chosen[0])}")
            : question.Turn != Turn.Any ? new Figure($"{Plural(by, question.Selection.Base)} de {(question.Turn == Turn.Fall ? "queda" : "alta")}, {name}", $"{chosen.Length} de {known.Length}")
            : Change($"Variação, {name}, {chosen[0].Label}", chosen[0]);
        var partial = parts.Where(part => !part.IsWhole).Select(part => part.Range.ShortLabel).ToArray();
        return Build(question, snapshot.Revision, analysis.Codes, headline) with
        {
            Rows = [.. chosen.Take(question.Rows).Select(step => new AnswerRow(step.Label, Value(step), Percent(step)))],
            Series = by != Dimension.Month ? [] : [.. analysis.Months.Where(month => month.Month >= question.Selection.Period.Start)
                .Select(month => new AnswerPoint(month.Month, Of(question.Measure, month.Total), Text(question.Measure, month.Total)))],
            Figures = question.Turn != Turn.Any || !question.Chronological ? [] : [.. new[] { ("Maior alta", rises), ("Maior queda", falls) }
                .Where(item => item.Item2.Length > 0).Select(item => Change($"{item.Item1}, {item.Item2[0].Label}", item.Item2[0]))],
            Notice = Join(
                partial.Length == 0 ? "" : $"{string.Join(" e ", partial)} {(partial.Length == 1 ? "ficou" : "ficaram")} de fora: {(size == 12 ? "ano" : size == 3 ? "trimestre" : "semestre")} incompleto.",
                question.Turn == Turn.Any && question.Chronological && !steps[0].IsCovered ? $"A base não tem o período anterior a {steps[0].Label}." : "",
                question.Chronological && chosen.Length > question.Rows ? $"Os {question.Rows} {plural} mais recentes de {chosen.Length}." : "",
                Notices(question)),
        };

        // Depois de um mês sem importações não há percentual; a diferença diz tudo.
        Figure Change(string title, Step step) => step.Change is null ? new Figure(title, Value(step)) : new Figure(title, Percent(step), "", Value(step));
        string Value(Step step) => Text(question.Measure, step.Difference, signed: true);
        static string Percent(Step step) => step.Change is null ? "—" : ExactNumbers.Signed(step.Change, 1) + " %";
        static ExactRatio Magnitude(ExactRatio value) => value.Numerator.Sign < 0 ? ExactRatio.Create(-value.Numerator, value.Denominator)!.Value : value;
    }

    private static Answer Cross(ImportQuestion question, IImportSnapshot snapshot)
    {
        var (measure, period) = (question.Measure, question.Selection.Period);
        var (by, across) = (question.By!.Value, question.Across!.Value);
        if (ImportQuestion.IsTime(across) && Parts(period, across).Count > MaximumColumns)
        {
            // Doze meses não cabem lado a lado: viram linhas.
            (by, across) = (across, by);
        }

        var analysis = snapshot.Analyze(question.Selection);
        if (analysis.Total.Records == 0)
        {
            return Build(question, snapshot.Revision, analysis.Codes, new Figure(Name(question), "Sem importações"));
        }

        var pairs = Pairs(question.Selection, by, across, snapshot);
        var empty = Aggregate.Empty(question.Selection.Base);
        var additive = IsAdditive(measure);

        // Preço não ordena uma tabela: as maiores em valor são as que interessam.
        var weighing = additive ? measure : Measure.Value;
        var limit = ImportQuestion.IsTime(by) ? ImportQuestion.MaximumRows : question.Rows;
        var rows = Slots(question, by, pairs.Select(pair => (pair.Key.By, pair.Value)), weighing, limit, rows: true);
        var columns = Slots(question, across, pairs.Select(pair => (pair.Key.Across, pair.Value)), weighing, MaximumColumns - 1, rows: false);
        var closing = additive ? "Total" : "Média";
        Aggregate Cell(HashSet<string>? row, HashSet<string>? column) =>
            pairs.Where(pair => (row?.Contains(pair.Key.By) ?? true) && (column?.Contains(pair.Key.Across) ?? true)).Aggregate(empty, (sum, pair) => sum + pair.Value);
        AnswerTableRow Row(string label, HashSet<string>? row, bool isTotal = false) =>
            new(label, [.. columns.Select(column => Bare(measure, Cell(row, column.Labels))), Bare(measure, Cell(row, null))], isTotal);
        return Build(question, snapshot.Revision, analysis.Codes, Headline(question, analysis.Total)) with
        {
            Table = new AnswerTable(Unit(measure), [.. columns.Select(column => column.Title), closing], [.. rows.Select(row => Row(row.Title, row.Labels)), Row(closing, null, isTotal: true)], ClosesRows: true),
        };
    }

    /// <summary>Um item por linha e um número por coluna: "valor e peso por país".</summary>
    private static Answer Several(ImportQuestion question, IImportSnapshot snapshot)
    {
        var (by, importBase) = (question.By!.Value, question.Selection.Base);
        var (groups, total, codes) = Group(question.Selection, by, snapshot);
        if (total.Records == 0)
        {
            return Build(question, snapshot.Revision, codes, new Figure(Name(question), "Sem importações"));
        }

        // Na base municipal, o valor já é o FOB: uma coluna só.
        var measures = question.Also.Prepend(question.Measure).DistinctBy(measure => Name(measure, importBase)).ToArray();
        var rows = Slots(question, by, groups, measures.FirstOrDefault(IsAdditive, Measure.Value), ImportQuestion.IsTime(by) ? ImportQuestion.MaximumRows : question.Rows, rows: true);
        AnswerTableRow Row(string label, Aggregate sum, bool isTotal = false) => new(label, [.. measures.Select(measure => Bare(measure, sum))], isTotal);
        return Build(question, snapshot.Revision, codes, Headline(question, total)) with
        {
            Table = new AnswerTable(
                Singular(by, importBase), [.. measures.Select(measure => Column(measure, importBase))],
                [
                    .. rows.Select(row => Row(row.Title, groups.Where(group => row.Labels.Contains(group.Label)).Aggregate(Aggregate.Empty(importBase), (sum, group) => sum + group.Total))),
                    Row(measures.Any(IsAdditive) ? "Total" : "Média", total, isTotal: true),
                ]),
        };
    }

    /// <summary>As linhas ou colunas de uma tabela: as maiores, ou o tempo em ordem, e o restante somado no fim.</summary>
    private static List<(string Title, HashSet<string> Labels)> Slots(
        ImportQuestion question, Dimension dimension, IEnumerable<(string Label, Aggregate Total)> items, Measure weighing, int most, bool rows)
    {
        var empty = Aggregate.Empty(question.Selection.Base);
        var time = ImportQuestion.IsTime(dimension);
        var labels = time ? Parts(question.Selection.Period, dimension).Select(part => part.Label).ToArray()
            : [.. items.GroupBy(item => item.Label, StringComparer.Ordinal).Select(group => (Label: group.Key, Total: group.Aggregate(empty, (sum, item) => sum + item.Total)))
                .OrderByDescending(item => Of(weighing, item.Total)!.Value).ThenBy(item => item.Label, StringComparer.Ordinal).Select(item => item.Label)];
        labels = time && rows ? [.. labels.Reverse()] : labels;
        var shown = labels.Length <= most + 1 ? labels.Length : most;
        var slots = labels.Take(shown).Select(label => (label, new HashSet<string>(StringComparer.Ordinal) { label })).ToList();
        if (shown < labels.Length)
        {
            slots.Add((time ? "Anteriores" : IsFeminine(dimension, question.Selection.Base) ? "Outras" : "Outros", labels.Skip(shown).ToHashSet(StringComparer.Ordinal)));
        }

        return slots;
    }

    private static Answer Leaders(ImportQuestion question, IImportSnapshot snapshot)
    {
        var (by, across, measure) = (question.By!.Value, question.Across!.Value, question.Measure);
        var analysis = snapshot.Analyze(question.Selection);
        if (analysis.Total.Records == 0)
        {
            return Build(question, snapshot.Revision, analysis.Codes, new Figure(Name(question), "Sem importações"));
        }

        var empty = Aggregate.Empty(question.Selection.Base);
        var additive = IsAdditive(measure);
        var order = ImportQuestion.IsTime(across) ? [.. Parts(question.Selection.Period, across).Select(part => part.Label).Reverse()] : Array.Empty<string>();
        var left = false;

        // O pior mês de um produto pode ser um em que ele não veio.
        var months = additive && by == Dimension.Month ? Parts(question.Selection.Period, by).Select(part => part.Label).ToArray() : [];
        var groups = Pairs(question.Selection, by, across, snapshot).GroupBy(pair => pair.Key.Across, StringComparer.Ordinal).Select(group =>
        {
            var items = group.Where(pair => Of(measure, pair.Value) is not null).Select(pair => (Label: pair.Key.By, Total: pair.Value)).ToList();
            items.AddRange(months.Except(items.Select(item => item.Label), StringComparer.Ordinal).Select(month => (month, empty)));
            if (!additive && !ImportQuestion.IsTime(by) && items.Exists(item => item.Total.Kg >= RelevantKg))
            {
                left |= items.RemoveAll(item => item.Total.Kg < RelevantKg) > 0;
            }

            var ordered = question.Ascending ? items.OrderBy(item => Of(measure, item.Total)!.Value) : items.OrderByDescending(item => Of(measure, item.Total)!.Value);
            return (Label: group.Key, Total: group.Aggregate(empty, (sum, pair) => sum + pair.Value), First: ordered.ThenBy(item => item.Label, StringComparer.Ordinal).Take(question.Rows).ToArray());
        }).Where(group => group.First.Length > 0).ToArray();
        groups = order.Length > 0 ? [.. groups.OrderBy(group => Array.IndexOf(order, group.Label))]
            : [.. groups.OrderByDescending(group => group.Total.ValueCents).ThenBy(group => group.Label, StringComparer.Ordinal)];
        var plural = Plural(across, question.Selection.Base);
        var single = question.Rows == 1;
        var places = groups.Max(group => group.First.Length);
        string Share((string Label, Aggregate Total) item, Aggregate total) => additive ? Percent(Percentage(Of(measure, item.Total), Of(measure, total))) : Text(measure, item.Total);
        AnswerTableRow Row((string Label, Aggregate Total, (string Label, Aggregate Total)[] First) group) => new(group.Label, single
            ? [new AnswerCell(group.First[0].Label), Bare(measure, group.First[0].Total), new AnswerCell(additive ? Share(group.First[0], group.Total) : Weight(group.First[0].Total.Kg))]
            : [.. Enumerable.Range(0, places).Select(index => index < group.First.Length ? new AnswerCell(group.First[index].Label, "", Share(group.First[index], group.Total)) : new AnswerCell(""))]);
        var most = groups.GroupBy(group => group.First[0].Label, StringComparer.Ordinal).OrderByDescending(leader => leader.Count()).First();
        return Build(question, snapshot.Revision, analysis.Codes,
            new Figure($"{(question.Ascending ? "Menor" : "Maior")} {Lower(Name(question))}", most.Key, "", most.Count() > 1 || groups.Length == 1 ? $"em {most.Count()} de {groups.Length} {Lower(plural)}" : most.First().Label)) with
        {
            Table = new AnswerTable(
                Singular(across, question.Selection.Base),
                single ? [Singular(by, question.Selection.Base), $"{Name(question)}{(Unit(measure) is { Length: > 0 } unit && unit != Name(question) && additive ? $" ({unit})" : "")}", additive ? "Participação" : "Peso"]
                    : [.. Enumerable.Range(1, places).Select(place => $"{place}º")],
                [.. groups.Take(ImportQuestion.MaximumRows).Select(Row)], HasNames: true, IsSingle: single),
            Notice = Join(
                left ? $"{Plural(by, question.Selection.Base)} com menos de 1.000 kg ficaram de fora." : "",
                groups.Length > ImportQuestion.MaximumRows ? $"{ImportQuestion.MaximumRows} de {groups.Length} {Lower(plural)}." : "",
                Notices(question)),
        };
    }

    /// <summary>Soma dos registros por par. Mês e país já vêm somados da análise.</summary>
    private static Dictionary<(string By, string Across), Aggregate> Pairs(Selection selection, Dimension by, Dimension across, IImportSnapshot snapshot)
    {
        var pairs = new Dictionary<(string By, string Across), Aggregate>();
        var empty = Aggregate.Empty(selection.Base);
        var times = new[] { by, across }.Where(dimension => ImportQuestion.IsTime(dimension)).Distinct().ToDictionary(
            dimension => dimension, dimension => Parts(selection.Period, dimension).SelectMany(part => part.Range.Months.Select(month => (month, part.Label))).ToDictionary(pair => pair.month, pair => pair.Label));
        foreach (var month in selection.Period.Months)
        {
            foreach (var record in snapshot.Read(selection, month))
            {
                string Of(Dimension dimension) => times.TryGetValue(dimension, out var labels) ? labels[month] : Label(record, dimension, selection.Base);
                var key = (Of(by), Of(across));
                pairs[key] = pairs.GetValueOrDefault(key, empty) + Single(record);
            }
        }

        return pairs;
    }

    /// <summary>O número sem a unidade, que a tabela diz uma vez só. Sem importação, a soma é zero; o preço não existe.</summary>
    private static AnswerCell Bare(Measure measure, Aggregate total)
    {
        var text = Text(measure, total);
        text = text.StartsWith("US$ ", StringComparison.Ordinal) ? text[4..] : text.EndsWith(" kg", StringComparison.Ordinal) ? text[..^3] : text;
        return new AnswerCell(total.Records == 0 && IsAdditive(measure) ? "0" : text, total.Records == 0 ? "" : Figure(measure, ImportBase.General, total).Exact);
    }

    private static string Unit(Measure measure) => measure switch
    {
        Measure.Weight => "kg",
        Measure.Records => "Registros",
        Measure.Price or Measure.FobPrice or Measure.FreightPrice => "US$/kg",
        _ => "US$",
    };

    /// <summary>"Valor CIF (US$)", "Peso (kg)", "CIF/kg (US$)".</summary>
    private static string Column(Measure measure, ImportBase importBase) =>
        measure == Measure.Records ? Name(measure, importBase) : $"{Name(measure, importBase)} ({(IsAdditive(measure) ? Unit(measure) : "US$")})";

    private static string Singular(Dimension by, ImportBase importBase) => by switch
    {
        Dimension.Country => "Origem",
        Dimension.Product => importBase == ImportBase.Municipal ? "Posição SH4" : "Produto",
        Dimension.State => "UF",
        Dimension.Place => importBase == ImportBase.Municipal ? "Município" : "URF",
        Dimension.Month => "Mês",
        Dimension.Quarter => "Trimestre",
        Dimension.Semester => "Semestre",
        Dimension.Continent => "Continente",
        Dimension.Region => "Região",
        _ => "Ano",
    };

    private static bool IsFeminine(Dimension by, ImportBase importBase) =>
        by is Dimension.Country or Dimension.State or Dimension.Region || (importBase == ImportBase.Municipal ? by == Dimension.Product : by == Dimension.Place);

    /// <summary>"Valor CIF" vira "valor CIF"; "UFs" fica como está.</summary>
    private static string Lower(string text) => text.Length > 1 && char.IsUpper(text[1]) ? text : char.ToLowerInvariant(text[0]) + text[1..];

    /// <param name="IsCovered">A base tem o período anterior.</param>
    private sealed record Step(string Label, ExactRatio? Difference, ExactRatio? Change, bool IsCovered);
}
