using System.Net;
using System.Text.Json;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Tools;

namespace LIARTE.Modules.Imports.Tests;

/// <summary>O roteiro de homologação do Comex Stat, ensaiado sem rede.</summary>
public sealed class HomologationTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "liarte-vnext-testes", Guid.NewGuid().ToString("N"));
    private readonly ManualTime _time = new(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task Ensaio_usa_poucos_pedidos_guarda_as_respostas_e_confere_o_resultado()
    {
        using var rows = ParityFixture.Load("paridade/linhas.json");
        Assert.True(await RunAsync(new SimulatedComexHandler(rows.RootElement), new Month(2025, 11)));
        using var report = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(_folder, Homologation.ResultName), Token));
        var requests = report.RootElement.GetProperty("pedidos").GetInt32();
        Assert.InRange(requests, 6, 8);
        Assert.True(report.RootElement.GetProperty("simulado").GetBoolean());
        Assert.Equal(requests, Directory.GetFiles(Path.Combine(_folder, "respostas"), "*.json").Length);
        Assert.Equal(requests, (await File.ReadAllLinesAsync(Path.Combine(_folder, "respostas", "pedidos.jsonl"), Token)).Length);
    }

    [Fact]
    public async Task Pausa_longa_da_fonte_encerra_sem_insistir()
    {
        var handler = new RefusingHandler();
        await Assert.ThrowsAsync<SourceRateLimitException>(() => RunAsync(handler, new Month(2026, 1)));
        Assert.Equal(1, handler.Requests);
        await Assert.ThrowsAsync<SourceRateLimitException>(() => RunAsync(handler, new Month(2026, 1)));
        Assert.Equal(1, handler.Requests);
    }

    [Fact]
    public async Task Carga_longa_e_pasta_alheia_sao_recusadas_antes_de_qualquer_pedido()
    {
        var handler = new RefusingHandler();
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(handler, new Month(2020, 1)));
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(Path.Combine(_folder, "outro.txt"), "", Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(handler, new Month(2026, 1)));
        Assert.Equal(0, handler.Requests);
    }

    private Task<bool> RunAsync(HttpMessageHandler handler, Month start) =>
        Homologation.RunAsync(_folder, "29161220", start, handler, true, TextWriter.Null, Token, _time);

    private sealed class RefusingHandler : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("") };
            response.Headers.Add("Retry-After", "3600");
            return Task.FromResult(response);
        }
    }
}
