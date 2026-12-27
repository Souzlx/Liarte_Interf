using System.Diagnostics;
using System.Text.Json;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Domain;
using LIARTE.Modules.Inventory.Infrastructure;

namespace LIARTE.Tools;

/// <summary>Confere uma base local contra o LIARTE Python e exporta a planilha. Não escreve valores nem nomes na saída.</summary>
internal static class InventoryTrial
{
    public static async Task<bool> RunAsync(string basePath, string expectedPath)
    {
        var folder = Path.Combine(Path.GetTempPath(), "liarte-estoque-" + Guid.NewGuid().ToString("N"));
        try
        {
            var watch = Stopwatch.StartNew();
            var data = await new InventoryFileStore(folder).ImportAsync(basePath, CancellationToken.None);
            Console.WriteLine($"Leitura e validação: {watch.ElapsedMilliseconds} ms, {data.Balances.Count} saldos, {data.Closings.Count} fechamentos, {data.Sales.Count} vendas");
            watch.Restart();
            var analysis = InventoryAnalyzer.Analyze(data, StockSelection.Default(data), CancellationToken.None);
            var alerts = StockAlerts.Evaluate(analysis, AlertPolicy.Default);
            Console.WriteLine($"Análise de 12 meses: {watch.ElapsedMilliseconds} ms");
            watch.Restart();
            var history = new StockHistory(data, analysis, data.Coverage, CancellationToken.None);
            var performance = history.Performance(analysis.Selection.Period.End, 3, CancellationToken.None);
            var latest = history.LatestComplete ?? history.Period.End;
            Comparison[] comparisons = [history.Compare(latest.Add(-1), latest, new Measure(MeasureKind.Cost)), .. history.Units.SelectMany(unit => new[] { MeasureKind.Quantity, MeasureKind.Sales }.Select(kind => history.Compare(latest.Add(-1), latest, new Measure(kind, unit))))];
            Console.WriteLine($"Histórico de {history.Period.Count} meses, produtos e comparação: {watch.ElapsedMilliseconds} ms");
            watch.Restart();
            var file = await new InventoryExporter().ExportAsync(new StockReport(data, analysis, alerts, performance, comparisons), Path.Combine(folder, "conferencia.xlsx"), null, CancellationToken.None);
            Console.WriteLine($"Excel gravado e conferido: {watch.ElapsedMilliseconds} ms, {file.Rows} posições");
            using var expected = JsonDocument.Parse(await File.ReadAllBytesAsync(expectedPath));
            var (compared, differences) = InventoryParity.Compare(data, expected.RootElement);
            Console.WriteLine($"Paridade com o Python: {compared} valores, {differences.Count} diferenças");
            foreach (var group in differences.GroupBy(text => text.Split(", ")[1] + ", " + text.Split(", ")[^2].Split(':')[0]).Take(20))
            {
                Console.WriteLine($"  {group.Count()} em {group.Key}");
            }

            return differences.Count == 0;
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
