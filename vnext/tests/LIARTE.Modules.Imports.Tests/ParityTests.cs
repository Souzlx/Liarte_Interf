using System.Numerics;
using System.Text.Json;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using LIARTE.Modules.Imports.UI.ViewModels;

namespace LIARTE.Modules.Imports.Tests;

/// <summary>
/// Compara o caminho completo do C# (contrato, SQLite, consulta) com resultados produzidos pelo
/// código Python original sobre as mesmas linhas. Veja tools/parity/referencia_python.py.
/// </summary>
public sealed class ParityFixture : IAsyncLifetime
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "liarte-vnext-testes", Guid.NewGuid().ToString("N"));

    public JsonDocument Expected { get; } = Load("paridade/esperado-python.json");
    public SqliteImportReader Reader { get; private set; } = null!;

    public static JsonDocument Load(string name) => JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", name)));

    public async ValueTask InitializeAsync()
    {
        using var rows = Load("paridade/linhas.json");
        var root = rows.RootElement;
        var catalog = new ImportCatalog(root.GetProperty("codes").EnumerateArray().Select(code => code.GetString()!), "fixture");
        var store = new SqliteImportStore(Path.Combine(_folder, "base.sqlite3"), catalog);
        var options = SyncOptions.Default with { FirstMonth = Month.Parse(root.GetProperty("start").GetString()!) };
        var outcome = await new ImportSynchronizer(store, new DocumentSource(root), options).SynchronizeAsync(true, false, null, CancellationToken.None);
        Assert.Equal(SyncOutcome.Updated, outcome);
        Reader = new SqliteImportReader(store.DatabasePath, catalog);
    }

    public ValueTask DisposeAsync()
    {
        Expected.Dispose();
        Directory.Delete(_folder, recursive: true);
        return ValueTask.CompletedTask;
    }
}

public sealed class ParityTests(ParityFixture fixture) : IClassFixture<ParityFixture>
{
    private static readonly SortColumn[] MunicipalColumns =
    [
        SortColumn.Period, SortColumn.Place, SortColumn.State, SortColumn.Code, SortColumn.Product, SortColumn.Country,
        SortColumn.Fob, SortColumn.Weight, SortColumn.UnitPrice,
    ];

    public static TheoryData<string> Cases()
    {
        using var document = ParityFixture.Load("paridade/esperado-python.json");
        return [.. document.RootElement.GetProperty("cases").EnumerateArray().Select(item => item.GetProperty("name").GetString()!)];
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Resultado_igual_ao_da_referencia_Python(string name)
    {
        var expected = fixture.Expected.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("name").GetString() == name);
        var selection = ReadSelection(expected.GetProperty("selection"));
        var result = await fixture.Reader.QueryAsync(selection, null, TestContext.Current.CancellationToken);

        Assert.Equal(Normalize(expected, "selection", "name", "charts"), Normalize(JsonSerializer.SerializeToElement(Describe(result))));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Series_do_grafico_iguais_as_copiadas_no_Python(string name)
    {
        var expected = fixture.Expected.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("name").GetString() == name);
        var view = new ResultPresentation(await fixture.Reader.QueryAsync(ReadSelection(expected.GetProperty("selection")), null, TestContext.Current.CancellationToken));
        var metrics = new Dictionary<string, ChartMetric>
        {
            ["value"] = ChartMetric.Value,
            ["price"] = ChartMetric.Price,
            ["weight"] = ChartMetric.Weight,
            ["fob"] = ChartMetric.FobPrice,
            ["freight"] = ChartMetric.FreightPrice,
            ["valueChange"] = ChartMetric.Change,
        };
        var series = expected.GetProperty("charts").EnumerateObject().ToArray();
        Assert.Equal(series.Select(item => metrics[item.Name]).Order(), view.Metrics.Select(option => option.Metric).Order());
        foreach (var item in series)
        {
            var metric = metrics[item.Name];
            Assert.Equal(item.Value.GetProperty("rows").EnumerateArray().Select(row => row.GetString()), view.Table(metric).Split('\n').Skip(1));
            var summary = view.Summary(metric);
            Assert.Equal(item.Value.GetProperty("reference").GetBoolean(), summary.Reference.Length > 0);
            Assert.StartsWith(item.Value.GetProperty("coverage").GetString()!.Replace("/", " de ", StringComparison.Ordinal), summary.Context);
            if (metric != ChartMetric.Change && item.Value.GetProperty("change").GetString() is { } change && change != "—")
            {
                Assert.Contains($" · {change} em relação", summary.Latest.Replace(" %", "%", StringComparison.Ordinal));
            }
        }
    }

