using System.Net;
using System.Text;
using System.Text.Json;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;

namespace LIARTE.Modules.Imports.Tests;

/// <summary>Contrato HTTP com respostas simuladas. Nenhum teste acessa a rede.</summary>
public sealed class ComexApiSourceTests : IDisposable
{
    private const string Metadata = """{"data":{"updated":"2026-10-06","year":"2026","monthNumber":"09"},"success":true}""";
    private static readonly MonthRange Year = new(new Month(2026, 1), new Month(2026, 9));
    private static readonly ComexApiOptions Options = ComexApiOptions.Default with { RequestTimeout = InstantTime.NeverFires };
    private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "liarte-vnext-testes", Guid.NewGuid().ToString("N"))).FullName;
    private readonly InstantTime _time = new();
    private readonly FakeHandler _handler = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Metadados_e_consulta_seguem_o_contrato_documentado()
    {
        _handler.Reply(HttpStatusCode.OK, Metadata);
        _handler.Reply(HttpStatusCode.OK, Response(Row()));
        var source = Source();
        Assert.Equal(new BasePublication(new Month(2026, 9), new DateOnly(2026, 10, 6)), await source.GetPublicationAsync(ImportBase.General, Token));
        var fact = Assert.Single(await source.FetchAsync(ImportBase.General, ["01012100"], Year, Token));
        Assert.Equal((1050L, 200L, 5L, 7L, "01012100"), (fact.FobCents, fact.FreightCents!.Value, fact.InsuranceCents!.Value, fact.Kg, fact.Code));
        Assert.Equal("GET https://api-comexstat.mdic.gov.br/general/dates/updated", _handler.Requests[0]);
        Assert.Equal("POST https://api-comexstat.mdic.gov.br/general?language=pt", _handler.Requests[1]);
        using var body = JsonDocument.Parse(_handler.Bodies[1]);
        Assert.Equal(1012100, body.RootElement.GetProperty("filters")[0].GetProperty("values")[0].GetInt32());
        Assert.Equal("""{"from":"2026-01","to":"2026-09"}""", body.RootElement.GetProperty("period").GetRawText());
    }

    [Fact]
    public async Task Base_municipal_usa_SH4_e_nao_inventa_frete()
    {
        _handler.Reply(HttpStatusCode.OK, Response("""
            {"headingCode":"2916","heading":"Ácidos","year":"2026","monthNumber":"9","state":"São Paulo","noMunMinsgUf":"Santos - SP","country":"China","metricFOB":10,"metricKG":"3"}
            """));
        var fact = Assert.Single(await Source().FetchAsync(ImportBase.Municipal, ["2916"], Year, Token));
        Assert.Equal((null, null, "2916", 1000L), (fact.FreightCents, fact.InsuranceCents, fact.Code, fact.FobCents));
        Assert.Contains("\"heading\"", _handler.Bodies[0]);
        Assert.DoesNotContain("metricCIF", _handler.Bodies[0]);
    }

    [Fact]
    public async Task Http_429_respeita_Retry_After_integral_e_amplia_recusas_seguidas()
    {
        _handler.Reply(HttpStatusCode.TooManyRequests, "", "20");
        _handler.Reply(HttpStatusCode.TooManyRequests, "", "5");
        _handler.Reply(HttpStatusCode.OK, Metadata);
        await Source().GetPublicationAsync(ImportBase.General, Token);
        Assert.Equal([20.5, 41], _time.Delays.Select(delay => delay.TotalSeconds));
    }

    [Theory]
    [InlineData("""{"success":false,"error":{"code":429,"message":"Tente em 12 segundos"}}""", 12.5)]
    [InlineData("""{"success":false,"code":"429"}""", 30)]
    public async Task Recusa_com_HTTP_200_tambem_pausa(string payload, double seconds)
    {
        _handler.Reply(HttpStatusCode.OK, payload);
        _handler.Reply(HttpStatusCode.OK, Metadata);
        await Source().GetPublicationAsync(ImportBase.General, Token);
        Assert.Equal(seconds, Assert.Single(_time.Delays).TotalSeconds);
    }

    [Fact]
    public async Task Retry_After_com_data_desconta_a_idade_da_resposta()
    {
        _handler.Reply(HttpStatusCode.TooManyRequests, "", null, response =>
        {
            response.Headers.Date = _time.GetUtcNow().AddDays(3);
            response.Headers.Age = TimeSpan.FromSeconds(10);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(_time.GetUtcNow().AddDays(3).AddSeconds(40));
        });
        _handler.Reply(HttpStatusCode.OK, Metadata);
        await Source().GetPublicationAsync(ImportBase.General, Token);
        Assert.Equal(30.5, Assert.Single(_time.Delays).TotalSeconds, 0.001);
    }

    [Fact]
    public async Task Pausa_longa_e_devolvida_e_vale_apos_reiniciar_sem_novo_pedido()
    {
        _handler.Reply(HttpStatusCode.TooManyRequests, "", "600");
        var error = await Assert.ThrowsAsync<SourceRateLimitException>(() => Source().GetPublicationAsync(ImportBase.General, Token));
        Assert.True(error.RetryAfter >= TimeSpan.FromSeconds(600));
        await Assert.ThrowsAsync<SourceRateLimitException>(() => Source().GetPublicationAsync(ImportBase.General, Token));
        Assert.Single(_handler.Requests);
        Assert.Empty(_time.Delays);
        _time.Now += TimeSpan.FromSeconds(700);
        _handler.Reply(HttpStatusCode.OK, Metadata);
        await Source().GetPublicationAsync(ImportBase.General, Token);
    }

    [Fact]
    public async Task Limite_de_tentativas_e_finito()
    {
        for (var index = 0; index < 10; index++)
        {
            _handler.Reply(HttpStatusCode.TooManyRequests, "", "1");
        }

        await Assert.ThrowsAsync<SourceRateLimitException>(() => Source().GetPublicationAsync(ImportBase.General, Token));
        Assert.Equal(4, _handler.Requests.Count);
    }

    [Fact]
    public async Task Indisponibilidade_e_queda_de_rede_repetem_uma_vez()
    {
        _handler.Reply(HttpStatusCode.ServiceUnavailable, "");
        _handler.Reply(HttpStatusCode.OK, Metadata);
        await Source().GetPublicationAsync(ImportBase.General, Token);
        _handler.Fail(new HttpRequestException("queda"));
        _handler.Fail(new HttpRequestException("queda"));
        await Assert.ThrowsAsync<SourceUnavailableException>(() => Source().GetPublicationAsync(ImportBase.General, Token));
        Assert.Equal(4, _handler.Requests.Count);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(302)]
    [InlineData(404)]
    public async Task Recusa_definitiva_nao_e_repetida(int status)
    {
        _handler.Reply((HttpStatusCode)status, "{}");
        await Assert.ThrowsAsync<ImportContractException>(() => Source().GetPublicationAsync(ImportBase.General, Token));
        Assert.Single(_handler.Requests);
    }

    [Theory]
    [InlineData("<html>")]
    [InlineData("[]")]
    [InlineData("""{"data":{"list":[]},"data":{"list":[]}}""")]
    [InlineData("""{"data":{}}""")]
    [InlineData("""{"data":{"list":null}}""")]
    public async Task Resposta_ambigua_nunca_vira_lista_vazia(string payload)
    {
        _handler.Reply(HttpStatusCode.OK, payload);
        await Assert.ThrowsAsync<ImportContractException>(() => Source().FetchAsync(ImportBase.General, ["01012100"], Year, Token));
    }

    [Theory]
    [InlineData("\"metricCIF\":\"12.55\"", "\"metricCIF\":\"12.56\"")]
    [InlineData("\"metricKG\":\"7\"", "\"metricKG\":\"7.5\"")]
    [InlineData("\"metricKG\":\"7\"", "\"metricKG\":null")]
    [InlineData("\"monthNumber\":\"09\"", "\"monthNumber\":\"10\"")]
    [InlineData("\"coNcm\":\"01012100\"", "\"coNcm\":\"29161220\"")]
    [InlineData("\"state\":\"São Paulo\"", "\"state\":\"Marte\"")]
    [InlineData("\"country\":\"China\"", "\"country\":\" \"")]
    public async Task Registro_fora_do_contrato_recusa_a_resposta_inteira(string original, string changed)
    {
        _handler.Reply(HttpStatusCode.OK, Response(Row(), Row().Replace("China", "Índia", StringComparison.Ordinal).Replace(original.Replace("China", "Índia", StringComparison.Ordinal), changed, StringComparison.Ordinal)));
        var error = await Assert.ThrowsAsync<ImportContractException>(() => Source().FetchAsync(ImportBase.General, ["01012100"], Year, Token));
        Assert.Contains("Registro 2", error.Message);
    }

    [Fact]
    public async Task Resposta_acima_do_limite_e_recusada()
    {
        _handler.Reply(HttpStatusCode.OK, Metadata);
        await Assert.ThrowsAsync<ImportContractException>(() => Source(Options with { MaximumBytes = 20 }).GetPublicationAsync(ImportBase.General, Token));
    }

    [Fact]
    public async Task Cancelamento_durante_a_pausa_encerra_a_espera()
    {
        using var cancel = new CancellationTokenSource();
        _time.OnDelay = cancel.Cancel;
        _handler.Reply(HttpStatusCode.TooManyRequests, "", "20");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Source().GetPublicationAsync(ImportBase.General, cancel.Token));
        Assert.Single(_handler.Requests);
    }

    private ComexApiSource Source(ComexApiOptions? options = null) =>
        new(_handler, Path.Combine(_folder, "pausa.json"), options ?? Options, _time, () => 0);

    private static string Response(params string[] rows) => $$$"""{"data":{"list":[{{{string.Join(',', rows)}}}]},"success":true}""";

    private static string Row() =>
        """{"coNcm":"01012100","ncm":"Cavalos","year":"2026","monthNumber":"09","state":"São Paulo","urf":"SANTOS","country":"China","metricFOB":"10.50","metricFreight":"2","metricInsurance":"0.05","metricCIF":"12.55","metricKG":"7"}""";

    /// <summary>Esperas terminam na hora e avançam o relógio pelo valor pedido.</summary>
    private sealed class InstantTime : TimeProvider
    {
        public static readonly TimeSpan NeverFires = TimeSpan.FromHours(9);

        public DateTimeOffset Now { get; set; } = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        public List<TimeSpan> Delays { get; } = [];
        public Action? OnDelay { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime == NeverFires)
            {
                return new Inert();
            }

            Delays.Add(dueTime);
            if (OnDelay is { } action)
            {
                ThreadPool.QueueUserWorkItem(_ => action());
            }
            else
            {
                Now += dueTime;
                ThreadPool.QueueUserWorkItem(_ => callback(state));
            }

            return new Inert();
        }

        private sealed class Inert : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _replies = new();

        public List<string> Requests { get; } = [];
        public List<string> Bodies { get; } = [];

        public void Reply(HttpStatusCode status, string body, string? retryAfter = null, Action<HttpResponseMessage>? configure = null) => _replies.Enqueue(() =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            if (retryAfter is not null)
            {
                response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
            }

            configure?.Invoke(response);
            return response;
        });

        public void Fail(Exception exception) => _replies.Enqueue(() => throw exception);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add($"{request.Method} {request.RequestUri}");
            Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
            return _replies.Dequeue()();
        }
    }
}
