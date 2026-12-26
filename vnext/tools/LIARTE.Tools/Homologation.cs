using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;

namespace LIARTE.Tools;

/// <summary>
/// Homologação do contrato do Comex Stat em uma pasta própria: um NCM em no máximo dois anos civis ou,
/// depois dela, a carga integral do catálogo, igual à primeira atualização do aplicativo. Guarda as respostas para que a referência Python confira os
/// mesmos dados sem consultar a fonte outra vez.
/// </summary>
public static class Homologation
{
    public const string ResultName = "resultado.json";
    private const string DatabaseName = "importacoes.sqlite3";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <returns>Verdadeiro quando todas as conferências passaram.</returns>
    public static async Task<bool> RunAsync(
        string folder, string ncm, Month start, HttpMessageHandler transport, bool simulated, TextWriter output, CancellationToken cancellationToken, TimeProvider? time = null) =>
        await RunAsync(folder, new ImportCatalog([ncm], ComexApiSource.SourceName), start, transport, simulated, output, cancellationToken, time).ConfigureAwait(false);

    /// <summary>Todos os NCMs desde o início da série. São dois pedidos por ano civil e quatro de publicação.</summary>
    public static async Task<bool> RunCatalogAsync(
        string folder, HttpMessageHandler transport, bool simulated, TextWriter output, CancellationToken cancellationToken, TimeProvider? time = null) =>
        await RunAsync(folder, ImportCatalog.Default(ComexApiSource.SourceName), Month.First, transport, simulated, output, cancellationToken, time).ConfigureAwait(false);

    private static async Task<bool> RunAsync(
        string folder, ImportCatalog catalog, Month start, HttpMessageHandler transport, bool simulated, TextWriter output, CancellationToken cancellationToken, TimeProvider? time)
    {
        var clock = time ?? TimeProvider.System;
        if (catalog.Codes.Count == 1 && start.Year < clock.GetUtcNow().Year - 1)
        {
            throw new InvalidOperationException("Escolha um mês inicial do ano atual ou do anterior: a homologação não faz cargas longas.");
        }

        var database = Path.Combine(folder, DatabaseName);
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any() && !File.Exists(database))
        {
            throw new InvalidOperationException("Use uma pasta nova ou a de uma homologação interrompida.");
        }

        Directory.CreateDirectory(folder);
        using var recorder = new RecordingHandler(transport, Path.Combine(folder, "respostas"), clock);
        var store = new SqliteImportStore(database, catalog, clock);
        var source = new ComexApiSource(recorder, Path.Combine(folder, "pausa.json"), time: clock);
        var synchronizer = new ImportSynchronizer(store, source, SyncOptions.Default with { FirstMonth = start }, clock);

        var watch = Stopwatch.StartNew();
        var first = await synchronizer.SynchronizeAsync(true, false, null, cancellationToken).ConfigureAwait(false);
        var elapsed = watch.Elapsed;
        var requests = recorder.Count;
        var second = await synchronizer.SynchronizeAsync(false, false, null, cancellationToken).ConfigureAwait(false);

        var reader = new SqliteImportReader(database, catalog);
        var revision = await reader.GetActiveRevisionAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("A carga não ativou uma revisão.");
        var bases = new Dictionary<string, object>();
        var records = 0L;
        foreach (var (name, importBase) in new[] { ("geral", ImportBase.General), ("municipal", ImportBase.Municipal) })
        {
            var result = await reader.QueryAsync(new Selection { Period = revision.Coverage, Base = importBase }, null, cancellationToken).ConfigureAwait(false);
            bases[name] = Describe(result.Analysis);
            records += result.Analysis.Total.Records;
            await output.WriteLineAsync($"{name}: {ExactNumbers.Format(result.Analysis.Total.Records)} registros, {ExactNumbers.Money(result.Analysis.Total.ValueCents)}, {ExactNumbers.Format(result.Analysis.Total.Kg)} kg").ConfigureAwait(false);
        }

        var checks = new Dictionary<string, bool>
        {
            ["a primeira carga ativou uma revisão"] = first is SyncOutcome.Updated or SyncOutcome.Unchanged,
            ["a segunda verificação não consultou a fonte"] = second == SyncOutcome.Throttled && recorder.Count == requests,
            ["há registros para comparar"] = records > 0,
            ["nenhum pedido foi recusado"] = recorder.Refused == 0,
        };
        var report = new
        {
            simulado = simulated,
            ncms = catalog.Codes,
            inicio = revision.Coverage.Start.ToString(),
            fim = revision.Coverage.End.ToString(),
            publicacao = revision.Publication.General.Updated.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            revisao = revision.Digest,
            pedidos = recorder.Count,
            segundos = Math.Round(elapsed.TotalSeconds, 1),
            conferencias = checks,
            bases,
        };
        await File.WriteAllTextAsync(Path.Combine(folder, ResultName), JsonSerializer.Serialize(report, Json) + "\n", cancellationToken).ConfigureAwait(false);
        foreach (var (check, passed) in checks)
        {
            await output.WriteLineAsync($"{(passed ? "ok   " : "FALHA")} {check}").ConfigureAwait(false);
        }

