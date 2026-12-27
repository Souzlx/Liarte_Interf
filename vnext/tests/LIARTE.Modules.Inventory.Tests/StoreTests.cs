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

    private string Save(string name, byte[] content)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, content);
        return path;
    }
}