    [Theory]
    [InlineData(ImportBase.General, "general")]
    [InlineData(ImportBase.Municipal, "municipal")]
    public async Task Opcoes_de_filtro_iguais_as_da_referencia(ImportBase importBase, string kind)
    {
        var expected = fixture.Expected.RootElement.GetProperty("options").GetProperty(kind);
        var options = await fixture.Reader.GetOptionsAsync(new MonthRange(new Month(2025, 11), new Month(2026, 9)), importBase, TestContext.Current.CancellationToken);
        string[] Values(string property) => [.. expected.GetProperty(property).EnumerateArray().Select(value => value.GetString()!).Order(StringComparer.Ordinal)];
        var general = importBase == ImportBase.General;
        Assert.Equal(Values("countries"), options.Countries.Order(StringComparer.Ordinal));
        Assert.Equal(Values("states"), options.States.Order(StringComparer.Ordinal));
        Assert.Equal(Values(general ? "ports" : "cities"), options.Places.Order(StringComparer.Ordinal));
        Assert.Equal(
            expected.GetProperty(general ? "products" : "headings").EnumerateArray().Select(pair => (pair[0].GetString()!, pair[1].GetString()!)),
            options.Codes.Select(option => (option.Code, option.Description)));
    }

    /// <summary>Recorte real e público já versionado pelo LIARTE; os valores são os da interface aprovada.</summary>
    [Fact]
    public async Task Fixture_publica_do_legado_reproduz_os_totais_conhecidos()
    {
        using var document = ParityFixture.Load("legado/comex_2026-09.json");
        var rows = document.RootElement.GetProperty("general").GetRawText();
        using var response = JsonDocument.Parse($$$"""{"data":{"list":{{{rows}}}}}""");
        var september = new MonthRange(new Month(2026, 9), new Month(2026, 9));
        var facts = ComexApiSource.ReadFacts(response.RootElement, ImportBase.General, ["29161220"], september, CancellationToken.None);
        Assert.Equal(18, facts.Count);
        Assert.Equal(new BigInteger(2_340_152_00), facts.Aggregate(BigInteger.Zero, (sum, fact) => sum + fact.FobCents + fact.FreightCents!.Value + fact.InsuranceCents!.Value));
        Assert.Equal(1_420_804, facts.Sum(fact => fact.Kg));
        Assert.Equal(6, facts.Select(fact => fact.Country).Distinct().Count());
        await Task.CompletedTask;
    }

    private static Selection ReadSelection(JsonElement json)
    {
        string[] Values(string name) => [.. json.GetProperty(name).EnumerateArray().Select(value => value.GetString()!)];
        var municipal = json.GetProperty("municipal").GetBoolean();
        var sort = json.GetProperty("sort").GetInt32();
        return new Selection
        {
            Period = new MonthRange(Month.Parse(json.GetProperty("start").GetString()!), Month.Parse(json.GetProperty("end").GetString()!)),
            Base = municipal ? ImportBase.Municipal : ImportBase.General,
            Codes = Values("codes"),
            Countries = Values("countries"),
            States = Values("states"),
            Places = Values("places"),
            Search = json.GetProperty("search").GetString()!,
            Sort = municipal ? MunicipalColumns[sort] : (SortColumn)sort,
            Descending = json.GetProperty("descending").GetBoolean(),
            Page = json.GetProperty("page").GetInt32(),
            PageSize = json.GetProperty("page_size").GetInt32(),
        };
    }

