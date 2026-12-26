using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Numerics;
using System.Security.Authentication;
using System.Text.Json;
using System.Text.RegularExpressions;
using LIARTE.Core;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Infrastructure;

/// <param name="RequestTimeout">Prazo de cada pedido, incluindo a leitura da resposta.</param>
/// <param name="WaitBudget">Espera máxima dentro de uma operação; pausas maiores são devolvidas a quem chamou.</param>
/// <param name="RateLimitAttempts">Pedidos por operação quando a fonte responde 429.</param>
/// <param name="TransientAttempts">Pedidos por operação em falhas de rede ou indisponibilidade.</param>
/// <param name="MaximumBytes">Limite da resposta descompactada.</param>
public sealed record ComexApiOptions(
    TimeSpan RequestTimeout, TimeSpan WaitBudget, int RateLimitAttempts, int TransientAttempts, long MaximumBytes)
{
    public static readonly ComexApiOptions Default = new(TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(90), 4, 2, 100L * 1024 * 1024);
}

/// <summary>
/// Adaptador do contrato público do Comex Stat. Está coberto por respostas simuladas; a homologação
/// com a API real é uma etapa separada e ele ainda não é registrado no aplicativo.
/// </summary>
public sealed partial class ComexApiSource : IComexSource
{
    public const string SourceName = "https://api-comexstat.mdic.gov.br";
    private static readonly TimeSpan DefaultPause = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PauseMargin = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(2);
    private readonly HttpClient _http;
    private readonly string _pausePath;
    private readonly ComexApiOptions _options;
    private readonly TimeProvider _time;
    private readonly Func<double> _jitter;
    private readonly SemaphoreSlim _serial = new(1, 1);

