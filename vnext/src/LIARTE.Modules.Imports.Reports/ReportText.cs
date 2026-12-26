using System.Numerics;
using System.Text.RegularExpressions;
using LIARTE.Core;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Reports;

/// <summary>Textos e nomes dos relatórios, com as regras de apresentação do LIARTE Python.</summary>
public static partial class ReportText
{
    private static readonly string[] AirportMarks = ["AEROPORTO", "AEROPORTUARIA", "AEROPORTUARIO", "AIRPORT", "AEROP."];

    /// <summary>Nome sugerido. Um arquivo de demonstração nunca se confunde com um relatório real.</summary>
    public static string FileName(ExportFormat format, ExportScope scope, MonthRange period, bool simulated)
    {
        var name = format == ExportFormat.Pdf ? "IMPORTACOES_FILTRADAS" : scope == ExportScope.FullPeriod ? "IMPORTACAO" : "IMPORTACAO_RECORTE";
        return $"{(simulated ? "DEMONSTRACAO_" : "")}{name}_{period.Start}_{period.End}.{(format == ExportFormat.Pdf ? "pdf" : "xlsx")}";
    }

    public static string Provenance(RevisionInfo revision) =>
        $"{(revision.IsSimulated ? "Dados sintéticos de demonstração" : "Fonte: Comex Stat")} · publicação de {revision.Publication.CommonLatest.InlineLabel} · revisão {revision.Id} ({revision.Digest[..12]})";

    internal static IEnumerable<(string Name, string Value)> Criteria(RevisionInfo revision, ExportRequest request)
    {
        var (selection, full) = (request.Selection, request.Scope == ExportScope.FullPeriod);
        var general = selection.Base == ImportBase.General;
        yield return ("Origem", Provenance(revision));
        yield return ("Período", selection.Period.Label);
        yield return ("Base", full ? "Geral (NCM) e municipal (SH4), em abas separadas" : general ? "Geral (NCM, valores CIF)" : "Municipal (SH4, valores FOB)");
        if (full)
        {
            yield break;
        }

        string List(IReadOnlyList<string> values) => values.Count == 0 ? "Todos" : string.Join(", ", values);
        yield return (general ? "NCM" : "SH4", List([.. selection.Codes.Select(code => general ? $"{code} {ImportCatalog.ProductName(code, "")}".TrimEnd() : code)]));
        yield return ("País", List(selection.Countries));
        yield return ("UF", List(selection.States));
        yield return (general ? "URF" : "Município", List(selection.Places));
        yield return ("Busca", selection.Search.Length == 0 ? "Nenhuma" : selection.Search);
    }

    /// <summary>Resumo dos filtros do PDF. Nomes de NCMs diferentes podem coincidir e aparecem uma vez.</summary>
    internal static string Filters(Selection selection)
    {
        var parts = new List<string>();
        void Add(string label, IEnumerable<string> values)
        {
            var text = string.Join(", ", values.Distinct(StringComparer.Ordinal));
            if (text.Length > 0)
            {
                parts.Add($"{label}: {text}");
            }
        }

        Add("Produto", selection.Codes.Select(code => ImportCatalog.ProductName(code, "Produto sem descrição")));
        Add("País", selection.Countries);
        Add("UF", selection.States);
        Add("URF", selection.Places.Select(Port));
        Add("Busca", selection.Search.Length == 0 ? [] : [selection.Search]);
        return parts.Count == 0 ? "" : "Filtros: " + string.Join(" - ", parts);
    }

    /// <summary>Sigla da UF; "Não Declarada" e "Exterior" continuam por extenso.</summary>
    internal static string State(ImportRecord record) => record.StateCode is "ND" or "EX" ? record.Fact.State : record.StateCode;

    /// <summary>Reconhece unidades aeroportuárias sem confundir Porto Alegre.</summary>
    internal static bool IsAirport(string place)
    {
        var key = SearchText.Key(place).ToUpperInvariant();
        return AirportMarks.Any(mark => key.Contains(mark, StringComparison.Ordinal));
    }

    /// <summary>Retira o código e a sigla administrativa, preservando o nome da localidade.</summary>
    internal static string Port(string place)
    {
        var label = place;
        if (Separator().Match(label) is { Success: true } separator)
        {
            var prefix = SearchText.Key(label[..separator.Index]).ToUpperInvariant();
            if ((prefix.Length > 0 && prefix.All(char.IsDigit)) || prefix is "ALF" or "IRF" or "DRF" or "SRRF")
            {
                label = label[(separator.Index + separator.Length)..].Trim();
            }
        }

        label = LeadingUnit().Replace(LeadingCode().Replace(label, "").Trim(), "").Trim();
        label = PortName().Match(label) is { Success: true } port ? port.Value.Trim() : label;
        return label.Length == 0 ? "-" : label;
    }

    /// <summary>Até três casas, sem zeros à direita.</summary>
    internal static string Compact(ExactRatio value, int decimals)
    {
        var text = ExactNumbers.Format(value, decimals);
        return decimals == 0 ? text : text.TrimEnd('0').TrimEnd(',');
    }

    [GeneratedRegex(@"\s+[-–—]\s+")]
    private static partial Regex Separator();

    [GeneratedRegex(@"^\s*[0-9]{4,}\s*[-–—:/]?\s*")]
    private static partial Regex LeadingCode();

    [GeneratedRegex(@"^\s*(?:ALF|IRF|DRF|SRRF)\b\s*[-–—:/]?\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingUnit();

    [GeneratedRegex(@"\bPORTO\b.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PortName();
}

/// <summary>Uma linha do relatório comercial: mesmo NCM, UF, país e URF, somados no período.</summary>
internal sealed record ReportRow(string Description, string State, string Country, string Port, BigInteger Kg, ExactRatio Price)
{
    /// <summary>Registros de até uma tonelada são amostras e não entram no relatório comercial.</summary>
    public const int MinimumKg = 1_000;

    public static (IReadOnlyList<ReportRow> Rows, long Records) Consolidate(IImportSnapshot snapshot, Selection selection, Action<Month> advance)
    {
        var groups = new Dictionary<(string Code, string State, string Country, string Place), (BigInteger Kg, BigInteger Cents, string Description)>();
        long records = 0;
        foreach (var month in selection.Period.Months)
        {
            advance(month);
            foreach (var record in snapshot.Read(selection, month))
            {
                if (record.Fact.Kg <= MinimumKg || ReportText.IsAirport(record.Fact.Place))
                {
                    continue;
                }

                // Nomes comerciais e portos encurtados são rótulos; a identidade é o código e a URF completa.
                var key = (record.Fact.Code, ReportText.State(record), record.Country, record.Fact.Place);
                var (kg, cents, _) = groups.GetValueOrDefault(key);
                groups[key] = (kg + record.Fact.Kg, cents + record.ValueCents, record.Product);
                records++;
            }
        }

        return ([.. groups.Select(item => new ReportRow(
                item.Value.Description, item.Key.State, item.Key.Country, ReportText.Port(item.Key.Place), item.Value.Kg, ExactRatio.Create(item.Value.Cents, 100 * item.Value.Kg)!.Value))
            .OrderBy(row => row.Description.ToLowerInvariant(), StringComparer.Ordinal).ThenBy(row => row.State, StringComparer.Ordinal)
            .ThenBy(row => row.Country, StringComparer.Ordinal).ThenBy(row => row.Port.ToLowerInvariant(), StringComparer.Ordinal)], records);
    }
}
