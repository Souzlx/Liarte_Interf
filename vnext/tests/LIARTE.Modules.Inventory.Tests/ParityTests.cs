using System.Text.Json;
using LIARTE.Modules.Inventory.Domain;
using LIARTE.Modules.Inventory.Infrastructure;
using LIARTE.Tools;

namespace LIARTE.Modules.Inventory.Tests;

public sealed class ParityTests
{
    [Fact]
    public void Analise_e_alertas_coincidem_com_o_python()
    {
        using var expected = Expected();
        var (compared, differences) = InventoryParity.Compare(Data(), expected.RootElement);
        Assert.Empty(differences);
        Assert.True(compared > 25_000, $"Só {compared} valores comparados.");
    }

    /// <summary>Um comparador que nunca acusa diferença não prova nada.</summary>
    [Fact]
    public void Comparador_acusa_um_unico_centavo()
    {
        using var expected = Expected();
        var data = Data();
        var changed = data with { Balances = [data.Balances[0] with { Cost = data.Balances[0].Cost + 1 }, .. data.Balances.Skip(1)] };
        Assert.NotEmpty(InventoryParity.Compare(changed, expected.RootElement).Differences);
    }

    private static JsonDocument Expected() => JsonDocument.Parse(File.ReadAllBytes(Bases.Fixture("esperado-estoque.json")));

    private static InventoryData Data() => InventoryReader.Read(File.ReadAllBytes(Bases.Fixture("sintetica-estoque.json.gz")), CancellationToken.None);
}