    /// <param name="handler">Transporte. Em produção, use <see cref="CreateHandler"/>.</param>
    /// <param name="pausePath">Arquivo que preserva a pausa solicitada pela fonte entre execuções.</param>
    /// <param name="options">Limites da operação.</param>
    /// <param name="time">Relógio e temporizador.</param>
    /// <param name="jitter">Valor entre 0 e 1 que só acrescenta espera; nunca encurta o prazo da fonte.</param>
    public ComexApiSource(HttpMessageHandler handler, string pausePath, ComexApiOptions? options = null, TimeProvider? time = null, Func<double>? jitter = null)
    {
        _options = options ?? ComexApiOptions.Default;
        _time = time ?? TimeProvider.System;
        _jitter = jitter ?? Random.Shared.NextDouble;
        _pausePath = pausePath;
        _http = new HttpClient(handler) { BaseAddress = new Uri(SourceName), Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("LIARTE-Desktop", "6.0"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public string Name => SourceName;

    public static HttpMessageHandler CreateHandler() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.GZip,
        ConnectTimeout = TimeSpan.FromSeconds(20),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    };

    public async Task<BasePublication> GetPublicationAsync(ImportBase importBase, CancellationToken cancellationToken)
    {
        var path = importBase == ImportBase.General ? "/general/dates/updated" : "/cities/dates/updated";
        using var document = await SendAsync(HttpMethod.Get, path, null, cancellationToken).ConfigureAwait(false);
        try
        {
            var data = document.RootElement.GetProperty("data");
            var month = Month.Parse($"{Text(data, "year")}-{Text(data, "monthNumber").PadLeft(2, '0')}");
            return new BasePublication(month, DateOnly.ParseExact(Text(data, "updated"), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        catch (Exception exception) when (exception is FormatException or KeyNotFoundException or InvalidOperationException)
        {
            throw new ImportContractException("A fonte retornou metadados de publicação inválidos.", exception);
        }
    }

    public async Task<IReadOnlyList<TradeFact>> FetchAsync(
        ImportBase importBase, IReadOnlyList<string> codes, MonthRange period, CancellationToken cancellationToken)
    {
        if (period.Start.Year != period.End.Year)
        {
            throw new ArgumentException("Cada pedido deve ficar dentro de um único ano civil.", nameof(period));
        }

        var municipal = importBase == ImportBase.Municipal;
        var body = new
        {
            flow = "import",
            monthDetail = true,
            period = new { from = period.Start.ToString(), to = period.End.ToString() },
            filters = new[]
            {
                new
                {
                    filter = municipal ? "heading" : "ncm",
                    values = municipal ? codes.Cast<object>().ToArray() : [.. codes.Select(code => (object)int.Parse(code, CultureInfo.InvariantCulture))],
                },
            },
            details = municipal ? new[] { "city", "state", "heading", "country" } : ["ncm", "state", "urf", "country"],
            metrics = municipal ? new[] { "metricFOB", "metricKG" } : ["metricFOB", "metricFreight", "metricInsurance", "metricCIF", "metricKG"],
        };
        using var document = await SendAsync(HttpMethod.Post, municipal ? "/cities?language=pt" : "/general?language=pt", body, cancellationToken).ConfigureAwait(false);
        return ReadFacts(document.RootElement, importBase, codes, period, cancellationToken);
    }

    /// <summary>Converte e confere uma resposta. A lista precisa existir; vazia é válida.</summary>
    public static IReadOnlyList<TradeFact> ReadFacts(
        JsonElement root, ImportBase importBase, IReadOnlyList<string> codes, MonthRange period, CancellationToken cancellationToken)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("list", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            throw new ImportContractException("A resposta não contém uma lista de registros válida.");
        }

        var requested = codes.ToHashSet(StringComparer.Ordinal);
        var accepted = new Dictionary<string, TradeFact>(StringComparer.Ordinal);
        var index = 0;
        foreach (var row in list.EnumerateArray())
        {
            if (index++ % 512 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            TradeFact fact;
            try
            {
                fact = ReadFact(row, importBase);
            }
            catch (Exception exception) when (exception is FormatException or OverflowException or KeyNotFoundException or InvalidOperationException or ImportContractException)
            {
                throw new ImportContractException($"Registro {index} inválido: {exception.Message}", exception);
            }

            if (!requested.Contains(fact.Code) || !period.Contains(fact.Month))
            {
                throw new ImportContractException($"Registro {index} fora do pedido: código {fact.Code}, mês {fact.Month}.");
            }

            if (accepted.TryGetValue(fact.Identity, out var previous)
                && (previous.FobCents, previous.FreightCents, previous.InsuranceCents, previous.Kg) != (fact.FobCents, fact.FreightCents, fact.InsuranceCents, fact.Kg))
            {
                throw new ImportContractException("A fonte retornou registros duplicados com valores divergentes.");
            }

            accepted[fact.Identity] = fact;
        }

        return [.. accepted.Values];
    }

    private static TradeFact ReadFact(JsonElement row, ImportBase importBase)
    {
        var municipal = importBase == ImportBase.Municipal;
        BigInteger Metric(string name) => ExactNumbers.ParsePublished(Text(row, name), name == "metricKG" ? 0 : 2);
        string Label(string name) => row.GetProperty(name) is { ValueKind: JsonValueKind.String } value
            ? value.GetString()! : throw new FormatException($"Campo {name} com formato inválido.");
        var fob = Metric("metricFOB");
        BigInteger? freight = municipal ? null : Metric("metricFreight");
        BigInteger? insurance = municipal ? null : Metric("metricInsurance");
        if (!municipal && Metric("metricCIF") != fob + freight + insurance)
        {
            throw new FormatException("CIF divergente de FOB + frete + seguro.");
        }

        return new TradeFact
        {
            Base = importBase,
            Month = Month.Parse($"{Text(row, "year")}-{Text(row, "monthNumber").PadLeft(2, '0')}"),
            Code = municipal ? SourceLabels.Heading(Text(row, "headingCode")) : SourceLabels.Ncm(Text(row, "coNcm")),
            Description = Label(municipal ? "heading" : "ncm"),
            State = Label("state"),
            Country = Label("country"),
            Place = Label(municipal ? "noMunMinsgUf" : "urf"),
            FobCents = ExactNumbers.ToStored(fob),
            FreightCents = freight is { } value ? ExactNumbers.ToStored(value) : null,
            InsuranceCents = insurance is { } amount ? ExactNumbers.ToStored(amount) : null,
            Kg = ExactNumbers.ToStored(Metric("metricKG")),
        }.Validated();
    }

    /// <summary>Texto original do valor JSON; números não passam por ponto flutuante.</summary>
    private static string Text(JsonElement element, string name)
    {
        var value = element.GetProperty(name);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString()!,
            JsonValueKind.Number => value.GetRawText(),
            _ => throw new FormatException($"Campo {name} ausente ou com formato inválido."),
        };
    }

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        await _serial.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var budget = _options.WaitBudget;
            var previousDelay = TimeSpan.Zero;
            var transientFailures = 0;
            SourceUnavailableException? last = null;
            for (var attempt = 1; ; attempt++)
            {
                budget = await WaitPauseAsync(budget, last, cancellationToken).ConfigureAwait(false);
                var (document, status, delay, failure) = await TryOnceAsync(method, path, body, cancellationToken).ConfigureAwait(false);
                if (document is not null)
                {
                    return document;
                }

                if (status == 429)
                {
                    // Recusas seguidas ampliam a espera; o prazo pedido pela fonte nunca é encurtado.
                    delay = delay!.Value < previousDelay * 2 ? previousDelay * 2 : delay;
                    previousDelay = delay.Value;
                    delay += delay.Value * (0.1 * _jitter());
                    last = new SourceRateLimitException(delay.Value);
                }
                else
                {
                    transientFailures++;
                    last = failure!;
                    delay = delay is { } requested ? requested * (1 + (0.1 * _jitter())) : ReconnectDelay * (1 + _jitter());
                }

                SavePause(_time.GetUtcNow() + delay.Value, status);
                if (status == 429 ? attempt >= _options.RateLimitAttempts : transientFailures >= _options.TransientAttempts)
                {
                    throw last;
                }
            }
        }
        finally
        {
            _serial.Release();
        }
    }

    private async Task<(JsonDocument? Document, int Status, TimeSpan? Delay, SourceUnavailableException? Failure)> TryOnceAsync(
        HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(_options.RequestTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        try
        {
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token).ConfigureAwait(false);
            var content = await ReadLimitedAsync(response, linked.Token).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            if (status == 200)
            {
                var document = Parse(content);
                var code = ErrorCode(document.RootElement);
                if (code is null)
                {
                    return (document, status, null, null);
                }

                document.Dispose();
                if (code != "429")
                {
                    throw new ImportContractException("A fonte recusou os parâmetros da consulta.");
                }

                status = 429;
            }

            if (status is not (429 or 500 or 502 or 503 or 504))
            {
                throw new ImportContractException($"A fonte recusou a consulta (HTTP {status}).");
            }

            return (null, status, RetryDelay(response, System.Text.Encoding.UTF8.GetString(content)),
                new SourceUnavailableException($"A fonte está temporariamente indisponível (HTTP {status})."));
        }
        catch (HttpRequestException exception) when (exception.InnerException is AuthenticationException)
        {
            throw new SourceUnavailableException("Não foi possível validar o certificado HTTPS da fonte. A conexão foi interrompida.", exception);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return (null, 0, null, new SourceUnavailableException("Não foi possível concluir a conexão com a fonte. Verifique a rede.", exception));
        }
    }

    private async Task<byte[]> ReadLimitedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > _options.MaximumBytes)
        {
            throw new ImportContractException("A resposta da fonte excedeu o limite de tamanho.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var block = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(block, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > _options.MaximumBytes)
            {
                throw new ImportContractException("A resposta da fonte excedeu o limite de tamanho.");
            }

            buffer.Write(block, 0, read);
        }

        return buffer.ToArray();
    }

    private static JsonDocument Parse(byte[] content)
    {
        try
        {
            var document = JsonDocument.Parse(content, new JsonDocumentOptions { AllowDuplicateProperties = false });
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                return document;
            }

            document.Dispose();
            throw new ImportContractException("A fonte retornou uma resposta em formato inesperado.");
        }
        catch (JsonException exception)
        {
            throw new ImportContractException("A fonte retornou uma resposta JSON inválida.", exception);
        }
    }

