using System.Numerics;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Reports;

/// <summary>
/// Monta o Excel de Importações com as abas, colunas e máscaras do LIARTE Python. As bases geral e
/// municipal ficam em abas separadas e nunca são somadas.
/// </summary>
internal sealed class ImportWorkbook(
    IImportSnapshot snapshot, ImportCatalog catalog, ExportRequest request, IProgress<ExportProgress>? progress, int maximumRows = ImportWorkbook.ExcelRows)
{
    /// <summary>Linhas de dados que cabem em uma aba, descontado o cabeçalho.</summary>
    public const int ExcelRows = 1_048_575;
    private const string SummaryTab = "18B7B1";
    private const string DataTab = "1F4E78";
    private const string MonthTab = "5B9BD5";
    private const string ReferenceTab = "7A8996";
    private const string CriteriaSheet = "Critérios";

    private readonly bool _full = request.Scope == ExportScope.FullPeriod;
    private readonly MonthRange _period = request.Selection.Period;
    private readonly bool _showsYear = request.Selection.Period.Start.Year != request.Selection.Period.End.Year;
    private readonly List<SheetLayout> _layouts = [];
    private readonly List<string> _series = [];
    private readonly List<(string Series, SheetTotals Expected)> _checks = [];
    private readonly ILookup<string, string> _products = catalog.Products.ToLookup(item => item.Ncm, item => item.Product);
    private IReadOnlyList<SheetContent> _written = [];
    private int _step;

    private sealed record SheetTotals(long Rows, IReadOnlyDictionary<int, BigInteger> Columns);

    /// <summary>Grava o arquivo e devolve a quantidade de registros das bases incluídas.</summary>
    public long Write(Stream destination, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var bases = _full ? [ImportBase.General, ImportBase.Municipal] : new[] { request.Selection.Base };
        var steps = bases.Length * 2 * _period.Count + (bases.Contains(ImportBase.General) ? _period.Count : 0);
        void Advance(string message)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new ExportProgress(0.8 * _step++ / steps, message));
        }

        long records = 0;
        using var writer = new XlsxWriter(destination);
        foreach (var importBase in bases)
        {
            records += WriteSummary(writer, importBase, Advance);
        }

        foreach (var importBase in bases)
        {
            var name = importBase == ImportBase.General ? "Base geral" : "Base municipal";
            WriteData(writer, importBase, name, DataTab, _period, month => Advance($"Gravando {name.ToLowerInvariant()}, {month.InlineLabel}"));
        }

        if (bases.Contains(ImportBase.General))
        {
            foreach (var month in _period.Months)
            {
                WriteData(writer, ImportBase.General, MonthLabel(month), MonthTab, new MonthRange(month, month), _ => Advance($"Gravando a aba de {month.InlineLabel}"));
            }
        }

        if (_full)
        {
            WriteProducts(writer);
        }

        // O arquivo completo tem exatamente as abas do Python; as demais variações explicam o que contêm.
        if (!_full || snapshot.Revision.IsSimulated)
        {
            WriteCriteria(writer);
        }

        writer.Complete(
            $"{(snapshot.Revision.IsSimulated ? "Dados sintéticos — " : "")}Importações Comex Stat — {_period.Start} a {_period.End}",
            "Análise de importações por NCM e módulo municipal SH4",
            $"{ReportText.Provenance(snapshot.Revision)}. Dados Gerais por NCM e base municipal SH4 são separados.", now, "LIARTE, Comex Stat, importações, NCM");
        _written = writer.Contents;
        return records;
    }

    /// <summary>Relê o arquivo e compara cada célula com o que foi gravado e cada total com a consulta.</summary>
    public void Verify(string path, CancellationToken cancellationToken)
    {
        progress?.Report(new ExportProgress(0.82, "Conferindo cada registro do arquivo salvo"));
        var saved = XlsxReader.Read(path, _layouts, cancellationToken);
        for (var index = 0; index < saved.Count; index++)
        {
            if (saved[index].Digest != _written[index].Digest || saved[index].Rows != _written[index].Rows)
            {
                throw new ExportException($"A aba {saved[index].Name} divergiu na conferência. O arquivo não foi publicado.");
            }
        }

        foreach (var (series, expected) in _checks)
        {
            var parts = saved.Where((_, index) => _series[index] == series).ToArray();
            if (parts.Sum(part => part.Rows) != expected.Rows
                || expected.Columns.Any(column => parts.Aggregate(BigInteger.Zero, (sum, part) => sum + part.Totals[column.Key]) != column.Value))
            {
                throw new ExportException($"Os totais da aba {series} divergiram da consulta. O arquivo não foi publicado.");
            }
        }
    }

    private Selection Scope(ImportBase importBase) => _full
        ? new Selection { Period = _period, Base = importBase }
        : request.Selection with { Sort = SortColumn.Period, Descending = false, Page = 1 };

    private void Begin(XlsxWriter writer, SheetLayout layout, string? series = null)
    {
        _layouts.Add(layout);
        _series.Add(series ?? layout.Name);
        writer.BeginSheet(layout);
    }

    private long WriteSummary(XlsxWriter writer, ImportBase importBase, Action<string> advance)
    {
        var general = importBase == ImportBase.General;
        var scope = Scope(importBase);
        var groups = new Dictionary<(string, string), SummaryGroup>();
        var monthly = new Dictionary<Month, Aggregate>();
        foreach (var month in _period.Months)
        {
            advance($"Somando a base {(general ? "geral" : "municipal")}, {month.InlineLabel}");
            var total = Aggregate.Empty(importBase);
            foreach (var record in Ordered(snapshot.Read(scope, month), importBase))
            {
                var key = general ? (record.Fact.Code, "") : (record.Fact.Place, ReportText.State(record));
                var group = groups.TryGetValue(key, out var existing) ? existing : groups[key] = new SummaryGroup(importBase);
                group.Add(record);
                total += Values(record);
            }

            monthly[month] = total;
        }

        var totals = monthly.Values.Aggregate(Aggregate.Empty(importBase), (sum, item) => sum + item);
        RequireSameTotals(scope, totals);
        if (general)
        {
            WriteGeneralSummary(writer, groups, totals);
        }
        else
        {
            WriteMunicipalSummary(writer, groups, totals);
        }

        Expect(general ? "Base geral" : "Base municipal", importBase, totals);
        if (general)
        {
            foreach (var (month, total) in monthly)
            {
                Expect(MonthLabel(month), importBase, total);
            }
        }

        return totals.Records;
    }

    /// <summary>A soma das linhas precisa reproduzir o indicador da tela, calculado por outro caminho.</summary>
    private void RequireSameTotals(Selection scope, Aggregate totals)
    {
        if (scope.Search.Length == 0 && snapshot.Analyze(scope).Total is var shown
            && (shown.Records, shown.ValueCents, shown.FobCents, shown.Kg) != (totals.Records, totals.ValueCents, totals.FobCents, totals.Kg))
        {
            throw new ExportException("Os registros não reproduzem os totais da consulta. O arquivo não foi gerado.");
        }
    }

    private void Expect(string series, ImportBase importBase, Aggregate total) => _checks.Add((series, new SheetTotals(total.Records,
        importBase == ImportBase.General
            ? new Dictionary<int, BigInteger> { [6] = total.FobCents, [7] = total.FreightCents!.Value, [8] = total.InsuranceCents!.Value, [9] = total.ValueCents, [10] = total.Kg }
            : new Dictionary<int, BigInteger> { [6] = total.FobCents, [7] = total.Kg })));

    private void WriteGeneralSummary(XlsxWriter writer, Dictionary<(string, string), SummaryGroup> groups, Aggregate totals)
    {
        Begin(writer, new SheetLayout("Resumo por NCM", SummaryTab,
        [
            new("NCM", ColumnFormat.Text, 10), new("Descrição", ColumnFormat.Text, 46, Wraps: true), new("Produtos", ColumnFormat.Text, 34, Wraps: true),
            new("Registros", ColumnFormat.Count, 12), new("FOB", ColumnFormat.Money, 18), new("Frete", ColumnFormat.Money, 18), new("Seguro", ColumnFormat.Money, 18),
            new("CIF", ColumnFormat.Money, 18), new("Peso líq.", ColumnFormat.Weight, 18), new("CIF/kg", ColumnFormat.UnitPrice, 15), new("% CIF", ColumnFormat.Percent, 10),
        ]));
        if (_full)
        {
            // NCMs consultados e sem movimento aparecem de forma explícita, em vez de sumirem do resumo.
            foreach (var code in catalog.Codes)
            {
                groups.TryAdd((code, ""), new SummaryGroup(ImportBase.General));
            }
        }

        foreach (var (key, group) in groups.OrderByDescending(item => item.Value.Total.ValueCents).ThenBy(item => item.Key.Item1, StringComparer.Ordinal))
        {
            var total = group.Total;
            writer.WriteRow(
            [
                Cell.Text(key.Item1), Cell.Text(total.Records == 0 ? "Não retornada — sem movimentação no período" : group.Description), Cell.Text(Products(key.Item1)),
                Cell.Whole(total.Records), Cell.Money(total.FobCents), Cell.Money(total.FreightCents!.Value), Cell.Money(total.InsuranceCents!.Value),
                Cell.Money(total.ValueCents), Cell.Whole(total.Kg), Cell.Ratio(total.UnitPrice), Share(total.ValueCents, totals.ValueCents),
            ]);
        }

        writer.EndSheet();
        _checks.Add(("Resumo por NCM", new SheetTotals(groups.Count, new Dictionary<int, BigInteger>
        {
            [3] = totals.Records,
            [4] = totals.FobCents,
            [5] = totals.FreightCents!.Value,
            [6] = totals.InsuranceCents!.Value,
            [7] = totals.ValueCents,
            [8] = totals.Kg,
        })));
    }

    private void WriteMunicipalSummary(XlsxWriter writer, Dictionary<(string, string), SummaryGroup> groups, Aggregate totals)
    {
        Begin(writer, new SheetLayout("Resumo municipal", SummaryTab,
        [
            new("Município fiscal", ColumnFormat.Text, 30), new("UF", ColumnFormat.Text, 10), new("SH4", ColumnFormat.Text, 12), new("Países", ColumnFormat.Count, 10),
            new("Registros", ColumnFormat.Count, 12), new("FOB", ColumnFormat.Money, 18), new("Peso líq.", ColumnFormat.Weight, 18), new("FOB/kg", ColumnFormat.UnitPrice, 15),
            new("% FOB", ColumnFormat.Percent, 10),
        ]));
        foreach (var (key, group) in groups.OrderByDescending(item => item.Value.Total.FobCents).ThenBy(item => item.Key.Item1.ToLowerInvariant(), StringComparer.Ordinal))
        {
            var total = group.Total;
            writer.WriteRow(
            [
                Cell.Text(key.Item1), Cell.Text(key.Item2), Cell.Text(string.Join(", ", group.Codes)), Cell.Whole(group.Countries.Count), Cell.Whole(total.Records),
                Cell.Money(total.FobCents), Cell.Whole(total.Kg), Cell.Ratio(total.FobPerKg), Share(total.FobCents, totals.FobCents),
            ]);
        }

        writer.EndSheet();
        _checks.Add(("Resumo municipal", new SheetTotals(groups.Count, new Dictionary<int, BigInteger> { [4] = totals.Records, [5] = totals.FobCents, [6] = totals.Kg })));
    }

    private void WriteData(XlsxWriter writer, ImportBase importBase, string name, string color, MonthRange months, Action<Month> advance)
    {
        var general = importBase == ImportBase.General;
        var columns = general ? GeneralColumns() : MunicipalColumns();
        var (part, rows) = (1, 0);
        SheetLayout Layout()
        {
            var suffix = part == 1 ? "" : $" {part}";
            return new SheetLayout(name[..Math.Min(name.Length, 31 - suffix.Length)] + suffix, color, columns, MaximumHeight: general ? 60 : 48, LineHeightTenths: general ? 150 : 135);
        }

        Begin(writer, Layout(), name);
        foreach (var month in months.Months)
        {
            advance(month);
            foreach (var record in Ordered(snapshot.Read(Scope(importBase), month), importBase))
            {
                if (rows == maximumRows)
                {
                    writer.EndSheet();
                    (part, rows) = (part + 1, 0);
                    Begin(writer, Layout(), name);
                }

                writer.WriteRow(general ? GeneralRow(record) : MunicipalRow(record));
                rows++;
            }
        }

        writer.EndSheet();
    }

    private Column[] GeneralColumns() =>
    [
        new("Mês", ColumnFormat.Text, _showsYear ? 20 : 15), new("NCM", ColumnFormat.Text, 10), new("Descrição", ColumnFormat.Text, 46, Wraps: true), new("UF", ColumnFormat.Text, 12),
        new("URF", ColumnFormat.Text, 36), new("País", ColumnFormat.Text, 22), new("FOB", ColumnFormat.Money, 18), new("Frete", ColumnFormat.Money, 18),
        new("Seguro", ColumnFormat.Money, 18), new("CIF", ColumnFormat.Money, 18), new("Peso líq.", ColumnFormat.Weight, 18), new("Produtos", ColumnFormat.Text, 34, Wraps: true),
        new("CIF/kg", ColumnFormat.UnitPrice, 15),
    ];

    private Column[] MunicipalColumns() =>
    [
        new("Mês", ColumnFormat.Text, _showsYear ? 20 : 15), new("Município fiscal", ColumnFormat.Text, 30), new("UF", ColumnFormat.Text, 10), new("SH4", ColumnFormat.Text, 10),
        new("Descrição", ColumnFormat.Text, 64, Wraps: true), new("País", ColumnFormat.Text, 22), new("FOB", ColumnFormat.Money, 18), new("Peso líq.", ColumnFormat.Weight, 18),
        new("Produtos", ColumnFormat.Text, 36, Wraps: true), new("NCMs", ColumnFormat.Text, 30, Wraps: true), new("FOB/kg", ColumnFormat.UnitPrice, 15),
    ];

    private Cell[] GeneralRow(ImportRecord record)
    {
        var fact = record.Fact;
        return
        [
            Cell.Text(MonthLabel(fact.Month)), Cell.Text(fact.Code), Cell.Text(fact.Description), Cell.Text(ReportText.State(record)), Cell.Text(fact.Place), Cell.Text(fact.Country),
            Cell.Money(fact.FobCents), Cell.Money(fact.FreightCents!.Value), Cell.Money(fact.InsuranceCents!.Value), Cell.Money(record.ValueCents), Cell.Whole(fact.Kg),
            Cell.Text(Products(fact.Code)), Cell.Ratio(record.UnitPrice),
        ];
    }

    private Cell[] MunicipalRow(ImportRecord record)
    {
        var fact = record.Fact;
        var related = catalog.Products.Where(item => item.Ncm.StartsWith(fact.Code, StringComparison.Ordinal)).ToArray();
        return
        [
            Cell.Text(MonthLabel(fact.Month)), Cell.Text(fact.Place), Cell.Text(ReportText.State(record)), Cell.Text(fact.Code), Cell.Text(fact.Description), Cell.Text(fact.Country),
            Cell.Money(fact.FobCents), Cell.Whole(fact.Kg), Cell.Text(string.Join(", ", related.Select(item => item.Product).Distinct())),
            Cell.Text(string.Join(", ", related.Select(item => item.Ncm).Distinct())), Cell.Ratio(record.UnitPrice),
        ];
    }

    private void WriteProducts(XlsxWriter writer)
    {
        Begin(writer, new SheetLayout("Produtos", ReferenceTab, [new("Produto", ColumnFormat.Text, 14), new("NCM", ColumnFormat.Text, 10)], Landscape: false));
        foreach (var item in catalog.Products.OrderBy(item => item.Ncm, StringComparer.Ordinal).ThenBy(item => item.Product.ToLowerInvariant(), StringComparer.Ordinal))
        {
            writer.WriteRow([Cell.Text(item.Product), Cell.Text(item.Ncm)]);
        }

        writer.EndSheet();
    }

    private void WriteCriteria(XlsxWriter writer)
    {
        Begin(writer, new SheetLayout(CriteriaSheet, ReferenceTab, [new("Critério", ColumnFormat.Text, 22), new("Valor", ColumnFormat.Text, 90, Wraps: true)], Landscape: false, MaximumHeight: 400));
        foreach (var (name, value) in ReportText.Criteria(snapshot.Revision, request))
        {
            writer.WriteRow([Cell.Text(name), Cell.Text(value)]);
        }

        writer.EndSheet();
    }

    /// <summary>Ordem do Python: maior valor primeiro dentro do mês, com desempate pelos rótulos publicados.</summary>
    private static IEnumerable<ImportRecord> Ordered(IReadOnlyList<ImportRecord> records, ImportBase importBase)
    {
        var ordered = records.OrderByDescending(record => record.ValueCents).ThenBy(record => record.Fact.Code, StringComparer.Ordinal);
        return importBase == ImportBase.General
            ? ordered.ThenBy(record => record.Fact.State, StringComparer.Ordinal).ThenBy(record => record.Fact.Place, StringComparer.Ordinal)
                .ThenBy(record => record.Fact.Country, StringComparer.Ordinal)
            : ordered.ThenBy(record => record.Fact.Place.ToLowerInvariant(), StringComparer.Ordinal).ThenBy(record => record.Fact.Country.ToLowerInvariant(), StringComparer.Ordinal);
    }

    private static Aggregate Values(ImportRecord record) =>
        new(record.Fact.FobCents, record.Fact.FreightCents, record.Fact.InsuranceCents, record.Fact.Kg, 1, 0);

    private static Cell Share(BigInteger value, BigInteger total) => total.IsZero ? Cell.Whole(0) : Cell.Ratio(ExactRatio.Create(value, total));

    private string Products(string code) => string.Join(", ", _products[code].Distinct());

    private string MonthLabel(Month month) => (_showsYear ? $"{month.Year}-" : "") + $"{month.Number:00}. {month.Name}";

    private sealed class SummaryGroup(ImportBase importBase)
    {
        public Aggregate Total { get; private set; } = Aggregate.Empty(importBase);
        public string Description { get; private set; } = "";
        public SortedSet<string> Codes { get; } = new(StringComparer.Ordinal);
        public HashSet<string> Countries { get; } = new(StringComparer.Ordinal);

        /// <summary>Os registros chegam em ordem de mês, então a descrição que fica é a mais recente.</summary>
        public void Add(ImportRecord record)
        {
            Total += Values(record);
            Description = record.Fact.Description;
            Codes.Add(record.Fact.Code);
            Countries.Add(record.Fact.Country);
        }
    }
}
