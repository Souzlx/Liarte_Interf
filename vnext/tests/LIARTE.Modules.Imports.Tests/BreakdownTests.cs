using System.Globalization;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Tests;

/// <summary>
/// Separação por produto, por local e o que cerca o recorte. O esperado é recalculado dos registros da fonte com LINQ e
/// decimal, sem usar as somas do aplicativo.
/// </summary>
public sealed class BreakdownTests : StoreTest
{
    private static readonly MonthRange Covered = new(new Month(2024, 1), new Month(2026, 3));
    private static readonly string[] Places = ["0817800 - PORTO DE SANTOS", "0927800 - ITAJAI", "0817600 - AEROPORTO DE GUARULHOS"];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Produtos_locais_e_vizinhanca_conferem_com_os_registros(int seed)
    {
        Fill(seed);
        await new ImportSynchronizer(Store(), Source, SyncOptions.Default with { FirstMonth = Covered.Start }, Clock).SynchronizeAsync(true, false, null, Token);
        var random = new Random(seed);
        var reader = Reader();
        for (var round = 0; round < 40; round++)
        {
            var importBase = random.Next(4) == 0 ? ImportBase.Municipal : ImportBase.General;
            var start = Covered.Start.Add(random.Next(Covered.Count));
            var span = new MonthRange(start, start.Add(Math.Min(random.Next(1, 14) - 1, Covered.End.Index - start.Index)));
            var month = span.Start.Add(random.Next(span.Count));
            var isMonth = random.Next(2) == 0;
            var selection = new Selection
            {
                Period = isMonth ? new MonthRange(month, month) : span,
                Timeline = isMonth ? span : null,
                Base = importBase,
                Countries = random.Next(3) == 0 ? ["China"] : [],
                Codes = random.Next(3) == 0 ? [importBase == ImportBase.General ? "29161220" : "2916"] : [],
                Places = importBase == ImportBase.General && random.Next(4) == 0 ? [Places[0]] : [],
            };
            var result = await reader.QueryAsync(selection, null, Token);
            Check(result, selection);
        }
    }

    private void Check(ImportQueryResult result, Selection selection)
    {
        var rows = Rows(selection);
        var analysis = result.Analysis;
        Same(rows, analysis);
        Assert.Equal(
            rows.GroupBy(fact => fact.Code).Select(group => (group.Key, group.Sum(Cents), group.Sum(fact => fact.Kg))).OrderByDescending(item => item.Item2).ThenBy(item => item.Key, StringComparer.Ordinal),
            analysis.Products.Select(item => (item.Code, (decimal)item.Total.ValueCents, (long)item.Total.Kg)));
        foreach (var product in analysis.Products)
        {
            Assert.Equal(
                selection.Period.Months.Select(month => rows.Where(fact => fact.Code == product.Code && fact.Month == month).Sum(Cents)), product.Months.Select(month => (decimal)month.ValueCents));
        }

        Assert.Equal(
            rows.GroupBy(fact => fact.Place).Select(group => (group.Key, group.Sum(Cents), group.Count())).OrderByDescending(item => item.Item2).ThenBy(item => item.Key, StringComparer.Ordinal),
            analysis.Places.Select(item => (item.Place, (decimal)item.Total.ValueCents, (int)item.Total.Records)));

        var around = result.Around;
        Same(Rows(selection with { Period = selection.Timeline ?? selection.Period }), around.Timeline);
        Same(Rows(selection with { Countries = [] }), around.Origins);
        Same(Rows(selection.Countries.Count > 0 ? selection with { Countries = [] } : selection.Places.Count > 0 ? selection with { Places = [] } : selection with { Codes = [] }), around.Whole);
        var hasBefore = selection.Period.Count == 1 && selection.Period.Start > Covered.Start;
        Assert.Equal(hasBefore, around.Before is not null);
        if (hasBefore)
        {
            var before = selection.Period.Start.Add(-1);
            Same(Rows(selection with { Period = new MonthRange(before, before) }), around.Before!);
        }
    }