        await output.WriteLineAsync($"{recorder.Count} pedidos. Resultado em {Path.Combine(folder, ResultName)}").ConfigureAwait(false);
        return checks.Values.All(passed => passed);
    }

    private static object Describe(MarketAnalysis analysis) => new
    {
        registros = analysis.Total.Records,
        fob = analysis.Total.FobCents.ToString(CultureInfo.InvariantCulture),
        valor = analysis.Total.ValueCents.ToString(CultureInfo.InvariantCulture),
        kg = analysis.Total.Kg.ToString(CultureInfo.InvariantCulture),
        meses = analysis.Months.Select(month => new[]
        {
            month.Month.ToString(), month.Total.Records.ToString(CultureInfo.InvariantCulture),
            month.Total.ValueCents.ToString(CultureInfo.InvariantCulture), month.Total.Kg.ToString(CultureInfo.InvariantCulture),
        }),
        origens = analysis.Origins.OrderBy(origin => origin.Country, StringComparer.Ordinal).Select(origin => new[]
        {
            origin.Country, origin.Total.ValueCents.ToString(CultureInfo.InvariantCulture), origin.Total.Kg.ToString(CultureInfo.InvariantCulture),
        }),
    };

    /// <summary>Guarda cada resposta como chegou. Os pedidos ficam em um índice, na ordem em que foram feitos.</summary>
    private sealed class RecordingHandler(HttpMessageHandler inner, string folder, TimeProvider time) : DelegatingHandler(inner)
    {
        private const long MaximumBytes = 100L * 1024 * 1024;

        public int Count { get; private set; }
        public int Refused { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(folder);
            Count++;
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var started = time.GetTimestamp();
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            await response.Content.LoadIntoBufferAsync(MaximumBytes, cancellationToken).ConfigureAwait(false);
            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            Refused += response.StatusCode == HttpStatusCode.OK ? 0 : 1;
            var name = $"{Directory.GetFiles(folder, "*.json").Length + 1:00}{request.RequestUri!.AbsolutePath.Replace('/', '-')}.json";
            await File.WriteAllBytesAsync(Path.Combine(folder, name), content, cancellationToken).ConfigureAwait(false);
            var entry = JsonSerializer.Serialize(new
            {
                arquivo = name,
                metodo = request.Method.Method,
                caminho = request.RequestUri.PathAndQuery,
                corpo = body,
                status = (int)response.StatusCode,
                espera = response.Headers.RetryAfter?.ToString(),
                milissegundos = (long)time.GetElapsedTime(started).TotalMilliseconds,
                bytes = content.Length,
            });
            await File.AppendAllTextAsync(Path.Combine(folder, "pedidos.jsonl"), entry + "\n", cancellationToken).ConfigureAwait(false);
            return response;
        }
    }
}

/// <summary>Responde ao contrato HTTP com as linhas de um arquivo de paridade. Não abre conexões.</summary>
public sealed class SimulatedComexHandler(JsonElement document) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (request.Content is null)
        {
            var end = document.GetProperty("end").GetString()!.Split('-');
            return Reply($$"""{"data":{"updated":"{{document.GetProperty("updated").GetString()}}","year":"{{end[0]}}","monthNumber":"{{end[1]}}"},"success":true}""");
        }

        using var body = JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var general = path == "/general";
        var period = body.RootElement.GetProperty("period");
        var codes = body.RootElement.GetProperty("filters")[0].GetProperty("values").EnumerateArray()
            .Select(value => value.ToString().PadLeft(general ? 8 : 4, '0')).ToHashSet(StringComparer.Ordinal);
        var rows = document.GetProperty(general ? "general" : "municipal").EnumerateArray().Where(row =>
        {
            var month = $"{row.GetProperty("year").GetString()}-{row.GetProperty("monthNumber").GetString()}";
            return codes.Contains(row.GetProperty(general ? "coNcm" : "headingCode").GetString()!)
                && string.CompareOrdinal(month, period.GetProperty("from").GetString()) >= 0 && string.CompareOrdinal(month, period.GetProperty("to").GetString()) <= 0;
        });
        return Reply($$$"""{"data":{"list":[{{{string.Join(',', rows.Select(row => row.GetRawText()))}}}]},"success":true}""");
    }

    private static HttpResponseMessage Reply(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