    /// <summary>Algumas recusas chegam com HTTP 200 e o código no corpo.</summary>
    private static string? ErrorCode(JsonElement root)
    {
        var hasError = root.TryGetProperty("error", out var error) && error.ValueKind is not (JsonValueKind.Null or JsonValueKind.False);
        if (!hasError && !(root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False))
        {
            return null;
        }

        return root.TryGetProperty("code", out var code) || (hasError && error.ValueKind == JsonValueKind.Object && error.TryGetProperty("code", out code))
            ? code.ToString()
            : "";
    }

    private TimeSpan RetryDelay(HttpResponseMessage response, string body)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta && delta >= TimeSpan.Zero)
        {
            return delta + PauseMargin;
        }

        if (header?.Date is { } date)
        {
            // Date é da resposta original; Age desconta o tempo em que ela ficou em um cache.
            var origin = response.Headers.Date ?? _time.GetUtcNow();
            var age = response.Headers.Date is null ? TimeSpan.Zero : response.Headers.Age ?? TimeSpan.Zero;
            var remaining = date - origin - age;
            return (remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero) + PauseMargin;
        }

        return SecondsInMessage().Match(body) is { Success: true } match
            ? TimeSpan.FromSeconds(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)) + PauseMargin
            : DefaultPause;
    }

    private sealed record PauseState(DateTimeOffset Until, int Status);

    private async Task<TimeSpan> WaitPauseAsync(TimeSpan budget, SourceUnavailableException? previous, CancellationToken cancellationToken)
    {
        var pause = LoadPause();
        var remaining = (pause?.Until ?? DateTimeOffset.MinValue) - _time.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
        {
            return budget;
        }

        if (remaining > budget)
        {
            throw pause!.Status == 429
                ? new SourceRateLimitException(remaining)
                : previous ?? new SourceUnavailableException("A fonte continua temporariamente indisponível.");
        }

        await Task.Delay(remaining, _time, cancellationToken).ConfigureAwait(false);
        return budget - remaining;
    }

    private PauseState? LoadPause()
    {
        try
        {
            return File.Exists(_pausePath) ? JsonSerializer.Deserialize<PauseState>(File.ReadAllBytes(_pausePath)) : null;
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            return null;
        }
    }

    private void SavePause(DateTimeOffset until, int status)
    {
        if (LoadPause() is { } current && current.Until > until)
        {
            return;
        }

        AtomicFile.Write(_pausePath, JsonSerializer.SerializeToUtf8Bytes(new PauseState(until, status)));
    }

    [GeneratedRegex(@"\b([0-9]{1,6})\s*segundos?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecondsInMessage();
}
