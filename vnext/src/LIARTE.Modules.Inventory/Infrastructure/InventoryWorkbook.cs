using System.Numerics;
using LIARTE.Documents;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.Infrastructure;

/// <summary>Excel do que está na tela: mesmos filtros, mesma base e mesmos limites de alerta.</summary>
public sealed class InventoryExporter(TimeProvider? time = null) : IInventoryExporter
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public async Task<ExportResult> ExportAsync(
        StockReport report, string destination, IProgress<ExportProgress>? progress, CancellationToken cancellationToken)
    {
        var (path, digest, _) = await DocumentFile.PublishAsync(destination, ".xlsx", temporary => Task.Run(() =>
        {
            var workbook = new InventoryWorkbook(report);
            progress?.Report(new ExportProgress(0.1, "Gravando a planilha"));
            using (var stream = DocumentFile.Create(temporary))
            {
                workbook.Write(stream, _time.GetUtcNow(), cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            progress?.Report(new ExportProgress(0.7, "Conferindo o arquivo salvo"));
            workbook.Verify(temporary, cancellationToken);
            return true;
        }, cancellationToken), cancellationToken).ConfigureAwait(false);
        return new ExportResult(path, digest, report.Analysis.Rows.Count, report.Analysis.Rows.Count, null);
    }
}

/// <summary>Monta as abas do Excel de Estoque.</summary>
internal sealed class InventoryWorkbook(StockReport report)
{
    private readonly InventoryData data = report.Data;
    private readonly StockAnalysis analysis = report.Analysis;
    private readonly StockAlerts alerts = report.Alerts;
    private readonly List<SheetLayout> _layouts = [];
    private readonly Dictionary<string, string> _branches = report.Data.Branches.ToDictionary(place => place.Code, place => place.Name, StringComparer.Ordinal);
    private readonly Dictionary<string, string> _warehouses = report.Data.Warehouses.ToDictionary(place => place.Code, place => place.Name, StringComparer.Ordinal);
    private IReadOnlyList<SheetContent> _written = [];

    public void Write(Stream destination, DateTimeOffset now, CancellationToken cancellationToken)
    {
        using var writer = new XlsxWriter(destination);
        Sheet(writer, new SheetLayout("Resumo", "18B7B1", [new("Informação", ColumnFormat.Text, 34), new("Valor", ColumnFormat.Text, 90, Wraps: true)], Landscape: false, MaximumHeight: 400),
            Summary().Select(item => new[] { Cell.Text(item.Name), Cell.Text(item.Value) }), cancellationToken);
        Sheet(writer, new SheetLayout("Posições", "1F4E78",
        [
            new("Código", ColumnFormat.Text, 16), new("Produto", ColumnFormat.Text, 44, Wraps: true), new("Grupo", ColumnFormat.Text, 22), new("Tipo", ColumnFormat.Text, 16),
            new("Filial", ColumnFormat.Text, 22), new("Armazém", ColumnFormat.Text, 26), new("Unidade", ColumnFormat.Text, 10), new("Quantidade", ColumnFormat.Quantity, 18),
            new("Custo", ColumnFormat.Real, 18), new("Classe ABC", ColumnFormat.Text, 11), new("Última venda", ColumnFormat.Date, 14), new("Dias sem venda", ColumnFormat.Count, 14),
            new("Vendido no período", ColumnFormat.Quantity, 20), new("Cobertura (dias)", ColumnFormat.Decimal, 16), new("Giro mensal", ColumnFormat.Decimal, 13),
            new("Venda média mensal", ColumnFormat.Quantity, 20), new("Variação", ColumnFormat.Percent, 11),
        ]), analysis.Rows.Select(Position), cancellationToken);
        Sheet(writer, new SheetLayout("Fechamentos", "5B9BD5",
            [new("Mês", ColumnFormat.Text, 22), new("Estoque a custo", ColumnFormat.Real, 22), new("Média de 3 meses", ColumnFormat.Real, 22), new("Situação", ColumnFormat.Text, 18)], Landscape: false),
            analysis.Closings.Select(month => new[]
            {
                Cell.Text(month.Month.Label), month.Cost is { } cost ? Cell.Money(cost) : Cell.Empty,
                month.Average is { } average ? Cell.Money(average.RoundScaled(0)) : Cell.Empty,
                Cell.Text(month.Cost is null ? "Sem fechamento" : month.IsPartial ? "Mês em andamento" : ""),
            }), cancellationToken);
        Sheet(writer, new SheetLayout("Vendas", "5B9BD5",
            [new("Mês", ColumnFormat.Text, 22), new("Unidade", ColumnFormat.Text, 12), new("Quantidade", ColumnFormat.Quantity, 22), new("Situação", ColumnFormat.Text, 18)], Landscape: false),
            analysis.Sales.Select(month => new[]
            {
                Cell.Text(month.Month.Label), Cell.Text(month.Unit), month.Quantity is { } quantity ? Cell.Quantity(quantity) : Cell.Empty,
                Cell.Text(month.Quantity is null ? "Sem dados" : month.IsPartial ? "Mês incompleto" : ""),
            }), cancellationToken);
        var performance = report.Performance;
        Sheet(writer, new SheetLayout("Produtos", "18B7B1",
        [
            new("Código", ColumnFormat.Text, 16), new("Produto", ColumnFormat.Text, 44, Wraps: true), new("Grupo", ColumnFormat.Text, 22), new("Unidade", ColumnFormat.Text, 10),
            new($"Vendas {performance.Target.ShortLabel}", ColumnFormat.Quantity, 24), new($"Vendas {performance.Previous.ShortLabel}", ColumnFormat.Quantity, 24), new("Variação", ColumnFormat.Percent, 12),
            new($"Saldo em {performance.Target.End.ShortLabel}", ColumnFormat.Quantity, 20), new("Custo do saldo", ColumnFormat.Real, 18), new("Cobertura (dias)", ColumnFormat.Decimal, 16),
            new("Giro mensal", ColumnFormat.Decimal, 13), new("Meses com venda", ColumnFormat.Count, 16),
        ]), performance.Rows.Where(row => !row.IsIdle).Select(row => new[]
        {
            Cell.Text(row.Product.Code), Cell.Text(row.Product.Name), Cell.Text(row.Product.Group), Cell.Text(row.Unit), Quantity(row.Sold), Quantity(row.Previous), Percent(row.Percentage),
            Quantity(row.Stock), Money(row.Cost), Cell.Ratio(row.Coverage), Cell.Ratio(row.Turnover), row.PositiveMonths is { } months ? Cell.Whole(months) : Cell.Empty,
        }), cancellationToken);
        if (report.Comparisons is [var first, ..])
        {
            Column[] Columns(ColumnFormat format) =>
            [
                new("Medida", ColumnFormat.Text, 20), new("Unidade", ColumnFormat.Text, 10), new("Código", ColumnFormat.Text, 16), new("Produto", ColumnFormat.Text, 44, Wraps: true),
                new(first.Start.ShortLabel, format, 20), new(first.End.ShortLabel + (first.Start == first.End ? " " : ""), format, 20), new("Diferença", format, 20),
            ];
            Sheet(writer, new SheetLayout("Comparação a custo", "1F4E78", Columns(ColumnFormat.Real)), Differences(MeasureKind.Cost), cancellationToken);
            Sheet(writer, new SheetLayout("Comparação em quantidade", "1F4E78", Columns(ColumnFormat.Quantity)), Differences(MeasureKind.Quantity).Concat(Differences(MeasureKind.Sales)), cancellationToken);
        }

        Sheet(writer, new SheetLayout("Alertas", "C45B12",
        [
            new("Alerta", ColumnFormat.Text, 26), new("Código", ColumnFormat.Text, 16), new("Produto", ColumnFormat.Text, 44, Wraps: true), new("Filial", ColumnFormat.Text, 22),
            new("Unidade", ColumnFormat.Text, 10), new("Quantidade", ColumnFormat.Quantity, 18), new("Custo", ColumnFormat.Real, 18), new("Última venda", ColumnFormat.Date, 14),
            new("Dias sem venda", ColumnFormat.Count, 14), new("Cobertura (dias)", ColumnFormat.Decimal, 16),
        ]), Alert("Parado", alerts.Stale).Concat(Alert("Cobertura baixa", alerts.LowCoverage)).Concat(Alert("Sem venda registrada", alerts.NoSale)), cancellationToken);
        writer.Complete($"{(data.IsSimulated ? "Dados sintéticos — " : "")}Estoque — {data.AsOf:dd/MM/yyyy}", "Posição de estoque", $"Base {data.SourceHash}", now, "LIARTE, estoque");
        _written = writer.Contents;
    }

    /// <summary>Relê o arquivo e compara cada célula e os totais das posições.</summary>
    public void Verify(string path, CancellationToken cancellationToken)
    {
        var saved = XlsxReader.Read(path, _layouts, cancellationToken);
        var positions = saved[1];
        if (!saved.Select(sheet => (sheet.Name, sheet.Rows, sheet.Digest)).SequenceEqual(_written.Select(sheet => (sheet.Name, sheet.Rows, sheet.Digest)))
            || positions.Rows != analysis.Rows.Count || positions.Totals[8] != analysis.TotalCost
            || positions.Totals[7] != analysis.Quantities.Aggregate(BigInteger.Zero, (sum, item) => sum + item.Quantity))
        {
            throw new ExportException("O arquivo salvo divergiu da consulta e não foi publicado.");
        }
    }

    private void Sheet(XlsxWriter writer, SheetLayout layout, IEnumerable<Cell[]> rows, CancellationToken cancellationToken)
    {
        _layouts.Add(layout);
        writer.BeginSheet(layout);
        var count = 0;
        foreach (var row in rows)
        {
            if (count++ % 1024 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            writer.WriteRow(row);
        }

        writer.EndSheet();
    }

    private Cell[] Position(StockRow row) =>
    [
        Cell.Text(row.Product.Code), Cell.Text(row.Product.Name), Cell.Text(row.Product.Group), Cell.Text(row.Product.Kind), Cell.Text(_branches.GetValueOrDefault(row.Balance.Branch, row.Balance.Branch)),
        Cell.Text(_warehouses.GetValueOrDefault(row.Balance.Warehouse, row.Balance.Warehouse)), Cell.Text(row.Balance.Unit), Cell.Quantity(row.Balance.Quantity), Cell.Money(row.Balance.Cost),
        Cell.Text(row.Class == AbcClass.None ? "" : row.Class.ToString()), Date(row.LastSale), row.DaysSinceSale is { } days ? Cell.Whole(days) : Cell.Empty, Cell.Quantity(row.Sold),
        Cell.Ratio(row.Coverage), Cell.Ratio(row.Turnover), row.MonthlyMean is { } mean ? Cell.Quantity(mean.RoundScaled(0)) : Cell.Empty, Cell.Ratio(row.Variation),
    ];

    private IEnumerable<Cell[]> Differences(MeasureKind kind) => report.Comparisons.Where(item => item.Measure.Kind == kind).SelectMany(item => item.Products.Select(row => new[]
    {
        Cell.Text(kind == MeasureKind.Sales ? "Vendas" : "Estoque"), Cell.Text(item.Measure.Unit), Cell.Text(row.Key), Cell.Text(row.Name),
        kind == MeasureKind.Cost ? Money(row.Before) : Quantity(row.Before), kind == MeasureKind.Cost ? Money(row.After) : Quantity(row.After), kind == MeasureKind.Cost ? Money(row.Change) : Quantity(row.Change),
    }));

    private static Cell Quantity(BigInteger? value) => value is { } quantity ? Cell.Quantity(quantity) : Cell.Empty;

    private static Cell Money(BigInteger? value) => value is { } cents ? Cell.Money(cents) : Cell.Empty;

    private static Cell Percent(ExactRatio? value) => value is { } percentage ? Cell.Ratio(ExactRatio.Create(percentage.Numerator, percentage.Denominator * 100)) : Cell.Empty;

    private IEnumerable<Cell[]> Alert(string name, IReadOnlyList<StockAlert> items) => items.Select(item => new[]
    {
        Cell.Text(name), Cell.Text(item.Product.Code), Cell.Text(item.Product.Name), Cell.Text(_branches.GetValueOrDefault(item.Branch, item.Branch)), Cell.Text(item.Unit),
        Cell.Quantity(item.Quantity), Cell.Money(item.Cost), Date(item.LastSale), item.DaysSinceSale is { } days ? Cell.Whole(days) : Cell.Empty, Cell.Ratio(item.Coverage),
    });

    private static Cell Date(DateOnly? day) => day is { } value ? Cell.Date(value) : Cell.Empty;

    private IEnumerable<(string Name, string Value)> Summary()
    {
        if (data.IsSimulated)
        {
            yield return ("Aviso", "Dados sintéticos, sem uso comercial");
        }

        yield return ("Data da posição", data.AsOf.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture));
        yield return ("Origem", data.SourceName);
        yield return ("Identificação da origem", data.SourceHash);
        yield return ("Período", analysis.Selection.Period.Label);
        yield return ("Estoque a custo", ExactNumbers.Real(analysis.TotalCost));
        yield return ("Produtos com saldo", ExactNumbers.Format(analysis.ProductsInStock));
        foreach (var (unit, quantity) in analysis.Quantities)
        {
            yield return ($"Quantidade em {unit}", ExactNumbers.Format(ExactRatio.Create(quantity, InventoryData.Scale), 3));
        }

        yield return ("Giro mensal, mediana", analysis.MedianTurnover is null ? "Indisponível" : $"{ExactNumbers.Format(analysis.MedianTurnover, 2)} em {analysis.TurnoverMonth?.InlineLabel}");
        yield return ("Custo sem venda há mais de 90 dias", ExactNumbers.Real(analysis.StaleCost));
        yield return ("Alerta de estoque parado", $"Última venda há mais de {alerts.Policy.StaleDays} dias");
        yield return ("Alerta de cobertura", alerts.HasCoverage ? $"Menos de {alerts.Policy.CoverageDays} dias" : "Indisponível neste recorte");
        yield return ("Vendas por produto", $"{report.Performance.Target.ShortLabel} em relação a {report.Performance.Previous.ShortLabel}" + (report.Performance.Issue is { } gap ? $". {StockText.Of(gap)}" : ""));
        foreach (var item in report.Comparisons.Where(item => item.Issue is not null))
        {
            yield return ($"Comparação indisponível: {(item.Measure.Kind == MeasureKind.Sales ? "vendas" : "estoque")} {item.Measure.Unit}".TrimEnd(), StockText.Of(item.Issue!));
        }

        var selection = analysis.Selection;
        foreach (var (name, values) in new (string, IEnumerable<string>)[]
        {
            ("Produtos", selection.Products), ("Grupos", selection.Groups), ("Tipos", selection.Kinds),
            ("Filiais", selection.Branches.Select(code => _branches.GetValueOrDefault(code, code))),
            ("Armazéns", selection.Warehouses.Select(code => _warehouses.GetValueOrDefault(code, code))), ("Unidades", selection.Units),
            ("Classes", selection.Classes.Select(StockText.Of)), ("Última venda", selection.Recencies.Select(StockText.Of)), ("Saldo", selection.Signs.Select(StockText.Of)),
        })
        {
            if (values.Any())
            {
                yield return ("Filtro: " + name, string.Join(", ", values));
            }
        }

        foreach (var note in data.Notes)
        {
            yield return ("Nota da origem", note);
        }
    }
}
