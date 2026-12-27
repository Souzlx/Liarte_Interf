using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using LIARTE.Modules.Inventory.Domain;
using LIARTE.Modules.Inventory.Infrastructure;

namespace LIARTE.Modules.Inventory.Tests;

/// <summary>Bases mínimas escritas à mão, para casos em que o resultado certo é óbvio.</summary>
internal static class Bases
{
    public static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    public static JsonObject Json(string asOf = "2026-09-30") => JsonNode.Parse($$"""
        {"format":"liarte.inventory/1","as_of":"{{asOf}}","source_name":"sintetica-teste","source_hash":"{{new string('a', 64)}}",
         "products":[["P1","Produto um","G","T","KG"],["P2","Produto dois","G","T","KG"]],
         "balances":[["P1","01","10","KG",10000000,1000]],"closings":[],"sales":[],
         "branches":[["01","Filial"]],"warehouses":[["10","Armazém"]],"notes":[]}
        """)!.AsObject();

    public static byte[] Pack(string text)
    {
        var result = new MemoryStream();
        using (var stream = new GZipStream(result, CompressionLevel.Fastest))
        {
            stream.Write(Encoding.UTF8.GetBytes(text));
        }

        return result.ToArray();
    }

    public static InventoryData Read(JsonObject json) => InventoryReader.Read(Pack(json.ToJsonString()), CancellationToken.None);

    public static InventoryData With(string balances, string closings = "[]", string sales = "[]", string asOf = "2026-09-30")
    {
        var json = Json(asOf);
        (json["balances"], json["closings"], json["sales"]) = (JsonNode.Parse(balances), JsonNode.Parse(closings), JsonNode.Parse(sales));
        return Read(json);
    }

    public static StockHistory History(InventoryData data, Func<StockSelection, StockSelection>? change = null) =>
        new(data, Analyze(data, change: change), data.Coverage, CancellationToken.None);

    public static StockAnalysis Analyze(InventoryData data, string start = "2026-01", string end = "2026-09", Func<StockSelection, StockSelection>? change = null)
    {
        var selection = new StockSelection(new MonthRange(Month.Parse(start), Month.Parse(end)));
        return InventoryAnalyzer.Analyze(data, change?.Invoke(selection) ?? selection, CancellationToken.None);
    }
}