    private static object? Describe(Aggregate? item) => item is null ? null : new
    {
        fob = item.FobCents.ToString(),
        freight = item.FreightCents?.ToString(),
        insurance = item.InsuranceCents?.ToString(),
        kg = item.Kg.ToString(),
        records = item.Records,
        unweighed = item.UnweighedCents.ToString(),
        value = item.ValueCents.ToString(),
        unit_price = Ratio(item.UnitPrice, 6),
        fob_per_kg = Ratio(item.FobPerKg, 6),
        freight_per_kg = Ratio(item.FreightPerKg, 6),
        freight_share = Ratio(item.FreightShare, 6),
    };

    private static string? Ratio(ExactRatio? value, int places) => value is null ? null : ExactNumbers.Format(value, places);

    private static object Describe(ImportQueryResult result)
    {
        var (analysis, records) = (result.Analysis, result.Records);
        return new
        {
            totals = new
            {
                records = analysis.Total.Records,
                fob = analysis.Total.FobCents.ToString(),
                value = analysis.Total.ValueCents.ToString(),
                kg = analysis.Total.Kg.ToString(),
                codes = analysis.Codes.Count,
                countries = analysis.Origins.Count,
                money = ExactNumbers.Money(analysis.Total.ValueCents),
                price = Ratio(analysis.Total.UnitPrice, 3),
            },
            monthly = analysis.Months.Select(month => new[] { month.Month.ToString(), month.Total.ValueCents.ToString() }),
            table_count = records.Total,
            page = records.Page,
            pages = records.Pages,
            months = analysis.Months.Select(month => new
            {
                month = month.Month.ToString(),
                total = Describe(month.Total),
                rolling = Describe(month.Rolling),
                rolling_valid = month.RollingPriceValid,
            }),
            origins = analysis.Origins.Select(origin => new
            {
                country = origin.Country,
                total = Describe(origin.Total),
                latest = Describe(origin.Latest),
                previous = Describe(origin.Previous),
                priced_months = origin.PricedMonths,
                price_change = Ratio(ExactRatio.Change(origin.Latest.UnitPrice, origin.Previous?.UnitPrice), 4),
            }),
            top_three_share = Ratio(analysis.TopThreeShare, 6),
            product_label = analysis.ProductLabel,
            codes = analysis.Codes,
            rows = records.Rows.Select(row => new
            {
                month = row.Fact.Month.ToString(),
                code = row.Fact.Code,
                product = row.Product,
                state = row.StateCode,
                country = row.Country,
                place = row.Fact.Place,
                fob = row.Fact.FobCents.ToString(),
                value = row.ValueCents.ToString(),
                kg = row.Fact.Kg.ToString(),
                price = row.UnitPrice is { } price ? price.Denominator.IsOne ? price.Numerator.ToString() : $"{price.Numerator}/{price.Denominator}" : null,
            }),
        };
    }

    /// <summary>Mesma forma textual para os dois lados, com propriedades em ordem estável.</summary>
    private static string Normalize(JsonElement element, params string[] ignored)
    {
        object? Convert(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Object => new SortedDictionary<string, object?>(value.EnumerateObject().ToDictionary(item => item.Name, item => Convert(item.Value)), StringComparer.Ordinal),
            JsonValueKind.Array => value.EnumerateArray().Select(Convert).ToArray(),
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null => null,
            _ => value.GetRawText(),
        };
        var root = (SortedDictionary<string, object?>)Convert(element)!;
        foreach (var name in ignored)
        {
            root.Remove(name);
        }

        return JsonSerializer.Serialize(root, new JsonSerializerOptions { WriteIndented = true });
    }
}
