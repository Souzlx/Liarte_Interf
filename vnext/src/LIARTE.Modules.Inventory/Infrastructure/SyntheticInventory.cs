using System.Security.Cryptography;
using System.Text;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.Infrastructure;

/// <summary>Massa sintética do perfil de demonstração. Produtos, locais e valores são inventados.</summary>
public static class SyntheticInventory
{
    private static readonly (string Name, string Group, string Kind, string Unit)[] Catalog =
    [
        ("Acetona", "Solventes", "Revenda", "KG"), ("Acetato de etila", "Solventes", "Revenda", "KG"), ("Álcool isopropílico", "Solventes", "Revenda", "KG"),
        ("Metil etil cetona", "Solventes", "Revenda", "KG"), ("Xileno", "Solventes", "Revenda", "KG"), ("Acrilato de butila", "Monômeros", "Revenda", "KG"),
        ("Acrilato de etila", "Monômeros", "Revenda", "KG"), ("Metacrilato de metila", "Monômeros", "Revenda", "KG"), ("Estireno", "Monômeros", "Revenda", "KG"),
        ("Dióxido de titânio", "Pigmentos", "Revenda", "KG"), ("Negro de fumo", "Pigmentos", "Revenda", "KG"), ("Óxido de ferro", "Pigmentos", "Matéria-prima", "KG"),
        ("Silicone líquido", "Aditivos", "Revenda", "KG"), ("Sílica pirogênica", "Aditivos", "Revenda", "KG"), ("Dispersante", "Aditivos", "Matéria-prima", "KG"),
        ("Antiespumante", "Aditivos", "Matéria-prima", "KG"), ("Resina epóxi", "Resinas", "Revenda", "KG"), ("Resina alquídica", "Resinas", "Revenda", "KG"),
        ("Resina acrílica", "Resinas", "Revenda", "KG"), ("Endurecedor", "Resinas", "Matéria-prima", "KG"), ("Tambor de aço", "Embalagens", "Embalagem", "UN"),
        ("Bombona plástica", "Embalagens", "Embalagem", "UN"), ("Contentor IBC", "Embalagens", "Embalagem", "UN"), ("Rótulo de segurança", "Embalagens", "Embalagem", "UN"),
    ];

    public static InventoryData Create(DateOnly asOf)
    {
        var random = new Random(20261226);
        var products = Catalog.Select((item, index) => new Product($"SIM-{index + 1:000}", item.Name, item.Group, item.Kind, item.Unit)).ToArray();
        Place[] branches = [new("01", "Filial A"), new("02", "Filial B")];
        Place[] warehouses = [new("10", "Armazém central"), new("20", "Armazém externo")];
        var last = new Month(asOf.Year, asOf.Month);
        List<Balance> balances = [];
        List<Closing> closings = [];
        List<Sale> sales = [];
        foreach (var product in products)
        {
            foreach (var branch in branches)
            {
                if (random.Next(5) == 0)
                {
                    continue;
                }

                // Uma parte dos produtos parou de vender ou nunca vendeu, para que os alertas tenham o que mostrar.
                var pause = random.Next(8) switch { 0 => 100 + random.Next(200), 1 => 35 + random.Next(50), 2 when random.Next(2) == 0 => 10_000, _ => random.Next(12) };
                var daily = (1 + random.Next(60)) * (product.Unit == "UN" ? 1 : 12);
                var unitCost = product.Unit == "UN" ? 1_500 + random.Next(20_000) : 450 + random.Next(2_600);
                for (var day = asOf.AddDays(-540); day <= asOf.AddDays(-pause); day = day.AddDays(1 + random.Next(6)))
                {
                    var quantity = daily * (1 + random.Next(6));
                    sales.Add(new Sale(product.Code, branch.Code, product.Unit, day, quantity * InventoryData.Scale, (long)quantity * unitCost, true));
                }

                foreach (var warehouse in warehouses.Take(1 + random.Next(2)))
                {
                    var current = daily * (5 + random.Next(110));
                    for (var back = 23; back >= 0; back--)
                    {
                        var quantity = back == 0 ? current : (int)(current * (long)(60 + random.Next(80)) / 100);
                        var sold = daily * 80L;
                        closings.Add(new Closing(
                            product.Code, branch.Code, warehouse.Code, product.Unit, last.Add(-back), quantity * InventoryData.Scale, (long)quantity * unitCost,
                            ExactRatio.Create(sold * 100 / Math.Max(1, quantity), 100), ExactRatio.Create(quantity * 30L, sold)));
                    }

                    balances.Add(new Balance(product.Code, branch.Code, warehouse.Code, product.Unit, current * InventoryData.Scale, (long)current * unitCost));
                }
            }
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{InventoryData.SyntheticPrefix}{asOf:yyyy-MM-dd}")));
        return new InventoryData(asOf, InventoryData.SyntheticPrefix + "estoque", hash, products, balances, closings, sales, branches, warehouses, ["Dados sintéticos para demonstração."]);
    }
}