    private static void Same(IReadOnlyList<TradeFact> rows, MarketAnalysis analysis)
    {
        Assert.Equal((rows.Sum(Cents), rows.Sum(fact => fact.Kg), rows.Count), ((decimal)analysis.Total.ValueCents, (long)analysis.Total.Kg, (int)analysis.Total.Records));
        Assert.Equal(rows.Where(fact => fact.Kg == 0).Sum(Cents), (decimal)analysis.Total.UnweighedCents);
        Assert.Equal(rows.Select(fact => fact.Country).Distinct().Count(), analysis.Origins.Count);
        Assert.Equal(analysis.Total, analysis.Products.Aggregate(Aggregate.Empty(analysis.Base), (sum, item) => sum + item.Total));
        Assert.Equal(analysis.Total, analysis.Places.Aggregate(Aggregate.Empty(analysis.Base), (sum, item) => sum + item.Total));
    }

    private TradeFact[] Rows(Selection selection) => [.. Source.Facts.Where(fact => fact.Base == selection.Base && selection.Period.Contains(fact.Month)
        && (selection.Countries.Count == 0 || selection.Countries.Contains(fact.Country)) && (selection.Codes.Count == 0 || selection.Codes.Contains(fact.Code))
        && (selection.Places.Count == 0 || selection.Places.Contains(fact.Place)))];

    private static decimal Cents(TradeFact fact) => fact.FobCents + (fact.FreightCents ?? 0m) + (fact.InsuranceCents ?? 0m);

    [Fact]
    public async Task O_mes_escolhido_precisa_estar_no_periodo()
    {
        await SyncAsync();
        var outside = new Selection { Period = new MonthRange(Period.Start, Period.Start), Timeline = new MonthRange(Period.End, Period.End) };
        await Assert.ThrowsAsync<ArgumentException>(() => QueryAsync(outside));

        // Um período igual ao do gráfico não é uma escolha de mês.
        Assert.Null((await QueryAsync(new Selection { Period = Period, Timeline = Period })).Selection.Timeline);
    }

    /// <summary>Os limites existem para que um lote pequeno ou um valor sem peso não apareçam como alta ou queda.</summary>
    [Theory]
    [InlineData(50_000, 50_000, 0, 1)]
    [InlineData(49_999, 50_000, 0, 0)]
    [InlineData(50_000, 49_999, 0, 0)]
    [InlineData(50_000, 50_000, 1_00, 1)]
    [InlineData(50_000, 50_000, 5_000_00, 0)]
    public void Altas_exigem_peso_nos_dois_meses(int before, int now, int unweighedCents, int expected)
    {
        var (first, last) = (new Month(2026, 2), new Month(2026, 3));
        var analysis = MarketAnalysis.Build(new MonthRange(first, last), ImportBase.General, [], [],
        [
            new ProductCell(first, "29161220", "Produto", new Aggregate(100_000_00, 0, 0, before, 1, 0)),
            new ProductCell(last, "29161220", "Produto", new Aggregate(110_000_00, 0, 0, now, 1, 0)),
            new ProductCell(last, "29161220", "Produto", new Aggregate(unweighedCents, 0, 0, 0, 1, unweighedCents)),
        ]);
        var movements = PriceMovements.Of(analysis);
        Assert.Equal(expected, movements.Rises.Count);
        Assert.Empty(movements.Falls);
        if (expected == 1 && unweighedCents == 0)
        {
            Assert.Equal(("2,200", "10,0"), (ExactNumbers.Format(movements.Rises[0].Price, 3), ExactNumbers.Format(movements.Rises[0].Change, 1)));
        }
    }

    /// <summary>O aviso só aparece quando uma origem ganha ou perde um quarto do peso e isso puxa o preço no mesmo sentido.</summary>
    [Theory]
    [InlineData(76, 23, 200, 500, "China 76 23")]
    [InlineData(60, 35, 200, 500, "China 60 35")]
    [InlineData(60, 36, 200, 500, "")]
    [InlineData(30, 55, 500, 200, "China 30 55")]
    [InlineData(50, 0, 200, 500, "China 50 0")]
    [InlineData(0, 40, 500, 200, "China 0 40")]
    public void Troca_de_origem_e_avisada_quando_explica_o_preco(int chinaBefore, int chinaNow, int chinaPrice, int otherPrice, string expected)
    {
        var shift = Assert.Single(PriceMovements.Of(TwoOrigins(chinaBefore, chinaNow, chinaPrice, otherPrice, otherPrice)).Rises).Shift;
        Assert.Equal(expected, shift is null ? "" : $"{shift.Country} {ExactNumbers.Format(shift.PreviousShare, 0)} {ExactNumbers.Format(shift.Share, 0)}");
    }

