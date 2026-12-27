using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Application;

/// <summary>
/// A mesma leitura, sem os registros de cada exclusão. Lê só o que sai e desconta do total, então o restante
/// continua vindo da conta da tela. Um registro que esteja em duas exclusões sai uma vez.
/// </summary>
internal sealed class ExceptSnapshot(IImportSnapshot inner, IReadOnlyList<Exclusion> exclusions) : IImportSnapshot
{
    public RevisionInfo Revision => inner.Revision;

    public MarketAnalysis Analyze(Selection selection)
    {
        var analysis = inner.Analyze(selection);
        var removed = exclusions.SelectMany((exclusion, index) => exclusion.Within(selection) is not { } part ? []
            : part.Period.Months.SelectMany(month => inner.Read(part, month)).Where(record => !exclusions.Take(index).Any(earlier => Matches(earlier, record)))).ToArray();
        if (removed.Length == 0)
        {
            return analysis;
        }

        // Uma origem ou um produto que saiu por inteiro também sai das listas e das contagens.
        var gone = removed.GroupBy(record => record.Country, StringComparer.Ordinal).ToDictionary(group => group.Key, group => (long)group.Count(), StringComparer.Ordinal);
        var lost = removed.GroupBy(record => record.Fact.Code, StringComparer.Ordinal)
            .Where(group => inner.Analyze(selection with { Codes = [group.Key] }).Total.Records == group.Count()).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var left = analysis.Origins.Where(origin => origin.Total.Records != gone.GetValueOrDefault(origin.Country)).Select(origin => origin.Country).ToHashSet(StringComparer.Ordinal);
        var cells = analysis.Origins.SelectMany(origin => selection.Period.Months.Zip(origin.Months, (month, total) => new AnalysisCell(month, origin.Country, total)))
            .Concat(removed.Select(record => new AnalysisCell(record.Fact.Month, record.Country, Negative(record))))
            .Where(cell => left.Contains(cell.Country));
        return MarketAnalysis.Build(selection.Period, selection.Base, cells, analysis.Codes.Where(code => !lost.Contains(code)).Select(code => new CodeLabel(code, "")));
    }

    public IReadOnlyList<ImportRecord> Read(Selection selection, Month month) =>
        [.. inner.Read(selection, month).Where(record => !exclusions.Any(exclusion => Matches(exclusion, record)))];

    private static bool Matches(Exclusion exclusion, ImportRecord record) =>
        Has(exclusion.Codes, record.Fact.Code) && Has(exclusion.Countries, record.Country) && Has(exclusion.States, record.StateCode) && Has(exclusion.Places, record.Fact.Place);

    private static bool Has(IReadOnlyList<string> values, string value) => values.Count == 0 || values.Contains(value, StringComparer.Ordinal);

    private static Aggregate Negative(ImportRecord record) => new(
        -record.Fact.FobCents, -record.Fact.FreightCents, -record.Fact.InsuranceCents, -record.Fact.Kg, -1, record.Fact.Kg == 0 ? -record.ValueCents : 0);
}
