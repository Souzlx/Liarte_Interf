using System.Diagnostics;
using System.Text.Json;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using LIARTE.Modules.Imports.Reports;

namespace LIARTE.Tools;

internal static class Benchmark
{
    private static readonly MonthRange Year = new(new Month(2025, 10), new Month(2026, 9));

    /// <summary>Mesmos recortes de tools/parity/desempenho_python.py.</summary>
    public static readonly (string Name, Selection Selection)[] Scenarios =
    [
        ("12 meses, sem filtro", new Selection { Period = Year }),
        ("Todo o período, sem filtro", new Selection { Period = VolumeSource.Period }),
        ("12 meses, 1 NCM e 2 origens", new Selection { Period = Year, Codes = ["29161220"], Countries = ["País 03", "País 17"] }),
        ("Todo o período, CIF/kg decrescente", new Selection { Period = VolumeSource.Period, Sort = SortColumn.UnitPrice, Descending = true }),
        ("Todo o período, busca \"porto 07 sp\"", new Selection { Period = VolumeSource.Period, Search = "porto 07 sp" }),
        ("Todo o período, página 500", new Selection { Period = VolumeSource.Period, Page = 500 }),
    ];

    public static async Task SeedAsync(string path, int records)
    {
        if (File.Exists(path))
        {
            throw new InvalidOperationException("O arquivo já existe. Escolha outro nome.");
        }

        var clock = Stopwatch.StartNew();
        var store = new SqliteImportStore(path, VolumeSource.Catalog);
        var options = SyncOptions.Default with { FirstMonth = VolumeSource.Period.Start };
        await new ImportSynchronizer(store, new VolumeSource(records), options).SynchronizeAsync(true, false, null, CancellationToken.None);
        Report(new { records, seconds = clock.Elapsed.TotalSeconds, peakMegabytes = PeakMegabytes(), fileMegabytes = new FileInfo(path).Length / 1048576d });
    }

    /// <summary>Uma consulta em um processo novo: inclui abertura do SQLite e compilação JIT.</summary>
    public static async Task ColdAsync(string path)
    {
        var clock = Stopwatch.StartNew();
        await new SqliteImportReader(path, VolumeSource.Catalog).QueryAsync(Scenarios[0].Selection, null, CancellationToken.None);
        Report(new { milliseconds = clock.Elapsed.TotalMilliseconds, peakMegabytes = PeakMegabytes() });
    }

    public static async Task MeasureAsync(string path, int repetitions)
    {
        var results = new List<object>();
        foreach (var (name, selection) in Scenarios)
        {
            var fresh = new List<double>();
            var cached = new List<double>();
            var warm = new SqliteImportReader(path, VolumeSource.Catalog);
            await warm.QueryAsync(selection, null, CancellationToken.None);
            for (var index = 0; index < repetitions; index++)
            {
                // Um leitor novo não tem análises guardadas: mede o recorte calculado do zero.
                fresh.Add(await TimeAsync(() => new SqliteImportReader(path, VolumeSource.Catalog).QueryAsync(selection, null, CancellationToken.None)));
                cached.Add(await TimeAsync(() => warm.QueryAsync(selection, null, CancellationToken.None)));
            }

            var result = await warm.QueryAsync(selection, null, CancellationToken.None);
            results.Add(new
            {
                scenario = name,
                repetitions,
                median = Percentile(fresh, 0.5),
                p95 = Percentile(fresh, 0.95),
                repeatMedian = Percentile(cached, 0.5),
                repeatP95 = Percentile(cached, 0.95),
                records = result.Analysis.Total.Records,
                valueCents = result.Analysis.Total.ValueCents.ToString(),
                matches = result.Records.Total,
            });
        }

        var options = new List<double>();
        for (var index = 0; index < repetitions; index++)
        {
            options.Add(await TimeAsync(() => new SqliteImportReader(path, VolumeSource.Catalog).GetOptionsAsync(VolumeSource.Period, ImportBase.General, CancellationToken.None)));
        }

        Report(new
        {
            runtime = Environment.Version.ToString(),
            system = Environment.OSVersion.VersionString,
            processors = Environment.ProcessorCount,
            fileMegabytes = new FileInfo(path).Length / 1048576d,
            peakMegabytes = PeakMegabytes(),
            results,
            filterOptions = new { median = Percentile(options, 0.5), p95 = Percentile(options, 0.95) },
        });
    }