    [Fact]
    public void Troca_de_origem_que_puxa_para_o_outro_lado_nao_e_avisada()
    {
        // A China, mais barata, ganhou peso; o preço subiu porque a outra origem encareceu.
        var rise = Assert.Single(PriceMovements.Of(TwoOrigins(30, 60, 200, 500, 5000)).Rises);
        Assert.Null(rise.Shift);
    }

    /// <summary>Um produto com 100 t em cada mês, vindo da China e da Índia, com o preço de cada uma em centavos por kg.</summary>
    private static MarketAnalysis TwoOrigins(int chinaBefore, int chinaNow, int chinaPrice, int otherPrice, int otherPriceNow)
    {
        var (first, last) = (new Month(2026, 2), new Month(2026, 3));
        ProductOriginCell Cell(Month month, string country, int tons, int price) => new(month, "29161220", country, new Aggregate(tons * 1000 * price, 0, 0, tons * 1000, 1, 0));
        ProductOriginCell[] cells =
        [
            Cell(first, "China", chinaBefore, chinaPrice), Cell(first, "Índia", 100 - chinaBefore, otherPrice),
            Cell(last, "China", chinaNow, chinaPrice), Cell(last, "Índia", 100 - chinaNow, otherPriceNow),
        ];
        return MarketAnalysis.Build(new MonthRange(first, last), ImportBase.General, [], [],
            cells.Select(cell => new ProductCell(cell.Month, cell.Code, "Produto", cell.Total)), null, cells);
    }

    [Theory]
    [InlineData("0817800 - PORTO DE SANTOS", "Porto de Santos")]
    [InlineData("0817600 - AEROPORTO DE GUARULHOS", "Aeroporto de Guarulhos")]
    [InlineData("0817600 - AEROPORTO INTERNACIONAL DE SAO PAULO/GUARULHOS", "Aeroporto de Guarulhos")]
    [InlineData("0927800 - ITAJAI", "Itajaí")]
    [InlineData("0917800 - PORTO DE PARANAGUA", "Porto de Paranaguá")]
    [InlineData("0717600 - PORTO DO RIO DE JANEIRO", "Porto do Rio de Janeiro")]
    [InlineData("0417902 - IRF - PORTO DE SUAPE", "Porto de Suape")]
    [InlineData("0147800 - ALF - PONTA PORÃ", "Alfândega de Ponta Porã")]
    [InlineData("1017800 - ALF - PORTO ALEGRE", "Alfândega de Porto Alegre")]
    [InlineData("0615100 - IRF/BELO HORIZONTE - MG", "Inspetoria de Belo Horizonte - MG")]
    [InlineData("0317601 - AEROP. INTERN. PINTO MARTINS (CE)", "Aeroporto Pinto Martins (CE)")]
    [InlineData("0230154 - Assis Brasil", "Assis Brasil")]
    [InlineData("Santos - SP", "Santos - SP")]
    public void Locais_tem_nome_de_leitura(string published, string expected) => Assert.Equal(expected, PlaceName.Of(published));

    [Fact]
    public void Locais_de_mesmo_nome_mostram_o_codigo()
    {
        var names = PlaceName.Of(["0920600 - ITAJAI", "0927800 - ITAJAI", "0817800 - PORTO DE SANTOS"]);
        Assert.Equal(["Itajaí (0920600)", "Itajaí (0927800)", "Porto de Santos"], names.Values.Order(StringComparer.Create(CultureInfo.InvariantCulture, false)));
    }

    private void Fill(int seed)
    {
        Source.Facts.Clear();
        var random = new Random(seed * 104729);
        foreach (var month in Covered.Months)
        {
            foreach (var country in new[] { "China", "Alemanha", "Índia", "Bélgica" })
            {
                foreach (var ncm in new[] { "29161220", "29141100" })
                {
                    var place = Places[random.Next(Places.Length)];
                    if (random.Next(3) > 0)
                    {
                        var kg = random.Next(10) == 0 ? 0 : random.Next(1, 900_000);
                        Source.Facts.Add(StubSource.Fact(month, ncm, country, random.Next(1, 900_000_000), kg, random.Next(9_000_000), random.Next(200_000)) with { Place = place });
                        Source.Facts.Add(StubSource.CityFact(month, ncm[..4], country, random.Next(1, 900_000_000), kg));
                    }
                }
            }
        }
    }
}
