using System.Text.Json;
using System.Text.Json.Nodes;
using LIARTE.Modules.Inventory.Domain;
using LIARTE.Modules.Inventory.Infrastructure;

namespace LIARTE.Modules.Inventory.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "liarte-estoque-testes", Guid.NewGuid().ToString("N"));

    public StoreTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    public static TheoryData<string, string> Invalid => new()
    {
        { "produto sem cadastro", """{"balances":[["XX","01","10","KG",1,1]]}""" },
        { "produto repetido", """{"products":[["P1","a","G","T","KG"],["P1","b","G","T","KG"]]}""" },
        { "saldo repetido", """{"balances":[["P1","01","10","KG",1,1],["P1","01","10","KG",2,2]]}""" },
        { "sem saldos", """{"balances":[]}""" },
        { "quantidade fracionada", """{"balances":[["P1","01","10","KG",1.5,1]]}""" },
        { "quantidade em texto", """{"balances":[["P1","01","10","KG","1",1]]}""" },
        { "quantidade fora da capacidade", """{"balances":[["P1","01","10","KG",9223372036854775808,1]]}""" },
        { "registro incompleto", """{"balances":[["P1","01","10","KG",1]]}""" },
        { "texto vazio", """{"balances":[["P1"," ","10","KG",1,1]]}""" },
        { "caractere de controle", """{"balances":[["P1","\u0001","10","KG",1,1]]}""" },
        { "fechamento futuro", """{"closings":[["P1","01","10","KG","2026-10",1,1,null,null]]}""" },
        { "mês inexistente", """{"closings":[["P1","01","10","KG","2026-13",1,1,null,null]]}""" },
        { "giro em texto", """{"closings":[["P1","01","10","KG","2026-08",1,1,"2",null]]}""" },
        { "giro fora do limite", """{"closings":[["P1","01","10","KG","2026-08",1,1,1e25,null]]}""" },
        { "venda futura", """{"sales":[["P1","01","KG","2026-10-01",1,1]]}""" },
        { "venda repetida", """{"sales":[["P1","01","KG","2026-09-01",1,1],["P1","01","KG","2026-09-01",1,1]]}""" },
        { "sinal inválido", """{"sales":[["P1","01","KG","2026-09-01",1,1,1]]}""" },
        { "filial repetida", """{"branches":[["01","a"],["01","b"]]}""" },
        { "identificação inválida", """{"source_hash":"abc"}""" },
        { "outro formato", """{"format":"liarte.inventory/2"}""" },
        { "campo desconhecido", """{"extra":1}""" },
        { "nota inválida", """{"notes":[1]}""" },
        { "data antiga demais", """{"as_of":"1997-02-01"}""" },
        { "data inválida", """{"as_of":"2026-02-30"}""" },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public async Task Base_invalida_e_recusada_e_a_anterior_permanece(string reason, string change)
    {
        var store = new InventoryFileStore(_folder);
        await store.ImportAsync(Save("boa.liarte", Bases.Pack(Bases.Json().ToJsonString())), CancellationToken.None);
        var json = Bases.Json();
        foreach (var (name, value) in JsonNode.Parse(change)!.AsObject().ToArray())
        {
            json[name] = value?.DeepClone();
        }

        var error = await Assert.ThrowsAsync<InventoryException>(() => store.ImportAsync(Save("ruim.liarte", Bases.Pack(json.ToJsonString())), CancellationToken.None));
        Assert.True(error.Message.Length > 0, reason);
        Assert.Equal("sintetica-teste", (await store.LoadAsync(CancellationToken.None))!.SourceName);
    }

    [Fact]
    public async Task Arquivos_que_nao_sao_base_sao_recusados()
    {
        var store = new InventoryFileStore(_folder);
        var good = Bases.Pack(Bases.Json().ToJsonString());
        Assert.Contains("Power BI", (await Refuse("modelo.pbix", "PK\u0003\u0004resto"u8.ToArray())).Message, StringComparison.Ordinal);
        await Refuse("vazio.liarte", []);
        await Refuse("texto.liarte", "nada"u8.ToArray());
        await Refuse("cortado.liarte", good[..(good.Length / 2)]);
        await Refuse("lista.liarte", Bases.Pack("[]"));
        await Refuse("repetido.liarte", Bases.Pack("""{"format":"liarte.inventory/1","format":"liarte.inventory/1"}"""));
        await Assert.ThrowsAsync<InventoryException>(() => store.ImportAsync(Path.Combine(_folder, "nao-existe.liarte"), CancellationToken.None));
        Assert.Null(await store.LoadAsync(CancellationToken.None));

        Task<InventoryException> Refuse(string name, byte[] content) => Assert.ThrowsAsync<InventoryException>(() => store.ImportAsync(Save(name, content), CancellationToken.None));
    }

    [Fact]
    public async Task Original_nunca_muda_e_a_copia_e_identica()
    {
        var content = Bases.Pack(Bases.Json().ToJsonString());
        var path = Save("origem.liarte", content);
        File.SetAttributes(path, FileAttributes.ReadOnly);
        await new InventoryFileStore(Path.Combine(_folder, "perfil")).ImportAsync(path, CancellationToken.None);
        Assert.Equal(content, File.ReadAllBytes(path));
        Assert.Equal(content, File.ReadAllBytes(Path.Combine(_folder, "perfil", "estoque.liarte")));
        File.SetAttributes(path, FileAttributes.Normal);
    }

    [Fact]
    public async Task Demonstracao_e_trabalho_nao_se_misturam()
    {
        var synthetic = Save("sintetica.liarte", Bases.Pack(Bases.Json().ToJsonString()));
        var json = Bases.Json();
        json["source_name"] = "outra-origem";
        var other = Save("outra.liarte", Bases.Pack(json.ToJsonString()));
        await Assert.ThrowsAsync<InventoryException>(() => new InventoryFileStore(_folder, simulated: false).ImportAsync(synthetic, CancellationToken.None));
        await Assert.ThrowsAsync<InventoryException>(() => new InventoryFileStore(_folder, simulated: true).ImportAsync(other, CancellationToken.None));
        Assert.NotNull(await new InventoryFileStore(_folder, simulated: false).ImportAsync(other, CancellationToken.None));
    }

    [Fact]
    public async Task Copia_danificada_e_informada_e_nao_apagada()
    {
        var path = Save("estoque.liarte", [1, 2, 3]);
        await Assert.ThrowsAsync<InventoryException>(() => new InventoryFileStore(_folder, initial: () => SyntheticInventory.Create(new DateOnly(2026, 9, 30))).LoadAsync(CancellationToken.None));
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task Base_trocada_pode_voltar_e_nenhuma_se_perde()
    {
        var time = new Clock();
        var store = new InventoryFileStore(_folder, time: time);
        Assert.Empty(await store.CopiesAsync(CancellationToken.None));
        await store.ImportAsync(Base("2026-07-31"), CancellationToken.None);
        await store.ImportAsync(Base("2026-07-31"), CancellationToken.None);
        Assert.Empty(await store.CopiesAsync(CancellationToken.None)); // Abrir o mesmo arquivo de novo não cria cópia.

        await store.ImportAsync(Base("2026-08-31"), CancellationToken.None);
        await store.ImportAsync(Base("2026-09-30"), CancellationToken.None);
        var copies = await store.CopiesAsync(CancellationToken.None);
        Assert.Equal(["2026-08-31", "2026-07-31"], Dates(copies));

        Assert.Equal(new DateOnly(2026, 7, 31), (await store.RestoreAsync(copies[1], CancellationToken.None)).AsOf);
        Assert.Equal(new DateOnly(2026, 7, 31), (await store.LoadAsync(CancellationToken.None))!.AsOf);
        Assert.Equal(["2026-09-30", "2026-08-31"], Dates(await store.CopiesAsync(CancellationToken.None)));

        // Ir e voltar não multiplica as cópias.
        await store.RestoreAsync((await store.CopiesAsync(CancellationToken.None))[0], CancellationToken.None);
        await store.RestoreAsync((await store.CopiesAsync(CancellationToken.None))[0], CancellationToken.None);
        Assert.Equal(["2026-09-30", "2026-08-31"], Dates(await store.CopiesAsync(CancellationToken.None)));
    }

    [Fact]
    public async Task Copia_alterada_removida_ou_inventada_nao_troca_a_base()
    {
        var store = new InventoryFileStore(_folder, time: new Clock());
        await store.ImportAsync(Base("2026-08-31"), CancellationToken.None);
        await store.ImportAsync(Base("2026-09-30"), CancellationToken.None);
        var copy = Assert.Single(await store.CopiesAsync(CancellationToken.None));
        var path = Path.Combine(_folder, "estoque-anteriores", copy.Id);
        File.WriteAllBytes(path, File.ReadAllBytes(Base("2026-06-30")));
        await Assert.ThrowsAsync<InventoryException>(() => store.RestoreAsync(copy, CancellationToken.None));
        File.Delete(path);
        await Assert.ThrowsAsync<InventoryException>(() => store.RestoreAsync(copy, CancellationToken.None));
        await Assert.ThrowsAsync<InventoryException>(() => store.RestoreAsync(copy with { Id = Path.Combine("..", "base-2026-08-31.liarte") }, CancellationToken.None));
        Assert.Equal(new DateOnly(2026, 9, 30), (await store.LoadAsync(CancellationToken.None))!.AsOf);
    }

    [Fact]
    public async Task So_as_dez_mais_recentes_ficam_e_arquivos_alheios_nao_sao_tocados()
    {
        var store = new InventoryFileStore(_folder, time: new Clock());
        await store.ImportAsync(Base("2025-01-31"), CancellationToken.None);
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "estoque-anteriores")).FullName;
        File.WriteAllText(Path.Combine(folder, "anotacoes.liarte"), "do usuário");
        for (var month = 1; month <= 12; month++)
        {
            await store.ImportAsync(Base($"2026-{month:00}-15"), CancellationToken.None);
        }

        var copies = await store.CopiesAsync(CancellationToken.None);
        Assert.Equal(InventoryFileStore.MaximumCopies, copies.Count);
        Assert.Equal("2026-11-15", Dates(copies)[0]);
        Assert.True(File.Exists(Path.Combine(folder, "anotacoes.liarte")));
    }

    [Fact]
    public async Task Base_atual_ilegivel_e_guardada_antes_da_troca()
    {
        Save("estoque.liarte", [1, 2, 3]);
        var store = new InventoryFileStore(_folder);
        await store.ImportAsync(Base("2026-09-30"), CancellationToken.None);
        Assert.Empty(await store.CopiesAsync(CancellationToken.None));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Assert.Single(Directory.GetFiles(Path.Combine(_folder, "estoque-anteriores"), "ilegivel_*"))));
    }

    [Fact]
    public async Task Sem_poder_guardar_a_atual_a_troca_nao_acontece()
    {
        var store = new InventoryFileStore(_folder, time: new Clock());
        await store.ImportAsync(Base("2026-08-31"), CancellationToken.None);
        Save("estoque-anteriores", [0]); // Um arquivo no lugar da pasta impede a cópia.
        await Assert.ThrowsAsync<InventoryException>(() => store.ImportAsync(Base("2026-09-30"), CancellationToken.None));
        Assert.Equal(new DateOnly(2026, 8, 31), (await store.LoadAsync(CancellationToken.None))!.AsOf);
    }

    [Theory]
    [InlineData("0.1", 1, 10)]
    [InlineData("-2.50", -5, 2)]
    [InlineData("1.5e-3", 3, 2000)]
    [InlineData("2E3", 2000, 1)]
    [InlineData("-0.0", 0, 1)]
    public void Indicadores_preservam_o_decimal_escrito(string text, int numerator, int denominator)
    {
        using var document = JsonDocument.Parse(text);
        Assert.Equal(ExactRatio.Create(numerator, denominator), InventoryReader.Ratio(document.RootElement));
    }

    [Fact]
    public void Limites_dos_alertas_sobrevivem_e_um_arquivo_ruim_volta_ao_padrao()
    {
        var store = new AlertPolicyStore(_folder);
        Assert.Equal(AlertPolicy.Default, store.Load());
        store.Save(new AlertPolicy(45, 15));
        Assert.Equal(new AlertPolicy(45, 15), store.Load());
        foreach (var text in new[] { "", "{}", "[]", """{"staleDays":0,"coverageDays":1}""", """{"staleDays":"a","coverageDays":1}""" })
        {
            File.WriteAllText(Path.Combine(_folder, "estoque-alertas.json"), text);
            Assert.Equal(AlertPolicy.Default, store.Load());
        }
    }

    [Fact]
    public void Massa_de_demonstracao_e_sintetica_repetivel_e_tem_o_que_mostrar()
    {
        var data = SyntheticInventory.Create(new DateOnly(2026, 9, 30));
        Assert.True(data.IsSimulated);
        Assert.Equal(data.Balances, SyntheticInventory.Create(new DateOnly(2026, 9, 30)).Balances);
        var alerts = StockAlerts.Evaluate(InventoryAnalyzer.Analyze(data, StockSelection.Default(data), CancellationToken.None), AlertPolicy.Default);
        Assert.NotEmpty(alerts.Stale);
        Assert.NotEmpty(alerts.LowCoverage);
        Assert.NotEmpty(alerts.NoSale);
    }

    private string Base(string asOf) => Save($"base-{asOf}.liarte", Bases.Pack(Bases.Json(asOf).ToJsonString()));

    private static string[] Dates(IEnumerable<Application.InventoryCopy> copies) => [.. copies.Select(copy => copy.AsOf.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))];

    /// <summary>Cada leitura avança um minuto, para que a ordem das trocas não dependa da velocidade do computador.</summary>
    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now = _now.AddMinutes(1);
    }

    private string Save(string name, byte[] content)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, content);
        return path;
    }
}
