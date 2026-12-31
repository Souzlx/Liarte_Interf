using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Application;

/// <summary>O que aparece ao lado da conversa, calculado junto com cada resposta.</summary>
public sealed partial class ImportOperations
{
    /// <summary>Um mês sozinho não desenha um gráfico: ele aparece no fim de um ano.</summary>
    private const int ShortestTimeline = 12;

    /// <summary>Do que mais explica um recorte ao que menos explica.</summary>
    private static readonly Dimension[] Breakdowns = [Dimension.Country, Dimension.Product, Dimension.State, Dimension.Place];

    /// <summary>O painel ao lado da conversa. Nulo quando não houve importação em nenhum dos meses mostrados.</summary>
    private static Overview? Overview(Answer answer, IImportSnapshot snapshot)
    {
        var question = answer.Question;
        var (selection, period) = (question.Selection, question.Selection.Period);
        var timeline = Timeline(question, snapshot.Revision.Coverage);
        var analysis = snapshot.Analyze(selection with { Period = timeline });
        if (analysis.Total.Records == 0)
        {
            return null;
        }

        var (amount, price) = Pair(question.Measure);
        var shown = answer.Series.Count > 1 ? question.Measure : (Measure?)null;
        OverviewSeries? Series(Measure measure) => measure == shown ? null
            : new(Name(measure, selection.Base), [.. analysis.Months.Select(month => new AnswerPoint(month.Month, Of(measure, month.Total), Text(measure, month.Total)))]);
        var (by, items, total) = Breakdown(question, snapshot);
        List<string> list = by is { } dimension ? [Plural(dimension, selection.Base)] : [];
        if (by is not null && amount != Measure.Value)
        {
            list.Add(Name(amount, selection.Base) is var name && name.StartsWith("Valor", StringComparison.Ordinal) ? name.Replace("Valor", "valor", StringComparison.Ordinal) : name.ToLowerInvariant());
        }

        if (by is not null && timeline != period)
        {
            list.Add(period.ShortLabel);
        }

        return new Overview
        {
            Title = Subject(question, analysis.Codes) is { Length: > 0 } subject ? subject : "Importações",
            Period = selection.Base == ImportBase.Municipal ? $"{Span(question)} · base municipal" : Span(question),
            Focus = timeline == period ? null : period,
            Amounts = Series(amount),
            Prices = Series(price),
            ListTitle = string.Join(", ", list),
            Noun = by is { } listed ? Plural(listed, selection.Base) is var noun && noun.StartsWith('U') ? noun : char.ToLowerInvariant(noun[0]) + noun[1..] : "",
            Count = items.Count,
            Rows = [.. items.Take(Domain.Overview.MaximumRows).Select(item =>
            {
                var share = Percentage(Of(amount, item.Total), Of(amount, total));
                return new AnswerRow(item.Label, Text(amount, item.Total), Percent(share), share);
            })],
        };
    }

    /// <summary>Todos os meses de que a resposta fala; pelo menos um ano, se a base tiver.</summary>
    private static MonthRange Timeline(ImportQuestion question, MonthRange coverage)
    {
        var period = question.Selection.Period;
        var (start, end) = question.Baseline is { } baseline
            ? (Math.Min(baseline.Start.Index, period.Start.Index), Math.Max(baseline.End.Index, period.End.Index))
            : (period.Start.Index, period.End.Index);
        return start < end ? new MonthRange(Month.FromIndex(start), Month.FromIndex(end))
            : new MonthRange(Month.FromIndex(Math.Max(Math.Min(coverage.Start.Index, start), end - ShortestTimeline + 1)), Month.FromIndex(end));
    }

    /// <summary>O que se soma e o preço que sai dele. "Quantos registros" fala do valor.</summary>
    private static (Measure Amount, Measure Price) Pair(Measure measure) => measure switch
    {
        Measure.Fob or Measure.FobPrice => (Measure.Fob, Measure.FobPrice),
        Measure.Freight or Measure.FreightPrice => (Measure.Freight, Measure.FreightPrice),
        Measure.Weight or Measure.Insurance => (measure, Measure.Price),
        _ => (Measure.Value, Measure.Price),
    };

    /// <summary>A primeira lista que a resposta não mostra e que o recorte não reduz a um item só.</summary>
    private static (Dimension? By, IReadOnlyList<(string Label, Aggregate Total)> Items, Aggregate Total) Breakdown(ImportQuestion question, IImportSnapshot snapshot)
    {
        var selection = question.Selection;
        var amount = Pair(question.Measure).Amount;
        foreach (var by in Breakdowns)
        {
            var chosen = by switch
            {
                Dimension.Country => selection.Countries,
                Dimension.Product => selection.Codes,
                Dimension.State => selection.States,
                _ => selection.Places,
            };
            if (chosen.Count == 1 || by == question.By || by == question.Across)
            {
                continue;
            }

            var (groups, total, _) = Group(selection, by, snapshot);
            var items = groups.Where(item => item.Total.Records > 0 && Of(amount, item.Total) is not null)
                .OrderByDescending(item => Of(amount, item.Total)!.Value).ThenBy(item => item.Label, StringComparer.Ordinal).ToArray();
            if (items.Length > 1)
            {
                return (by, items, total);
            }
        }

        return (null, [], Aggregate.Empty(selection.Base));
    }
}