    /// <summary>Tempo e memória de um arquivo exportado, incluindo a releitura que o confere.</summary>
    public static async Task ExportReportAsync(string path, string destination, string logo)
    {
        var pdf = Path.GetExtension(destination).Equals(".pdf", StringComparison.OrdinalIgnoreCase);
        var reader = new SqliteImportReader(path, VolumeSource.Catalog);
        var revision = await reader.GetActiveRevisionAsync(CancellationToken.None) ?? throw new InvalidOperationException("A base não tem dados.");
        var folder = Path.GetDirectoryName(Path.GetFullPath(destination))!;
        var exporter = new ImportExporter(reader, VolumeSource.Catalog, () => new ReportAssets(File.ReadAllBytes(logo)), Path.Combine(folder, "exportacoes"));
        var request = new ExportRequest(
            pdf ? ExportFormat.Pdf : ExportFormat.Excel, pdf ? ExportScope.Selection : ExportScope.FullPeriod, new Selection { Period = Year }, revision.Id, destination);
        var clock = Stopwatch.StartNew();
        var result = await exporter.ExportAsync(request, null, CancellationToken.None);
        Report(new { result.Records, result.Rows, result.Pages, seconds = clock.Elapsed.TotalSeconds, peakMegabytes = PeakMegabytes(), fileMegabytes = new FileInfo(destination).Length / 1048576d });
    }

    /// <summary>Linhas no formato da API, uma por linha do arquivo, para alimentar a referência Python.</summary>
    public static void Export(string path, int records)
    {
        if (File.Exists(path))
        {
            throw new InvalidOperationException("O arquivo já existe. Escolha outro nome.");
        }

        var source = new VolumeSource(records);
        using var writer = new StreamWriter(path);
        static string Money(long cents) => FormattableString.Invariant($"{cents / 100}.{cents % 100:00}");
        foreach (var importBase in Enum.GetValues<ImportBase>())
        {
            foreach (var fact in source.Generate(importBase, VolumeSource.Catalog.CodesFor(importBase), VolumeSource.Period))
            {
                var row = new Dictionary<string, string>
                {
                    ["year"] = $"{fact.Month.Year}",
                    ["monthNumber"] = $"{fact.Month.Number:00}",
                    ["state"] = fact.State,
                    ["country"] = fact.Country,
                    ["metricFOB"] = Money(fact.FobCents),
                    ["metricKG"] = $"{fact.Kg}",
                };
                if (importBase == ImportBase.General)
                {
                    (row["coNcm"], row["ncm"], row["urf"]) = (fact.Code, fact.Description, fact.Place);
                    (row["metricFreight"], row["metricInsurance"]) = (Money(fact.FreightCents!.Value), Money(fact.InsuranceCents!.Value));
                    row["metricCIF"] = Money(fact.FobCents + fact.FreightCents.Value + fact.InsuranceCents.Value);
                }
                else
                {
                    (row["headingCode"], row["heading"], row["noMunMinsgUf"]) = (fact.Code, fact.Description, fact.Place);
                }

                writer.WriteLine(JsonSerializer.Serialize(row));
            }
        }
    }

    private static async Task<double> TimeAsync(Func<Task> action)
    {
        var clock = Stopwatch.StartNew();
        await action();
        return clock.Elapsed.TotalMilliseconds;
    }

    private static double Percentile(List<double> values, double fraction)
    {
        var ordered = values.Order().ToArray();
        return Math.Round(ordered[Math.Max(0, (int)Math.Ceiling(ordered.Length * fraction) - 1)], 1);
    }

    private static double PeakMegabytes()
    {
        using var process = Process.GetCurrentProcess();
        return Math.Round(process.PeakWorkingSet64 / 1048576d, 1);
    }

    private static void Report(object value) => Console.WriteLine(JsonSerializer.Serialize(value, new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    }));
}
